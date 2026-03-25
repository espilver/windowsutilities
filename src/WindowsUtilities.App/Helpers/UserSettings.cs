using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace WindowsUtilities.App.Helpers;

/// <summary>
/// Persists user preferences (theme, language) to a JSON file in %APPDATA%.
/// </summary>
public class UserSettings : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WindowsUtilities");
    private static readonly string SettingsFile = Path.Combine(SettingsDir, "settings.json");

    private static UserSettings? _instance;
    public static UserSettings Instance => _instance ??= Load();

    private string _theme = "system";
    public string Theme 
    { 
        get => _theme; 
        set { if (_theme != value) { _theme = value; OnPropertyChanged(); } }
    }

    private string _language = "system";
    public string Language 
    { 
        get => _language; 
        set { if (_language != value) { _language = value; OnPropertyChanged(); } }
    }

    private bool _runAtStartup = false;
    public bool RunAtStartup 
    { 
        get => _runAtStartup; 
        set { if (_runAtStartup != value) { _runAtStartup = value; OnPropertyChanged(); } }
    }

    private bool _compactSidebar = false;
    public bool CompactSidebar 
    { 
        get => _compactSidebar; 
        set { if (_compactSidebar != value) { _compactSidebar = value; OnPropertyChanged(); } }
    }

    private bool _backgroundScan = true;
    public bool BackgroundScan 
    { 
        get => _backgroundScan; 
        set { if (_backgroundScan != value) { _backgroundScan = value; OnPropertyChanged(); } }
    }

    /// <summary>
    /// Resolves the effective theme, falling back to system default.
    /// </summary>
    public string EffectiveTheme
    {
        get
        {
            if (Theme != "system") return Theme;
            // Read Windows registry for apps dark mode
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                if (val is int i) return i == 0 ? "dark" : "light";
            }
            catch { }
            return "dark";
        }
    }

    /// <summary>
    /// Resolves the effective language, falling back to system culture.
    /// </summary>
    public string EffectiveLanguage
    {
        get
        {
            if (Language != "system") return Language;
            var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return culture == "es" ? "es" : "en";
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFile, json);
        }
        catch { }
    }

    private static UserSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var json = File.ReadAllText(SettingsFile);
                return JsonSerializer.Deserialize<UserSettings>(json) ?? new UserSettings();
            }
        }
        catch { }
        return new UserSettings();
    }

    /// <summary>Force reload from disk.</summary>
    public static void Reload() => _instance = Load();
}
