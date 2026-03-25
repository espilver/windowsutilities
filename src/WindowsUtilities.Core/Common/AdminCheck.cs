using System.Security.Principal;

namespace WindowsUtilities.Core.Common;

/// <summary>
/// Provides helper methods for checking and managing administrative privileges.
/// </summary>
public static class AdminCheck
{
    /// <summary>
    /// Determines whether the current process is running with Administrator privileges.
    /// </summary>
    public static bool IsRunningAsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
