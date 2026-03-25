using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WindowsUtilities.App.Helpers;

/// <summary>
/// Extracts icons from executables and files using Shell32 for the Uninstaller and Installer views.
/// </summary>
public static class IconExtractor
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractIcon(IntPtr hInst, string lpszExeFileName, int nIconIndex);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint SHGetFileInfo(string pszPath, uint dwFileAttributes,
        ref SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

    private static readonly Dictionary<string, ImageSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Extracts an icon from an executable or display icon path.
    /// Supports formats: "path.exe", "path.exe,0", "path.ico".
    /// Returns null if extraction fails.
    /// </summary>
    public static ImageSource? GetIcon(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath))
            return null;

        // Normalize the path
        var cleanPath = iconPath.Trim().Trim('"');
        int iconIndex = 0;

        // Handle "path,index" format
        var commaIdx = cleanPath.LastIndexOf(',');
        if (commaIdx > 0)
        {
            if (int.TryParse(cleanPath[(commaIdx + 1)..].Trim(), out int idx))
                iconIndex = idx;
            cleanPath = cleanPath[..commaIdx].Trim();
        }

        // Handle environment variables
        cleanPath = Environment.ExpandEnvironmentVariables(cleanPath);

        if (!File.Exists(cleanPath))
            return null;

        // Check cache
        var cacheKey = $"{cleanPath}|{iconIndex}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return cached;

        ImageSource? result = null;

        try
        {
            // Try ExtractIcon first
            var hIcon = ExtractIcon(IntPtr.Zero, cleanPath, Math.Abs(iconIndex));
            if (hIcon != IntPtr.Zero && hIcon != (IntPtr)1)
            {
                result = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                result.Freeze();
                DestroyIcon(hIcon);
            }
            else
            {
                // Fallback: SHGetFileInfo
                var shinfo = new SHFILEINFO();
                var hr = SHGetFileInfo(cleanPath, FILE_ATTRIBUTE_NORMAL, ref shinfo,
                    (uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_ICON | SHGFI_SMALLICON);

                if (hr != 0 && shinfo.hIcon != IntPtr.Zero)
                {
                    result = Imaging.CreateBitmapSourceFromHIcon(
                        shinfo.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    result.Freeze();
                    DestroyIcon(shinfo.hIcon);
                }
            }
        }
        catch
        {
            // Silently fail — icon is cosmetic
        }

        _cache[cacheKey] = result;
        return result;
    }

    /// <summary>
    /// Tries multiple icon sources for a program: DisplayIcon, InstallLocation exe, UninstallString exe.
    /// </summary>
    public static ImageSource? GetBestIcon(string? displayIcon, string? installLocation, string? uninstallString)
    {
        // 1. Try DisplayIcon directly
        var icon = GetIcon(displayIcon);
        if (icon != null) return icon;

        // 2. Try finding exe in InstallLocation
        if (!string.IsNullOrWhiteSpace(installLocation))
        {
            var expanded = Environment.ExpandEnvironmentVariables(installLocation.Trim().Trim('"'));
            if (Directory.Exists(expanded))
            {
                try
                {
                    foreach (var exe in Directory.EnumerateFiles(expanded, "*.exe", SearchOption.TopDirectoryOnly))
                    {
                        icon = GetIcon(exe);
                        if (icon != null) return icon;
                    }
                }
                catch { }
            }
        }

        // 3. Try extracting exe from UninstallString
        if (!string.IsNullOrWhiteSpace(uninstallString))
        {
            var exePath = ExtractExePath(uninstallString);
            if (exePath != null)
            {
                icon = GetIcon(exePath);
                if (icon != null) return icon;
            }
        }

        return null;
    }

    private static string? ExtractExePath(string commandLine)
    {
        var cmd = commandLine.Trim();
        if (cmd.StartsWith('"'))
        {
            var endQuote = cmd.IndexOf('"', 1);
            return endQuote > 0 ? cmd[1..endQuote] : null;
        }

        var spaceIdx = cmd.IndexOf(' ');
        return spaceIdx > 0 ? cmd[..spaceIdx] : cmd;
    }
}
