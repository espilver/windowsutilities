using System.Windows.Input;
using WindowsUtilities.App.Commands;
using WindowsUtilities.App.Helpers;
using WindowsUtilities.App.Localization;
using WindowsUtilities.Core.Common;

namespace WindowsUtilities.App.ViewModels;

/// <summary>
/// Main ViewModel controlling sidebar navigation and active view state.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private ViewModelBase? _currentViewModel;
    private string _adminStatus = string.Empty;
    private string _currentViewTitle = string.Empty;
    private bool _isCompactMode;
    public MainViewModel()
    {
        _adminStatus = AdminCheck.IsRunningAsAdmin() ? "✓ " + LocalizationManager.Instance.GetString("Main_Admin") : "⚠ " + LocalizationManager.Instance.GetString("Main_NoAdmin");
        
        // Initialize with default view
        DashboardVM = new DashboardViewModel();
        _currentViewTitle = LocalizationManager.Instance.GetString("Nav_Dashboard");
        
        PackageUpdaterVM = new PackageUpdaterViewModel();
        DeepUninstallerVM = new DeepUninstallerViewModel();
        SystemCleanerVM = new SystemCleanerViewModel();
        SettingsVM = new SettingsViewModel();

        IsCompactMode = UserSettings.Instance.CompactSidebar;
        UserSettings.Instance.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(UserSettings.CompactSidebar))
            {
                IsCompactMode = UserSettings.Instance.CompactSidebar;
            }
        };

        CurrentViewModel = DashboardVM;

        ToggleCompactCommand = new RelayCommand(_ => {
            UserSettings.Instance.CompactSidebar = !UserSettings.Instance.CompactSidebar;
            UserSettings.Instance.Save();
        });

        // Navigation commands
        NavigateToDashboardCommand = new RelayCommand(() => NavigateTo(DashboardVM, LocalizationManager.Instance.GetString("Nav_Dashboard")));
        NavigateToUpdaterCommand = new RelayCommand(() => NavigateTo(PackageUpdaterVM, LocalizationManager.Instance.GetString("PU_Title")));
        NavigateToUninstallerCommand = new RelayCommand(() => NavigateTo(DeepUninstallerVM, LocalizationManager.Instance.GetString("DU_Title")));
        NavigateToCleanerCommand = new RelayCommand(() => NavigateTo(SystemCleanerVM, LocalizationManager.Instance.GetString("SC_Title")));
        NavigateToSettingsCommand = new RelayCommand(() => NavigateTo(SettingsVM, LocalizationManager.Instance.GetString("Settings_Title")));
    }

    // ─── ViewModels ─────────────────────────────────────────
    public DashboardViewModel DashboardVM { get; }
    public PackageUpdaterViewModel PackageUpdaterVM { get; }
    public DeepUninstallerViewModel DeepUninstallerVM { get; }
    public SystemCleanerViewModel SystemCleanerVM { get; }
    public SettingsViewModel SettingsVM { get; }

    // ─── Properties ─────────────────────────────────────────
    public ViewModelBase? CurrentViewModel
    {
        get => _currentViewModel;
        set
        {
            if (SetProperty(ref _currentViewModel, value))
            {
                value?.OnNavigatedTo();
            }
        }
    }

    public string CurrentViewTitle
    {
        get => _currentViewTitle;
        set => SetProperty(ref _currentViewTitle, value);
    }

    public string AdminStatus
    {
        get => _adminStatus;
        set => SetProperty(ref _adminStatus, value);
    }

    public bool IsCompactMode
    {
        get => _isCompactMode;
        set => SetProperty(ref _isCompactMode, value);
    }

    // ─── Commands ───────────────────────────────────────────
    public ICommand NavigateToDashboardCommand { get; }
    public ICommand NavigateToUpdaterCommand { get; }
    public ICommand NavigateToUninstallerCommand { get; }
    public ICommand NavigateToCleanerCommand { get; }
    public ICommand NavigateToSettingsCommand { get; }
    public ICommand ToggleCompactCommand { get; }

    // ─── Navigation ─────────────────────────────────────────
    private void NavigateTo(ViewModelBase viewModel, string title)
    {
        CurrentViewModel = viewModel;
        CurrentViewTitle = title;
    }
}
