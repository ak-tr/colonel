using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static Colonel.Native;

namespace Colonel;

/// An app, by its exe name ("notepad.exe"), which is how skipped apps are kept.
internal sealed record AppInfo(string Exe, string Name, string? Path);

/// Which app a window belongs to, and the names to show for apps.
internal static class Apps
{
    private static readonly ConcurrentDictionary<string, AppInfo> byExe = new();

    /// Names for the apps skipped out of the box, for when they aren't running, and names Windows gets wrong.
    private static readonly Dictionary<string, string> knownNames = new()
    {
        ["slack.exe"] = "Slack",
        ["discord.exe"] = "Discord",
        ["githubdesktop.exe"] = "GitHub Desktop",
        ["ms-teams.exe"] = "Microsoft Teams",
        ["explorer.exe"] = "File Explorer", // its own description still says Windows Explorer
    };

    /// Windows of the taskbar and its menus, which come to the front when Colonel's tray icon is clicked.
    /// The app typed in before that is still the one the menu should name.
    private static readonly HashSet<string> shellClasses =
    [
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
        "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "Progman", "WorkerW", "#32768",
    ];

    /// The app a window belongs to, or null for the taskbar and desktop and for Colonel's own windows.
    public static AppInfo? OfWindow(nint window)
    {
        if (window == 0 || shellClasses.Contains(ClassName(window))) return null;
        GetWindowThreadProcessId(window, out var pid);
        if (pid == Environment.ProcessId) return null;
        var path = ProcessPath(pid);
        // Store apps such as Calculator run inside ApplicationFrameHost: look through it to the app.
        if (path != null && System.IO.Path.GetFileName(path).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
        {
            uint inner = 0;
            EnumChildWindows(window, (child, _) =>
            {
                GetWindowThreadProcessId(child, out var p);
                if (p == pid) return true;
                inner = p;
                return false;
            }, 0);
            if (inner != 0) path = ProcessPath(inner);
        }
        return path == null ? null : FromPath(path);
    }

    /// An app from its exe's path, named as Windows names it (its file description).
    public static AppInfo FromPath(string path)
    {
        var exe = System.IO.Path.GetFileName(path).ToLowerInvariant();
        if (byExe.TryGetValue(exe, out var known) && known.Path == path) return known;
        var name = knownNames.GetValueOrDefault(exe);
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            // Electron apps all describe themselves as "Electron", and Notepad as "Notepad.exe".
            name ??= new[] { info.FileDescription, info.ProductName }.Select(n => n?.Trim())
                .FirstOrDefault(n => !string.IsNullOrEmpty(n) && n != "Electron" && !n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var app = new AppInfo(exe, string.IsNullOrEmpty(name) ? System.IO.Path.GetFileNameWithoutExtension(path) : name, path);
        byExe[exe] = app;
        return app;
    }

    /// An app from its exe name, with what's known about it from this session or the apps running now.
    public static AppInfo FromExe(string exe)
    {
        if (byExe.TryGetValue(exe, out var known)) return known;
        foreach (var process in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(exe)))
        {
            using (process)
            {
                if (ProcessPath((uint)process.Id) is { } path) return FromPath(path);
            }
        }
        return new AppInfo(exe, knownNames.GetValueOrDefault(exe) ?? System.IO.Path.GetFileNameWithoutExtension(exe), null);
    }

    private static string? ProcessPath(uint pid)
    {
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == 0) return null;
        try
        {
            var name = new char[1024];
            var size = name.Length;
            return QueryFullProcessImageNameW(process, 0, name, ref size) ? new string(name, 0, size) : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private static string ClassName(nint window)
    {
        var name = new char[256];
        var length = GetClassNameW(window, name, name.Length);
        return new string(name, 0, Math.Max(length, 0));
    }

    private delegate bool EnumProc(nint window, nint data);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint parent, EnumProc proc, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, [Out] char[] name, int size);
}
