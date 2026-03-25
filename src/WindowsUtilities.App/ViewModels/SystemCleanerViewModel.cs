using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using WindowsUtilities.App.Commands;
using WindowsUtilities.App.Localization;
using WindowsUtilities.App.Services;

namespace WindowsUtilities.App.ViewModels;

/// <summary>
/// ViewModel for the System Cleaner module.
/// Scans and cleans temp files, caches, prefetch, and recycle bin.
/// </summary>
public class SystemCleanerViewModel : ViewModelBase
{
    private bool _isCleaning;
    private bool _isScanning;
    private string _statusText = LocalizationManager.Instance.GetString("SC_InitialStatus");
    private string _consoleOutput = string.Empty;
    private string _totalSize = "—";

    // Whitelisted paths that must NEVER be deleted
    private static readonly HashSet<string> ProtectedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        Environment.GetFolderPath(Environment.SpecialFolder.System),
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    };

    public SystemCleanerViewModel()
    {
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning && !IsCleaning);
        CleanCommand = new AsyncRelayCommand(CleanAsync, () => !IsScanning && !IsCleaning && Targets.Count > 0);
        LoadTargets();
    }

    // ─── Properties ─────────────────────────────────────────
    public ObservableCollection<CleanTarget> Targets { get; } = new();

    public bool IsScanning
    {
        get => _isScanning;
        set => SetProperty(ref _isScanning, value);
    }

    public bool IsCleaning
    {
        get => _isCleaning;
        set => SetProperty(ref _isCleaning, value);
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

    public string TotalSize
    {
        get => _totalSize;
        set => SetProperty(ref _totalSize, value);
    }

    // ─── Commands ───────────────────────────────────────────
    public ICommand ScanCommand { get; }
    public ICommand CleanCommand { get; }

    // ─── Logic ──────────────────────────────────────────────
    private void LoadTargets()
    {
        var settings = SettingsService.LoadCleanerSettings();

        void AddTarget(string name, string path, string desc, bool defaultVal = true, bool isRecycle = false)
        {
            // Use path as key for persistence
            bool isSelected = settings.TryGetValue(path, out bool saved) ? saved : defaultVal;
            var target = new CleanTarget(name, path, desc) { IsSelected = isSelected, IsRecycleBin = isRecycle };
            
            // Hook into PropertyChanged to save on every toggle
            target.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(CleanTarget.IsSelected)) SaveSettings();
            };
            Targets.Add(target);
        }

        AddTarget("🗑️ User Temp Files", Path.GetTempPath(), "Temporary files created by applications and Windows.", true);
        AddTarget("📦 Windows Temp", @"C:\Windows\Temp", "System-level temporary files.", true);
        AddTarget("⚡ Prefetch Cache", @"C:\Windows\Prefetch", "Prefetch files used for boot/app optimization. Safe to clear.", true);
        AddTarget("🔄 Windows Update Cache", @"C:\Windows\SoftwareDistribution\Download", "Downloaded Windows Update files.", true);
        
        AddTarget("🌐 Thumbnail Cache",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Explorer"),
            "Cached thumbnails (thumbcache_*.db). Rebuilt automatically.", false);

        AddTarget("📋 Recent Files History",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Recent"),
            "Shortcuts to recently opened files.", false);

        AddTarget("🗑️ Recycle Bin", "$RECYCLE", "Empties the Recycle Bin for all drives.", true, true);
    }

    private void SaveSettings()
    {
        var settings = new Dictionary<string, bool>();
        foreach (var target in Targets)
        {
            settings[target.Path] = target.IsSelected;
        }
        SettingsService.SaveCleanerSettings(settings);
    }

    private async Task ScanAsync()
    {
        IsScanning = true;
        StatusText = LocalizationManager.Instance.GetString("SC_ScanningTarget");
        ConsoleOutput = string.Empty;
        long totalBytes = 0;

        await Task.Run(() =>
        {
            foreach (var target in Targets)
            {
                if (target.IsRecycleBin)
                {
                    target.Size = "(Recycle Bin)";
                    target.SizeBytes = 0;
                    continue;
                }

                try
                {
                    if (Directory.Exists(target.Path))
                    {
                        long size = CalculateDirectorySize(target.Path);
                        target.SizeBytes = size;
                        target.Size = FormatBytes(size);
                        totalBytes += size;

                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            ConsoleOutput += $"  {target.Name}: {target.Size} ({target.Path})" + Environment.NewLine;
                        });
                    }
                    else
                    {
                        target.Size = "Not found";
                        target.SizeBytes = 0;
                    }
                }
                catch (Exception ex)
                {
                    target.Size = $"Access denied";
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        ConsoleOutput += $"  ⚠ {target.Name}: {ex.Message}" + Environment.NewLine;
                    });
                }
            }
        });

        TotalSize = FormatBytes(totalBytes);
        StatusText = string.Format(LocalizationManager.Instance.GetString("SC_ScanComplete"), TotalSize);
        IsScanning = false;
    }

    private async Task CleanAsync()
    {
        var selected = Targets.Where(t => t.IsSelected).ToList();
        if (selected.Count == 0)
        {
            StatusText = LocalizationManager.Instance.GetString("SC_NoSelected");
            return;
        }

        IsCleaning = true;
        long freedBytes = 0;

        var progressVM = new ProgressViewModel
        {
            Title = LocalizationManager.Instance.GetString("SC_Clean") ?? "System Cleaning",
            StatusText = LocalizationManager.Instance.GetString("SC_CleaningTarget")
        };

        foreach (var target in selected)
        {
            progressVM.AddStep($"{target.Name} - {LocalizationManager.Instance.GetString("Common_Pending") ?? "Pending..."}");
        }

        var progressWindow = new Views.ProgressWindow(progressVM);
        var potentialOwner = System.Windows.Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w is MainWindow && w.IsVisible);
        if (potentialOwner != null && potentialOwner != progressWindow)
            progressWindow.Owner = potentialOwner;
        progressWindow.Show();

        for (int i = 0; i < selected.Count; i++)
        {
            var target = selected[i];
            StatusText = string.Format(LocalizationManager.Instance.GetString("SC_Cleaning"), target.Name, i + 1, selected.Count);
            
            progressVM.SetStepStatus(i, StepStatus.InProgress);
            progressVM.Steps[i].Description = $"{target.Name} - {LocalizationManager.Instance.GetString("Common_Cleaning") ?? "Cleaning..."}";

            try
            {
                progressVM.ProgressValue = (int)((i / (double)selected.Count) * 100);

                if (target.IsRecycleBin)
                {
                    await Task.Run(() =>
                    {
                        try
                        {
                            var runner = new Core.Execution.ProcessRunner();
                            runner.RunAsync("powershell", "-NoProfile -Command \"Clear-RecycleBin -Force -ErrorAction SilentlyContinue\"").Wait();
                        }
                        catch { }
                    });

                    target.Status = "✓ Emptied";
                    progressVM.UpdateStep(i, true);
                    progressVM.Steps[i].Description = $"{target.Name} - ✓ Emptied";
                }
                else if (Directory.Exists(target.Path))
                {
                    if (IsProtectedPath(target.Path))
                    {
                        target.Status = "⚠ Protected path — skipped";
                        progressVM.UpdateStep(i, false);
                        progressVM.Steps[i].Description = $"{target.Name} - ⚠ Skipped (Protected)";
                        continue;
                    }

                    long cleaned = await Task.Run(() => SafeCleanDirectory(target.Path));
                    freedBytes += cleaned;
                    target.Status = $"✓ Freed {FormatBytes(cleaned)}";
                    progressVM.UpdateStep(i, true);
                    progressVM.Steps[i].Description = $"{target.Name} - ✓ Freed {FormatBytes(cleaned)}";
                }
                else
                {
                    target.Status = "— Not found";
                    progressVM.UpdateStep(i, null);
                    progressVM.Steps[i].Description = $"{target.Name} - Not found";
                }
            }
            catch (Exception ex)
            {
                target.Status = $"✗ Error";
                progressVM.SetStepStatus(i, StepStatus.Failed);
                progressVM.Steps[i].Description = $"{target.Name} - Error: {ex.Message}";
            }
        }

        progressVM.ProgressValue = 100;
        progressVM.IsFinished = true;
        progressVM.StatusText = LocalizationManager.Instance.GetString("SC_Complete_Title") ?? "Cleaning Complete";

        TotalSize = FormatBytes(freedBytes);
        StatusText = string.Format(LocalizationManager.Instance.GetString("SC_Complete"), FormatBytes(freedBytes));
        IsCleaning = false;
    }

    // ─── Helpers ────────────────────────────────────────────
    private static bool IsProtectedPath(string path)
    {
        return ProtectedPaths.Any(p => path.Equals(p, StringComparison.OrdinalIgnoreCase));
    }

    private long SafeCleanDirectory(string path)
    {
        long totalFreed = 0;

        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var info = new FileInfo(file);
                    long size = info.Length;
                    info.Delete();
                    totalFreed += size;
                }
                catch { /* File in use or access denied — skip */ }
            }

            // Clean empty subdirectories
            foreach (var dir in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories).Reverse())
            {
                try
                {
                    if (!Directory.EnumerateFileSystemEntries(dir).Any())
                        Directory.Delete(dir);
                }
                catch { }
            }
        }
        catch { }

        return totalFreed;
    }

    private static long CalculateDirectorySize(string path)
    {
        long size = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try { size += new FileInfo(file).Length; }
                catch { }
            }
        }
        catch { }
        return size;
    }

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        int i = 0;
        while (value >= 1024 && i < suffixes.Length - 1)
        {
            value /= 1024;
            i++;
        }
        return $"{value:0.##} {suffixes[i]}";
    }
}

/// <summary>
/// Represents a cleanable target (directory or special location).
/// </summary>
public class CleanTarget : ViewModelBase
{
    private bool _isSelected;
    private string _size = "—";
    private string _status = string.Empty;

    public CleanTarget(string name, string path, string description)
    {
        Name = name;
        Path = path;
        Description = description;
    }

    public string Name { get; }
    public string Path { get; }
    public string Description { get; }
    public bool IsRecycleBin { get; init; }
    public long SizeBytes { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string Size
    {
        get => _size;
        set => SetProperty(ref _size, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
}
