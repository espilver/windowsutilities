using System.Windows;

namespace WindowsUtilities.App.Localization;

/// <summary>
/// Singleton manager to fetch localized strings that cannot be bound directly in XAML.
/// </summary>
public class LocalizationManager
{
    private static readonly LocalizationManager _instance = new();
    
    // Singleton Instance
    public static LocalizationManager Instance => _instance;

    private LocalizationManager() { }

    /// <summary>
    /// Fetches a localized string by key from the currently loaded resource dictionaries.
    /// Returns the key wrapped in # if not found.
    /// </summary>
    public string GetString(string key)
    {
        if (Application.Current != null && Application.Current.TryFindResource(key) is string str)
        {
            return str;
        }
        return $"#{key}#";
    }
}
