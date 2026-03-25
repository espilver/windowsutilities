using System.IO;
using System.Text.Json;
using System.Collections.Generic;

namespace WindowsUtilities.App.Services;

public static class SettingsService
{
    private static readonly string AppDataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "WindowsUtilities");

    private static readonly string SettingsPath = Path.Combine(AppDataFolder, "cleaner_settings.json");

    public static Dictionary<string, bool> LoadCleanerSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<Dictionary<string, bool>>(json) ?? new();
            }
        }
        catch { }
        return new();
    }

    public static void SaveCleanerSettings(Dictionary<string, bool> settings)
    {
        try
        {
            if (!Directory.Exists(AppDataFolder)) Directory.CreateDirectory(AppDataFolder);
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch { }
    }
}
