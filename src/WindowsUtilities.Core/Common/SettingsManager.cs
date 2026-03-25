using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace WindowsUtilities.Core.Common
{
    public class SettingsManager
    {
        private static readonly string AppDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WindowsUtilities");
        
        private static readonly string IgnoredPackagesPath = Path.Combine(AppDataPath, "ignored_packages.json");
        
        private static HashSet<string> _ignoredPackageIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object _lock = new object();

        static SettingsManager()
        {
            Load();
        }

        public static bool IsPackageIgnored(string packageId)
        {
            lock (_lock)
            {
                return _ignoredPackageIds.Contains(packageId);
            }
        }

        public static void IgnorePackage(string packageId)
        {
            lock (_lock)
            {
                if (_ignoredPackageIds.Add(packageId))
                {
                    Save();
                }
            }
        }

        public static void RestorePackage(string packageId)
        {
            lock (_lock)
            {
                if (_ignoredPackageIds.Remove(packageId))
                {
                    Save();
                }
            }
        }

        public static IEnumerable<string> GetIgnoredPackageIds()
        {
            lock (_lock)
            {
                return new List<string>(_ignoredPackageIds);
            }
        }

        private static void Load()
        {
            try
            {
                if (File.Exists(IgnoredPackagesPath))
                {
                    var json = File.ReadAllText(IgnoredPackagesPath);
                    var list = JsonSerializer.Deserialize<List<string>>(json);
                    if (list != null)
                    {
                        _ignoredPackageIds = new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
        }

        private static void Save()
        {
            try
            {
                if (!Directory.Exists(AppDataPath))
                {
                    Directory.CreateDirectory(AppDataPath);
                }

                var json = JsonSerializer.Serialize(new List<string>(_ignoredPackageIds));
                File.WriteAllText(IgnoredPackagesPath, json);
            }
            catch { }
        }
    }
}
