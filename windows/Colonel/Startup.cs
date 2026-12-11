using Microsoft.Win32;

namespace Colonel;

/// Open at login, through the current user's Run key, which is what Task Manager's Startup apps and
/// Settings › Apps › Startup list and switch.
internal static class Startup
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    /// Where Task Manager and Settings keep their switch for each Run entry, without removing it.
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string Name = "Colonel";
    /// Passed when Windows starts Colonel at login, so it opens no window.
    public const string BackgroundArgument = "--background";

    private static string Command => $"\"{Environment.ProcessPath}\" {BackgroundArgument}";

    /// On only if there's an entry and it isn't switched off in Task Manager or Settings.
    public static bool IsOn
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(Run);
            if (run?.GetValue(Name) is not string) return false;
            using var approved = Registry.CurrentUser.OpenSubKey(Approved);
            // The first byte is odd (3) when switched off, even (2 or 6) when on.
            return approved?.GetValue(Name) is not byte[] { Length: > 0 } flags || (flags[0] & 1) == 0;
        }
    }

    public static void Set(bool on)
    {
        using var run = Registry.CurrentUser.CreateSubKey(Run);
        using var approved = Registry.CurrentUser.OpenSubKey(Approved, writable: true);
        approved?.DeleteValue(Name, throwOnMissingValue: false); // no switch: on
        if (on) run.SetValue(Name, Command);
        else run.DeleteValue(Name, throwOnMissingValue: false);
    }
}
