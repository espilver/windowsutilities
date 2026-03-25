using System.Diagnostics;
using System.Management;
using System.Timers;

namespace WindowsUtilities.App.Services;

public class SystemMonitorService : IDisposable
{
    private readonly PerformanceCounter _cpuCounter;
    private readonly PerformanceCounter _ramCounter;
    private readonly System.Timers.Timer _timer;
    private float _lastCpuUsage;
    private double _lastRamUsage;
    private double _totalRamMb;
    private string _cpuModel = "Unknown CPU";
    private string _ramTotalText = "0 GB";

    public event Action<float, double>? MetricsUpdated;

    public SystemMonitorService()
    {
        _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
        _ramCounter = new PerformanceCounter("Memory", "Available MBytes");
        
        _timer = new System.Timers.Timer(2000); // 2 seconds
        _timer.Elapsed += (s, e) => UpdateMetrics();
        _timer.AutoReset = true;
    }

    public void Start()
    {
        // Fire and forget initialization
        _ = FetchStaticInfoAsync();
        _timer.Start();
        UpdateMetrics(); // Immediate first update
    }

    public void Stop() => _timer.Stop();

    public string CpuModel => _cpuModel;
    public string RamTotalText => _ramTotalText;

    private async Task FetchStaticInfoAsync()
    {
        await Task.Run(() =>
        {
            try
            {
                using var searcher = new ManagementObjectSearcher("Select Name from Win32_Processor");
                foreach (var obj in searcher.Get())
                {
                    _cpuModel = obj["Name"]?.ToString() ?? "Unknown CPU";
                    break;
                }

                using var searcher2 = new ManagementObjectSearcher("Select TotalVisibleMemorySize from Win32_OperatingSystem");
                foreach (var obj in searcher2.Get())
                {
                    var totalKb = double.Parse(obj["TotalVisibleMemorySize"].ToString() ?? "0");
                    _totalRamMb = totalKb / 1024;
                    _ramTotalText = $"{Math.Round(_totalRamMb / 1024, 0)} GB";
                    break;
                }
            }
            catch { /* Fallback to defaults on error */ }
        });
    }

    private void UpdateMetrics()
    {
        try
        {
            _lastCpuUsage = _cpuCounter.NextValue();
            
            // Optimized RAM check using PerformanceCounter instead of WMI
            if (_totalRamMb > 0)
            {
                var availableMb = _ramCounter.NextValue();
                var usedMb = _totalRamMb - availableMb;
                _lastRamUsage = (usedMb / _totalRamMb) * 100;
            }

            MetricsUpdated?.Invoke(_lastCpuUsage, _lastRamUsage);
        }
        catch { /* Ignore errors during periodic updates */ }
    }

    public void Dispose()
    {
        _timer.Dispose();
        _cpuCounter.Dispose();
        _ramCounter.Dispose();
    }
}
