using System.Text.RegularExpressions;
using WindowsUtilities.Core.Common;

namespace WindowsUtilities.Core.Execution;

/// <summary>
/// Professional API Service for WinGet operations.
/// Encapsulates all WinGet logic into a clean, async, and error-resilient interface.
/// </summary>
public class WinGetApiService
{
    private static readonly Lazy<WinGetApiService> _instance = new(() => new WinGetApiService());
    public static WinGetApiService Instance => _instance.Value;

    private readonly ProcessRunner _processRunner = new();

    private WinGetApiService() { }

    /// <summary>
    /// Fetches all packages that have available updates.
    /// </summary>
    public async Task<List<WinGetPackage>> GetUpgradablePackagesAsync(bool includeUnknown = false)
    {
        try
        {
            var args = "upgrade";
            if (includeUnknown)
                args += " --include-unknown";

            var result = await _processRunner.RunAsync("winget", args);

            // UPGRADES_AVAILABLE is -1978335189
            if (result.Success || result.ExitCode == -1978335189)
            {
                return ParseUpgradeOutput(result.StandardOutput);
            }
        }
        catch (Exception)
        {
            // Fail gracefully
        }

        return new List<WinGetPackage>();
    }

    /// <summary>
    /// Executes a silent update for a specific package.
    /// </summary>
    public async Task<bool> UpdatePackageAsync(string packageId, Action<string>? onLog = null)
    {
        try
        {
            var result = await _processRunner.RunAsync(
                "winget",
                $"upgrade --id \"{packageId}\" --silent --accept-source-agreements --accept-package-agreements",
                onOutputLine: onLog);

            return result.Success;
        }
        catch (Exception ex)
        {
            onLog?.Invoke("API Error: " + ex.Message);
            return false;
        }
    }

    #region Internal Parsing Logic (Dynamic Header-Sensing)
    
    private List<WinGetPackage> ParseUpgradeOutput(string output)
    {
        var packages = new List<WinGetPackage>();
        if (string.IsNullOrWhiteSpace(output)) return packages;

        var lines = output.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        
        int idStart = -1, verStart = -1, availStart = -1;

        foreach (var line in lines)
        {
            // Detect header line (supports Spanish and English)
            if (line.Contains("Id") && (line.Contains("Versión") || line.Contains("Version") || line.Contains("Disponible")))
            {
                idStart = line.IndexOf("Id");
                verStart = line.IndexOf("Versión") != -1 ? line.IndexOf("Versión") : line.IndexOf("Version");
                availStart = line.IndexOf("Disponible") != -1 ? line.IndexOf("Disponible") : line.IndexOf("Available");
                continue;
            }

            // Skip divider or empty lines
            if (line.Contains("---") || string.IsNullOrWhiteSpace(line.Trim())) continue;

            // If we have found a header, try to parse subsequent lines as rows
            if (idStart != -1 && verStart != -1 && availStart != -1)
            {
                // Skip lines that are obviously NOT package rows (like summaries)
                if (line.Contains("actualizaciones disponibles") || 
                    line.Contains("upgrades available") ||
                    line.Contains("Los siguientes paquetes") || 
                    line.Contains("The following packages"))
                {
                    continue;
                }

                // Verify the line has enough content to reach the columns
                if (line.Length < availStart) continue;

                try
                {
                    var name = line.Substring(0, idStart).Trim();
                    var id = line.Substring(idStart, verStart - idStart).Trim();
                    var version = line.Substring(verStart, availStart - verStart).Trim();
                    
                    // Available version might be followed by Source column
                    var remaining = line.Substring(availStart).Trim();
                    var available = remaining.Split(' ', '\t')[0]; // Take only the first word (version)

                    if (!string.IsNullOrEmpty(id) && (id.Contains(".") || id.Any(char.IsUpper)))
                    {
                        // Clean ID from potential trailing garbage if headers were misaligned
                        id = id.Split(' ')[0];

                        if (!packages.Any(p => p.Id == id) && id.ToLower() != "id")
                        {
                            packages.Add(new WinGetPackage
                            {
                                Name = name,
                                Id = id,
                                Version = version,
                                AvailableVersion = available
                            });
                        }
                    }
                }
                catch { /* Skip malformed row */ }
            }
        }

        return packages;
    }

    #endregion
}

public class WinGetPackage
{
    public string Name { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string AvailableVersion { get; set; } = string.Empty;
}
