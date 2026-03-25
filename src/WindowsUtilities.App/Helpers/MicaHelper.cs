using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace WindowsUtilities.App.Helpers;

/// <summary>
/// Applies Windows 11 Mica backdrop and dark title bar via DWM APIs.
/// </summary>
public static class MicaHelper
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMWA_MICA_EFFECT = 2;    // Mica
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWA_BORDER_COLOR = 34;

    /// <summary>
    /// Enables Mica backdrop and sets dark/light mode on a WPF Window.
    /// </summary>
    public static void Apply(Window window, bool isDark)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        // Enable immersive dark/light mode
        int darkMode = isDark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

        // Enable Mica backdrop
        int backdropType = 3; // 3 = Mica Alt, 2 = Mica, 1 = Desktop Acrylic
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdropType, sizeof(int));

        // Set caption color
        int captionColor = isDark 
            ? ColorToInt(0x20, 0x20, 0x20)  // #202020 (Dark)
            : ColorToInt(0xF3, 0xF3, 0xF3); // #F3F3F3 (Light)
        DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));

        // Set border color
        int borderColor = isDark 
            ? ColorToInt(0x3A, 0x3A, 0x3A)  // #3A3A3A (Dark)
            : ColorToInt(0xE5, 0xE5, 0xE5); // #E5E5E5 (Light)
        DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
    }

    private static int ColorToInt(byte r, byte g, byte b)
    {
        return r | (g << 8) | (b << 16);
    }
}
