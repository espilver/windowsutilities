using System.Windows;
using System.Windows.Media;
using WindowsUtilities.App.Services;
using WindowsUtilities.App.Localization;
using WindowsUtilities.Core.Common;
using WindowsUtilities.Core.Execution;

namespace WindowsUtilities.App.ViewModels;

public class DashboardViewModel : ViewModelBase
{
    private readonly SystemMonitorService _monitor;
    
    private string _lastScanText = string.Empty;
    private int _pendingUpdatesCount;
    private bool _isScanningUpdates;
    private float _cpuPercentage;
    private float _ramPercentage;
    private string _cpuModel = "Unknown CPU";
    private string _ramTotalText = "0 GB";
    private int _healthScore = 100;
    private string _statusText = string.Empty;
    private string _statusIcon = "\uE73E";
    private string _statusDescription = string.Empty;
    private Brush _statusBrush = Brushes.Transparent;

    public string LastScanText { get => _lastScanText; set => SetProperty(ref _lastScanText, value); }
    public int PendingUpdatesCount { get => _pendingUpdatesCount; set { if (SetProperty(ref _pendingUpdatesCount, value)) UpdateStatus(); } }
    public bool IsScanningUpdates { get => _isScanningUpdates; set => SetProperty(ref _isScanningUpdates, value); }
    public float CpuPercentage { get => _cpuPercentage; set => SetProperty(ref _cpuPercentage, value); }
    public float RamPercentage { get => _ramPercentage; set => SetProperty(ref _ramPercentage, value); }
    public string CpuModel { get => _cpuModel; set => SetProperty(ref _cpuModel, value); }
    public string RamTotalText { get => _ramTotalText; set => SetProperty(ref _ramTotalText, value); }
    public int HealthScore { get => _healthScore; set => SetProperty(ref _healthScore, value); }
    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }
    public string StatusIcon { get => _statusIcon; set => SetProperty(ref _statusIcon, value); }
    public string StatusDescription { get => _statusDescription; set => SetProperty(ref _statusDescription, value); }
    public Brush StatusBrush { get => _statusBrush; set => SetProperty(ref _statusBrush, value); }

    public DashboardViewModel()
    {
        _monitor = new SystemMonitorService();
        
        CpuModel = _monitor.CpuModel;
        RamTotalText = _monitor.RamTotalText;

        _monitor.MetricsUpdated += (cpu, ram) =>
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                CpuPercentage = cpu;
                RamPercentage = (float)ram;
            });
        };

        _monitor.Start();
        UpdateStatus();
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        await SilentCheckUpdatesAsync();
    }

    private void UpdateStatus()
    {
        UpdateLastScanText();
        
        // Update Health Score
        int score = 100;
        score -= (PendingUpdatesCount * 5); // 5 points per update
        if (score < 0) score = 0;
        HealthScore = score;

        // Proactive Hero logic
        if (PendingUpdatesCount > 0)
        {
            StatusText = LocalizationManager.Instance.GetString("Dash_SystemStatus") ?? "System Status";
            StatusIcon = "\uE71D"; // Warning
            StatusBrush = Application.Current.Resources["AccentBrush"] as Brush ?? Brushes.Orange;
            StatusDescription = string.Format(LocalizationManager.Instance.GetString("PU_UpdatesAvailable") ?? "{0} updates available", PendingUpdatesCount);
        }
        else
        {
            StatusText = LocalizationManager.Instance.GetString("Dash_SystemStatus") ?? "Your System is Running Smoothly";
            StatusIcon = "\uE73E"; // Checkmark
            StatusBrush = Application.Current.Resources["SuccessBrush"] as Brush ?? Brushes.Green;
            StatusDescription = LocalizationManager.Instance.GetString("Dash_AllChecks") ?? "All checks passed";
        }
    }

    private void UpdateLastScanText()
    {
        var format = LocalizationManager.Instance.GetString("Dash_LastScan") ?? "Last scan: {0}";
        LastScanText = string.Format(format, DateTime.Now.ToString("g"));
    }

    public async Task SilentCheckUpdatesAsync()
    {
        if (IsScanningUpdates) return;
        IsScanningUpdates = true;

        try
        {
            var apiPackages = await WinGetApiService.Instance.GetUpgradablePackagesAsync();
            
            // Exclude archived/ignored packages
            int count = 0;
            foreach (var pkg in apiPackages)
            {
                if (!SettingsManager.IsPackageIgnored(pkg.Id))
                {
                    count++;
                }
            }
            
            Application.Current.Dispatcher.Invoke(() =>
            {
                PendingUpdatesCount = count;
            });
        }
        catch { /* Silent fail */ }
        finally
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                IsScanningUpdates = false;
                UpdateLastScanText();
            });
        }
    }
}
