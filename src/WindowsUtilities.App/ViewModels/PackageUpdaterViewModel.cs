using System.Windows;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using WindowsUtilities.App.Commands;
using WindowsUtilities.App.Localization;
using WindowsUtilities.Core.Execution;
using WindowsUtilities.App.Views;
using WindowsUtilities.Core.Common;
using System.Text.RegularExpressions;

namespace WindowsUtilities.App.ViewModels;

/// <summary>
/// ViewModel for the Package Updater module.
/// Lists outdated winget packages and allows batch or individual updating.
/// No console output — clean list-based UI.
/// </summary>
public class PackageUpdaterViewModel : ViewModelBase
{
    private bool _isLoading;
    private bool _isUpdating;
    private bool _includeUnknown;
    private bool _selectAll = false;
    private string _statusText = LocalizationManager.Instance.GetString("PU_InitialStatus");
    private int _updateProgress;
    private int _totalToUpdate;
    private bool _showArchived;
    public ObservableCollection<PackageUpdateItem> ArchivedPackages { get; } = new();
    
    public PackageUpdaterViewModel()
    {
        CheckUpdatesCommand = new AsyncRelayCommand(CheckForUpdatesAsync, () => !IsLoading && !IsUpdating);
        UpdateSelectedCommand = new AsyncRelayCommand(UpdateSelectedAsync, () => !IsLoading && !IsUpdating);

        _filteredView = CollectionViewSource.GetDefaultView(Packages);
        _filteredView.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));

        ArchiveCommand = new RelayCommand<PackageUpdateItem>(ArchivePackage);
        RestoreCommand = new RelayCommand<PackageUpdateItem>(RestorePackage);
        ToggleArchivedViewCommand = new RelayCommand(() => ShowArchived = !ShowArchived);
    }

    public override void OnNavigatedTo()
    {
        // Auto-scan if the list is empty and we're not already loading/updating
        if (Packages.Count == 0 && !IsLoading && !IsUpdating)
        {
            _ = CheckForUpdatesAsync();
        }
    }

    // ─── Properties ─────────────────────────────────────────
    private ICollectionView? _filteredView;

    public ObservableCollection<PackageUpdateItem> Packages { get; } = new();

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

    public bool IsUpdating
    {
        get => _isUpdating;
        set => SetProperty(ref _isUpdating, value);
    }

    public bool IncludeUnknown
    {
        get => _includeUnknown;
        set
        {
            if (SetProperty(ref _includeUnknown, value) && Packages.Count > 0)
            {
                // Re-scan when toggled
                _ = CheckForUpdatesAsync();
            }
        }
    }

    public bool SelectAll
    {
        get => _selectAll;
        set
        {
            if (SetProperty(ref _selectAll, value))
            {
                foreach (var pkg in Packages)
                    pkg.IsSelected = value;
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public int UpdateProgress
    {
        get => _updateProgress;
        set => SetProperty(ref _updateProgress, value);
    }

    public int TotalToUpdate
    {
        get => _totalToUpdate;
        set => SetProperty(ref _totalToUpdate, value);
    }

    public bool ShowArchived
    {
        get => _showArchived;
        set => SetProperty(ref _showArchived, value);
    }

    // ─── Commands ───────────────────────────────────────────
    public ICommand CheckUpdatesCommand { get; }
    public ICommand UpdateSelectedCommand { get; }
    public ICommand ArchiveCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand ToggleArchivedViewCommand { get; }

    // ─── Logic ──────────────────────────────────────────────
    private async Task CheckForUpdatesAsync()
    {
        IsLoading = true;
        StatusText = LocalizationManager.Instance.GetString("PU_Scanning");
        Packages.Clear();
        ArchivedPackages.Clear();

        try
        {
            var apiPackages = await WinGetApiService.Instance.GetUpgradablePackagesAsync(IncludeUnknown);
            LoadPackagesFromResults(apiPackages);
            UpdateStatusAfterScan();
        }
        catch (Exception ex)
        {
            StatusText = string.Format(LocalizationManager.Instance.GetString("PU_Error"), ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private Task UpdateSelectedAsync()
    {
        var selected = Packages.Where(p => p.IsSelected).ToList();
        if (selected.Count == 0)
        {
            StatusText = LocalizationManager.Instance.GetString("PU_NoSelected");
            return Task.CompletedTask;
        }

        IsUpdating = true;
        TotalToUpdate = selected.Count;
        UpdateProgress = 0;

        var progressVM = new ProgressViewModel
        {
            Title = LocalizationManager.Instance.GetString("PU_Updating_Title") ?? "Application Updater",
            StatusText = LocalizationManager.Instance.GetString("PU_Updating_Status") ?? "Updating applications..."
        };

        // Add all programs as steps initially
        foreach (var p in selected)
        {
            progressVM.AddStep($"{p.Name} - {LocalizationManager.Instance.GetString("Common_Pending") ?? "Pending..."}");
        }

        var progressWindow = new Views.ProgressWindow(progressVM);
        
        // Safe owner assignment
        var potentialOwner = System.Windows.Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w is MainWindow && w.IsVisible);
        if (potentialOwner != null && potentialOwner != progressWindow)
            progressWindow.Owner = potentialOwner;

        // Run the update process in a background task
        var updateTask = Task.Run(async () =>
        {
            try
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    var pkg = selected[i];
                    var currentIndex = i;
                    
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        UpdateProgress = currentIndex;
                        pkg.Status = "⏳ " + (LocalizationManager.Instance.GetString("Common_Updating") ?? "Updating...");
                        progressVM.Steps[currentIndex].Status = StepStatus.InProgress;
                        progressVM.Steps[currentIndex].Description = string.Format(LocalizationManager.Instance.GetString("PU_Updating") ?? "Updating {0}", pkg.Name, currentIndex + 1, selected.Count);
                        progressVM.StatusText = progressVM.Steps[currentIndex].Description;
                        progressVM.ProgressValue = (currentIndex * 100) / selected.Count;
                    });

                    var result = await WinGetApiService.Instance.UpdatePackageAsync(pkg.Id, log => progressVM.AppendLog(log));

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (result)
                        {
                            pkg.Status = "✅ " + (LocalizationManager.Instance.GetString("Common_Updated") ?? "Updated");
                            progressVM.Steps[currentIndex].Status = StepStatus.Completed;
                            progressVM.Steps[currentIndex].Description = $"{pkg.Name} - {LocalizationManager.Instance.GetString("Common_Updated") ?? "Updated"}";
                        }
                        else
                        {
                            pkg.Status = "❌ " + (LocalizationManager.Instance.GetString("Common_Error") ?? "Error");
                            progressVM.Steps[currentIndex].Status = StepStatus.Failed;
                        }
                    });
                }

                Application.Current.Dispatcher.Invoke(() =>
                {
                    progressVM.ProgressValue = 100;
                    progressVM.IsFinished = true;
                    progressVM.StatusText = LocalizationManager.Instance.GetString("PU_Done_Title") ?? "Update Completed";
                    
                    StatusText = string.Format(LocalizationManager.Instance.GetString("PU_Processed"), selected.Count);
                    IsUpdating = false;
                });
            }
            catch (Exception ex)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    StatusText = "Error: " + ex.Message;
                    IsUpdating = false;
                    progressWindow.Close();
                });
            }
        });

        progressWindow.ShowDialog();
        return Task.CompletedTask;
    }

    private void ArchivePackage(PackageUpdateItem? package)
    {
        if (package == null) return;
        SettingsManager.IgnorePackage(package.Id);
        Packages.Remove(package);
        ArchivedPackages.Add(package);
    }

    private void RestorePackage(PackageUpdateItem? package)
    {
        if (package == null) return;
        SettingsManager.RestorePackage(package.Id);
        ArchivedPackages.Remove(package);
        Packages.Add(package);
    }

    private void UpdateStatusAfterScan()
    {
        string updatesText = string.Format(LocalizationManager.Instance.GetString("PU_UpdatesAvailable"), Packages.Count);
        if (ArchivedPackages.Count > 0)
        {
            updatesText += $" ({ArchivedPackages.Count} {(LocalizationManager.Instance.GetString("PU_Archived") ?? "archived")})";
        }

        StatusText = Packages.Count > 0 || ArchivedPackages.Count > 0
            ? updatesText
            : LocalizationManager.Instance.GetString("PU_AllUpToDate");
    }

    private void LoadPackagesFromResults(IEnumerable<WinGetPackage> allPackages)
    {
        Packages.Clear();
        ArchivedPackages.Clear();

        foreach (var p in allPackages)
        {
            var item = new PackageUpdateItem
            {
                Name = p.Name,
                Id = p.Id,
                CurrentVersion = p.Version,
                AvailableVersion = p.AvailableVersion,
                IsSelected = _selectAll,
                Status = LocalizationManager.Instance.GetString("Common_Pending") ?? "Pending"
            };

            if (SettingsManager.IsPackageIgnored(item.Id))
            {
                ArchivedPackages.Add(item);
            }
            else
            {
                Packages.Add(item);
            }
        }
    }
}

public class PackageUpdateItem : ViewModelBase
{
    private bool _isSelected = true;
    private string _status = "Ready";

    public string Name { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string CurrentVersion { get; set; } = string.Empty;
    public string AvailableVersion { get; set; } = string.Empty;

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
