using System.Windows;

namespace WindowsUtilities.App.Helpers;

/// <summary>
/// Manages runtime switching of theme and language resource dictionaries.
/// </summary>
public static class ThemeManager
{
    private const string ThemePrefix = "Themes/";
    private const string LangPrefix = "Localization/";

    /// <summary>
    /// Applies the given theme ("dark" or "light") by swapping the theme resource dictionary.
    /// </summary>
    public static void ApplyTheme(string theme)
    {
        var app = Application.Current;
        var themeUri = theme == "light"
            ? new Uri($"{ThemePrefix}FluentLight.xaml", UriKind.Relative)
            : new Uri($"{ThemePrefix}FluentDark.xaml", UriKind.Relative);

        // Remove existing theme dictionary (first one is always theme)
        RemoveByPrefix(app.Resources.MergedDictionaries, ThemePrefix);

        // Insert theme as first dictionary
        var dict = new ResourceDictionary { Source = themeUri };
        app.Resources.MergedDictionaries.Insert(0, dict);

        // Update Mica/TitleBar for the main window if it exists
        if (app.MainWindow != null)
        {
            MicaHelper.Apply(app.MainWindow, theme == "dark");
        }
    }

    /// <summary>
    /// Applies the given language ("en" or "es") by swapping the language resource dictionary.
    /// </summary>
    public static void ApplyLanguage(string lang)
    {
        var app = Application.Current;
        var langUri = new Uri($"{LangPrefix}Strings.{lang}.xaml", UriKind.Relative);

        // Remove existing language dictionary
        RemoveByPrefix(app.Resources.MergedDictionaries, LangPrefix);

        // Add language dictionary at the end (overrides theme defaults)
        var dict = new ResourceDictionary { Source = langUri };
        app.Resources.MergedDictionaries.Add(dict);
    }

    /// <summary>
    /// Applies both theme and language from UserSettings.
    /// </summary>
    public static void ApplyAll()
    {
        var settings = UserSettings.Instance;
        ApplyTheme(settings.EffectiveTheme);
        ApplyLanguage(settings.EffectiveLanguage);
    }

    private static void RemoveByPrefix(System.Collections.ObjectModel.Collection<ResourceDictionary> dicts, string prefix)
    {
        for (int i = dicts.Count - 1; i >= 0; i--)
        {
            var src = dicts[i].Source?.OriginalString;
            if (src != null && src.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                dicts.RemoveAt(i);
        }
    }
}
