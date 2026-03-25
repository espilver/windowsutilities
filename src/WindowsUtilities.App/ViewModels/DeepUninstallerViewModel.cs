using System.Windows;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using WindowsUtilities.App.Commands;
using WindowsUtilities.App.Helpers;
using WindowsUtilities.App.Localization;
using WindowsUtilities.Core.Execution;
using Microsoft.Win32;
using WindowsUtilities.App.Views;

namespace WindowsUtilities.App.ViewModels;

/// <summary>
/// ViewModel for the Deep Uninstaller module — Revo Uninstaller Pro style.
/// Shows all installed programs with detailed columns, sorting, and icons.
/// </summary>
public class DeepUninstallerViewModel : ViewModelBase
{
    private readonly ProcessRunner _processRunner = new();
    private bool _isLoading;
    private bool _isUninstalling;
    private string _statusText = LocalizationManager.Instance.GetString("DU_InitialStatus");
    private string _consoleOutput = string.Empty;
    private string _searchFilter = string.Empty;
    private string _sortColumn = "Name";
    private ListSortDirection _sortDirection = ListSortDirection.Ascending;
    private ICollectionView? _filteredView;

    public DeepUninstallerViewModel()
    {
        ScanCommand = new AsyncRelayCommand(ScanProgramsAsync, () => !IsLoading && !IsUninstalling);
        UninstallSelectedCommand = new AsyncRelayCommand(UninstallSelectedAsync, () => !IsLoading && !IsUninstalling);
        SortCommand = new RelayCommand<string>(SortBy);

        // Auto-load on startup
        _ = ScanProgramsAsync();
    }

    // ─── Properties ─────────────────────────────────────────
    public ObservableCollection<InstalledProgram> Programs { get; } = new();

    public ICollectionView? FilteredView
    {
        get => _filteredView;
        set => SetProperty(ref _filteredView, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public bool IsUninstalling
    {
        get => _isUninstalling;
        set => SetProperty(ref _isUninstalling, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string ConsoleOutput
    {
        get => _consoleOutput;
        set => SetProperty(ref _consoleOutput, value);
    }

    public string SearchFilter
    {
        get => _searchFilter;
        set
        {
            if (SetProperty(ref _searchFilter, value))
                FilteredView?.Refresh();
        }
    }

    public string SortColumn
    {
        get => _sortColumn;
        set => SetProperty(ref _sortColumn, value);
    }

    // ─── Commands ───────────────────────────────────────────
    public ICommand ScanCommand { get; }
    public ICommand UninstallSelectedCommand { get; }
    public ICommand SortCommand { get; }

    // ─── Sort ───────────────────────────────────────────────
    private void SortBy(string? column)
    {
        if (column == null || FilteredView == null) return;

        if (SortColumn == column)
            _sortDirection = _sortDirection == ListSortDirection.Ascending
                ? ListSortDirection.Descending
                : ListSortDirection.Ascending;
        else
        {
            SortColumn = column;
            _sortDirection = ListSortDirection.Ascending;
        }

        FilteredView.SortDescriptions.Clear();
        FilteredView.SortDescriptions.Add(new SortDescription(column, _sortDirection));
    }

    // ─── Logic ──────────────────────────────────────────────
    private async Task ScanProgramsAsync()
    {
        IsLoading = true;
        StatusText = LocalizationManager.Instance.GetString("DU_Scanning");
        Programs.Clear();

        await Task.Run(() =>
        {
            ScanRegistryKey(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            ScanRegistryKey(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
            ScanRegistryKey(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
        });

        // Setup CollectionView for filtering & sorting
        var view = CollectionViewSource.GetDefaultView(Programs);
        view.Filter = FilterPrograms;
        view.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
        FilteredView = view;

        // Load icons in background (non-blocking)
        _ = LoadIconsAsync();

        StatusText = string.Format(LocalizationManager.Instance.GetString("DU_ProgramsFound"), Programs.Count);
        IsLoading = false;
    }

    private async Task LoadIconsAsync()
    {
        foreach (var program in Programs.ToList())
        {
            await Task.Run(() =>
            {
                var icon = IconExtractor.GetBestIcon(program.DisplayIcon, program.InstallLocation, program.UninstallString);
                if (icon != null)
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        program.Icon = icon;
                    });
                }
            });
        }
    }

    private bool FilterPrograms(object obj)
    {
        if (obj is not InstalledProgram program) return false;
        if (string.IsNullOrWhiteSpace(SearchFilter)) return true;

        var filter = SearchFilter.Trim();
        return program.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || program.Publisher.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || program.Version.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private void ScanRegistryKey(RegistryHive hive, string subKeyPath)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var uninstallKey = baseKey.OpenSubKey(subKeyPath);
            if (uninstallKey is null) return;

            foreach (var subKeyName in uninstallKey.GetSubKeyNames())
            {
                try
                {
                    using var subKey = uninstallKey.OpenSubKey(subKeyName);
                    if (subKey is null) continue;

                    var name = subKey.GetValue("DisplayName") as string;
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    var systemComponent = subKey.GetValue("SystemComponent");
                    if (systemComponent is int sc && sc == 1) continue;

                    // Parse install date
                    var installDateStr = subKey.GetValue("InstallDate") as string ?? string.Empty;
                    string formattedDate = string.Empty;
                    if (installDateStr.Length == 8)
                    {
                        try
                        {
                            formattedDate = $"{installDateStr[..4]}-{installDateStr[4..6]}-{installDateStr[6..8]}";
                        }
                        catch { formattedDate = installDateStr; }
                    }

                    // Parse size
                    var sizeKb = subKey.GetValue("EstimatedSize");
                    string sizeStr = string.Empty;
                    long sizeBytes = 0;
                    if (sizeKb is int sizeVal)
                    {
                        sizeBytes = (long)sizeVal * 1024;
                        sizeStr = FormatBytes(sizeBytes);
                    }

                    // Determine type
                    var windowsInstaller = subKey.GetValue("WindowsInstaller");
                    var isWindowsInstaller = windowsInstaller is int wi && wi == 1;
                    var uninstallString = subKey.GetValue("UninstallString") as string ?? string.Empty;
                    var programType = isWindowsInstaller ? "Windows Installer"
                        : uninstallString.Contains("MsiExec", StringComparison.OrdinalIgnoreCase) ? "MSI"
                        : "Standard";

                    // Registry location for display
                    var regLocation = hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM";
                    if (subKeyPath.Contains("WOW6432Node")) regLocation += " (x86)";

                    var installLocation = subKey.GetValue("InstallLocation") as string ?? string.Empty;
                    var displayIcon = subKey.GetValue("DisplayIcon") as string ?? string.Empty;

                    // Fallback for InstallLocation if empty
                    if (string.IsNullOrWhiteSpace(installLocation))
                    {
                        var pathSource = !string.IsNullOrWhiteSpace(displayIcon) ? displayIcon : uninstallString;
                        if (!string.IsNullOrWhiteSpace(pathSource))
                        {
                            try
                            {
                                var cleanPath = pathSource.Trim('"', ' ').Split(',')[0].Trim();
                                if (!string.IsNullOrWhiteSpace(cleanPath))
                                {
                                    if (Path.IsPathRooted(cleanPath))
                                    {
                                        installLocation = Path.GetDirectoryName(cleanPath) ?? string.Empty;
                                    }
                                }
                            }
                            catch { }
                        }
                    }

                    var program = new InstalledProgram
                    {
                        Name = name,
                        Publisher = subKey.GetValue("Publisher") as string ?? string.Empty,
                        Version = subKey.GetValue("DisplayVersion") as string ?? string.Empty,
                        InstallDate = formattedDate,
                        Size = sizeStr,
                        SizeBytes = sizeBytes,
                        Type = programType,
                        RegistryLocation = regLocation,
                        Comment = subKey.GetValue("Comments") as string ?? string.Empty,
                        UninstallString = uninstallString,
                        QuietUninstallString = subKey.GetValue("QuietUninstallString") as string ?? string.Empty,
                        InstallLocation = installLocation,
                        DisplayIcon = displayIcon,
                        RegistryKeyPath = $"{hive}\\{subKeyPath}\\{subKeyName}",
                    };

                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (!Programs.Any(p => p.Name == program.Name && p.Version == program.Version))
                            Programs.Add(program);
                    });
                }
                catch { }
            }
        }
        catch { }
    }

    private Task UninstallSelectedAsync()
    {
        var selected = Programs.Where(p => p.IsSelected).ToList();
        if (selected.Count == 0)
        {
            StatusText = LocalizationManager.Instance.GetString("DU_NoSelected");
            return Task.CompletedTask;
        }

        IsUninstalling = true;
        ConsoleOutput = string.Empty;
        int completed = 0;

        var progressVM = new ProgressViewModel
        {
            Title = LocalizationManager.Instance.GetString("DU_Uninstalling_Title") ?? "Application Uninstaller",
            StatusText = LocalizationManager.Instance.GetString("DU_Uninstalling_Status") ?? "Removing applications and traces..."
        };

        foreach (var p in selected)
        {
            progressVM.AddStep($"{p.Name} - {LocalizationManager.Instance.GetString("Common_Pending") ?? "Pending..."}");
        }

        var progressWindow = new ProgressWindow(progressVM);
        
        // Safe owner assignment
        var potentialOwner = System.Windows.Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w is MainWindow && w.IsVisible);
        if (potentialOwner != null && potentialOwner != progressWindow)
            progressWindow.Owner = potentialOwner;

        // Run the uninstallation process in a background task
        var uninstallationTask = Task.Run(async () =>
        {
            try
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    var program = selected[i];
                    var currentIndex = i;
                    
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        program.Status = "⏳ " + (LocalizationManager.Instance.GetString("Common_Uninstalling") ?? "Uninstalling...");
                        StatusText = string.Format(LocalizationManager.Instance.GetString("DU_Uninstalling") ?? "Uninstalling {0}", program.Name, currentIndex + 1, selected.Count);
                        
                        progressVM.Steps[currentIndex].Status = StepStatus.InProgress;
                        progressVM.Steps[currentIndex].Description = $"{program.Name} - {LocalizationManager.Instance.GetString("Common_Uninstalling") ?? "Uninstalling..."}";
                        progressVM.ProgressValue = (currentIndex * 100) / selected.Count;
                    });

                    var uninstallCmd = !string.IsNullOrEmpty(program.QuietUninstallString)
                        ? program.QuietUninstallString
                        : program.UninstallString;

                    if (string.IsNullOrEmpty(uninstallCmd))
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            program.Status = LocalizationManager.Instance.GetString("DU_NoUninstaller") ?? "No uninstaller found";
                            progressVM.Steps[currentIndex].Status = StepStatus.Failed;
                            progressVM.Steps[currentIndex].Description = $"{program.Name} - {program.Status}";
                        });
                        completed++;
                        continue;
                    }

                    string fileName, arguments;
                    if (uninstallCmd.StartsWith('"'))
                    {
                        var endQuote = uninstallCmd.IndexOf('"', 1);
                        fileName = uninstallCmd[1..endQuote];
                        arguments = uninstallCmd[(endQuote + 1)..].Trim();
                    }
                    else
                    {
                        var parts = uninstallCmd.Split(' ', 2);
                        fileName = parts[0];
                        arguments = parts.Length > 1 ? parts[1] : string.Empty;
                    }

                    if (fileName.Contains("MsiExec", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!arguments.Contains("/quiet", StringComparison.OrdinalIgnoreCase))
                            arguments += " /quiet /norestart";
                    }

                    var result = await _processRunner.RunAsync(fileName, arguments,
                        onOutputLine: line =>
                        {
                            progressVM.AppendLog(line);
                            System.Windows.Application.Current.Dispatcher.Invoke(() =>
                            {
                                ConsoleOutput += line + Environment.NewLine;
                            });
                        });

                    if (result.Success)
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            progressVM.Steps[currentIndex].Description = $"{program.Name} - {LocalizationManager.Instance.GetString("DU_Tracing") ?? "Heuristic Analysis..."}";
                        });
                        
                        var remnants = await ScanRemnants(program);
                        
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            var msg = string.Format(LocalizationManager.Instance.GetString("DU_ItemsRemoved") ?? "{0} items removed from system", remnants);
                            program.Status = $"✓ {msg}";
                            progressVM.Steps[currentIndex].Description = $"{program.Name} - {program.Status}";
                            progressVM.Steps[currentIndex].Status = StepStatus.Completed;
                        });
                    }
                    else
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            program.Status = $"✗ Error ({result.ExitCode})";
                            progressVM.Steps[currentIndex].Description = $"{program.Name} - {program.Status}";
                            progressVM.Steps[currentIndex].Status = StepStatus.Failed;
                        });
                    }
                    completed++;
                }

                Application.Current.Dispatcher.Invoke(() =>
                {
                    progressVM.ProgressValue = 100;
                    progressVM.IsFinished = true;
                    progressVM.StatusText = LocalizationManager.Instance.GetString("DU_Done_Title") ?? "Uninstallation Completed";

                    StatusText = string.Format(LocalizationManager.Instance.GetString("DU_Processed"), completed);
                    IsUninstalling = false;
                });
            }
            catch (Exception ex)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    StatusText = "Error: " + ex.Message;
                    IsUninstalling = false;
                    progressWindow.Close();
                });
            }

            // Auto-refresh the list after uninstalling
            _ = Application.Current.Dispatcher.InvokeAsync(ScanProgramsAsync);
        });

        progressWindow.ShowDialog();
        return Task.CompletedTask;
    }

    private async Task<int> ScanRemnants(InstalledProgram program)
    {
        int count = 0;
        await Task.Run(() =>
        {
            // 1. File System Heuristics (AppName + Publisher)
            var searchTerms = new List<string> { program.Name };
            if (!string.IsNullOrWhiteSpace(program.Publisher)) searchTerms.Add(program.Publisher);

            var basePaths = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ms-ad"), // Edge cases
                Path.GetTempPath()
            };

            foreach (var basePath in basePaths)
            {
                if (!Directory.Exists(basePath)) continue;

                foreach (var term in searchTerms)
                {
                    try
                    {
                        var matches = Directory.GetDirectories(basePath, $"*{term}*", SearchOption.TopDirectoryOnly);
                        foreach (var match in matches)
                        {
                            if (IsProtectedPath(match)) continue;
                            Directory.Delete(match, true);
                            count++;
                        }
                    }
                    catch { }
                }
            }

            // 2. Registry Deep Dive (Software Keys)
            var regHives = new[] { Registry.CurrentUser, Registry.LocalMachine };
            foreach (var hive in regHives)
            {
                foreach (var term in searchTerms)
                {
                    try
                    {
                        using var softwareKey = hive.OpenSubKey("SOFTWARE", true);
                        if (softwareKey == null) continue;

                        var subKeyNames = softwareKey.GetSubKeyNames();
                        foreach (var skName in subKeyNames)
                        {
                            if (skName.Contains(term, StringComparison.OrdinalIgnoreCase))
                            {
                                softwareKey.DeleteSubKeyTree(skName, false);
                                count++;
                            }
                        }
                    }
                    catch { }
                }
            }

            // 3. Shell Integration & Classes (CLSIDs)
            // Revo-style: Look for the app name in Classes
            try
            {
                using var classesKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes", true);
                if (classesKey != null)
                {
                    foreach (var skName in classesKey.GetSubKeyNames())
                    {
                        if (skName.Contains(program.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            classesKey.DeleteSubKeyTree(skName, false);
                            count++;
                        }
                    }
                }
            }
            catch { }

            // 4. Installer Cache Clean
            if (!string.IsNullOrEmpty(program.InstallLocation) && Directory.Exists(program.InstallLocation))
            {
                try
                {
                    Directory.Delete(program.InstallLocation, true);
                    count++;
                }
                catch { }
            }
        });
        return count;
    }

    private static bool IsProtectedPath(string path)
    {
        var protectedDirs = new[] { "Windows", "System32", "Program Files", "Program Files (x86)", "Users" };
        var name = Path.GetFileName(path);
        return protectedDirs.Any(d => d.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB" };
        double value = bytes;
        int i = 0;
        while (value >= 1024 && i < suffixes.Length - 1) { value /= 1024; i++; }
        return $"{value:0.#} {suffixes[i]}";
    }
}

public class InstalledProgram : ViewModelBase
{
    private bool _isSelected;
    private string _status = string.Empty;
    private ImageSource? _icon;

    public string Name { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string InstallDate { get; set; } = string.Empty;
    public string Size { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Type { get; set; } = string.Empty;
    public string RegistryLocation { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    public string UninstallString { get; set; } = string.Empty;
    public string QuietUninstallString { get; set; } = string.Empty;
    public string InstallLocation { get; set; } = string.Empty;
    public string DisplayIcon { get; set; } = string.Empty;
    public string RegistryKeyPath { get; set; } = string.Empty;

    public ImageSource? Icon
    {
        get => _icon;
        set => SetProperty(ref _icon, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
}
