using System.Windows.Input;
using WindowsUtilities.App.Commands;
using WindowsUtilities.App.Helpers;

namespace WindowsUtilities.App.ViewModels;

/// <summary>
/// ViewModel for the Settings page — theme and language selectors.
/// </summary>
public class SettingsViewModel : ViewModelBase
{
    private string _selectedTheme;
    private string _selectedLanguage;

    public SettingsViewModel()
    {
        var settings = UserSettings.Instance;
        _selectedTheme = settings.Theme;
        _selectedLanguage = settings.Language;
    }

    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetProperty(ref _selectedTheme, value))
            {
                UserSettings.Instance.Theme = value;
                UserSettings.Instance.Save();
                ThemeManager.ApplyTheme(UserSettings.Instance.EffectiveTheme);
            }
        }
    }

    public string SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (SetProperty(ref _selectedLanguage, value))
            {
                UserSettings.Instance.Language = value;
                UserSettings.Instance.Save();
                ThemeManager.ApplyLanguage(UserSettings.Instance.EffectiveLanguage);
            }
        }
    }

    public bool RunAtStartup
    {
        get => UserSettings.Instance.RunAtStartup;
        set
        {
            if (UserSettings.Instance.RunAtStartup != value)
            {
                UserSettings.Instance.RunAtStartup = value;
                UserSettings.Instance.Save();
                SetStartup(value);
                OnPropertyChanged();
            }
        }
    }

    public bool CompactSidebar
    {
        get => UserSettings.Instance.CompactSidebar;
        set
        {
            if (UserSettings.Instance.CompactSidebar != value)
            {
                UserSettings.Instance.CompactSidebar = value;
                UserSettings.Instance.Save();
                // We'll need to notify MainViewModel if it's bound.
                // For now, let's assume it's bound to the singleton.
                OnPropertyChanged();
            }
        }
    }

    public bool BackgroundScan
    {
        get => UserSettings.Instance.BackgroundScan;
        set
        {
            if (UserSettings.Instance.BackgroundScan != value)
            {
                UserSettings.Instance.BackgroundScan = value;
                UserSettings.Instance.Save();
                OnPropertyChanged();
            }
        }
    }

    private void SetStartup(bool enable)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return;

            if (enable)
            {
                string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
                key.SetValue("WindowsUtilities", $"\"{exePath}\" --minimized");
            }
            else
            {
                key.DeleteValue("WindowsUtilities", false);
            }
        }
        catch { }
    }
}
