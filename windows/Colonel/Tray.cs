using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Colonel;

/// The icon in the notification area and its menu, as MenuBarExtra and MenuView in Views.swift.
/// A plain Win32 menu, which is what Windows' own tray icons use. Runs on the UI thread.
internal sealed class Tray : IDisposable
{
    private const uint CallbackMessage = 0x8001; // WM_APP + 1
    private const int EnabledItem = 1, SkipItem = 2, SettingsItem = 3, QuitItem = 4;

    private readonly AppState state;
    private readonly Action openSettings;
    private readonly nint window;
    private readonly WndProc proc; // kept so the garbage collector doesn't free it
    private readonly uint taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private nint icon;

    public Tray(AppState state, Action openSettings)
    {
        this.state = state;
        this.openSettings = openSettings;
        proc = OnMessage;
        var type = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
            hInstance = GetModuleHandleW(null),
            lpszClassName = "Colonel tray",
        };
        RegisterClassExW(ref type);
        // A hidden window that's never shown: the icon's clicks come to it, and so do theme changes,
        // which a message-only window wouldn't get.
        window = CreateWindowExW(0, "Colonel tray", "Colonel", 0x80000000 /* WS_POPUP */, 0, 0, 0, 0, 0, 0, type.hInstance, 0);
        // Menus follow Windows' light or dark mode. Windows has no documented call for this; these are
        // what its own apps use, and on Windows 10 1809 the first is AllowDarkModeForApp, which takes true.
        try
        {
            SetPreferredAppMode(1); // allow dark
            AllowDarkModeForWindow(window, true);
            FlushMenuThemes();
        }
        catch (EntryPointNotFoundException) { }
        Add();
        state.Changed += Update;
    }

    private static bool TaskbarIsLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int light && light != 0;
    }

    private NOTIFYICONDATAW Data(uint flags)
    {
        var app = state.FrontApp;
        var tip = !Prefs.Current.Enabled ? "Colonel (off)"
            : !state.ActiveInFrontApp && app != null ? $"Colonel (off in {app.Name})" : "Colonel";
        return new NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = window,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = CallbackMessage,
            hIcon = icon,
            szTip = tip.Length > 127 ? tip[..127] : tip,
            szInfo = "",
            szInfoTitle = "",
            uVersion = 4,
        };
    }

    private void Add()
    {
        LoadIcon();
        var data = Data(NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        Shell_NotifyIconW(NIM_ADD, ref data);
        Shell_NotifyIconW(NIM_SETVERSION, ref data);
    }

    /// Faded when Colonel is off in the app in front, like the Mac's menu-bar icon.
    private void LoadIcon()
    {
        var name = (TaskbarIsLight() ? "TrayLight" : "TrayDark") + (state.ActiveInFrontApp ? "" : "Off");
        var size = GetSystemMetricsForDpi(49 /* SM_CXSMICON */, GetDpiForWindow(window));
        var next = LoadImageW(0, Path.Combine(AppContext.BaseDirectory, "Assets", name + ".ico"), 1 /* IMAGE_ICON */, size, size, 0x10 /* LR_LOADFROMFILE */);
        if (icon != 0) DestroyIcon(icon);
        icon = next;
    }

    private void Update()
    {
        LoadIcon();
        var data = Data(NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        Shell_NotifyIconW(NIM_MODIFY, ref data);
    }

    private nint OnMessage(nint hwnd, uint message, nint wParam, nint lParam)
    {
        if (message == CallbackMessage)
        {
            switch ((uint)(lParam & 0xFFFF))
            {
                case 0x007B: // WM_CONTEXTMENU: a right-click, or the menu key
                case 0x0400: // NIN_SELECT: a click
                case 0x0401: // NIN_KEYSELECT: Enter or Space
                    ShowMenu((short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF));
                    break;
            }
            return 0;
        }
        if (message == taskbarCreated)
        {
            Add(); // Explorer restarted and forgot the icon
            return 0;
        }
        if (message == 0x001A /* WM_SETTINGCHANGE */ && lParam != 0 && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet")
        {
            Update(); // light or dark taskbar
            FlushMenuThemes();
        }
        if (message == 0x02E0 /* WM_DPICHANGED */) Update();
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private void ShowMenu(int x, int y)
    {
        var settings = Prefs.Current;
        var app = state.FrontApp;
        var menu = CreatePopupMenu();
        AppendMenuW(menu, settings.Enabled ? MF_CHECKED : 0, EnabledItem, "Enabled");
        if (app != null)
        {
            AppendMenuW(menu, settings.Skipped.Contains(app.Exe) ? MF_CHECKED : 0, SkipItem, $"Disable in {app.Name.Replace("&", "&&")}");
        }
        AppendMenuW(menu, MF_SEPARATOR, 0, null);
        AppendMenuW(menu, 0, SettingsItem, "Settings");
        AppendMenuW(menu, MF_SEPARATOR, 0, null);
        AppendMenuW(menu, 0, QuitItem, "Quit Colonel");
        // Without this the menu stays open when clicking elsewhere.
        SetForegroundWindow(window);
        var chosen = TrackPopupMenuEx(menu, 0x0100 /* TPM_RETURNCMD */ | 0x0002 /* TPM_RIGHTBUTTON */, x, y, window, 0);
        PostMessageW(window, 0, 0, 0);
        DestroyMenu(menu);
        switch (chosen)
        {
            case EnabledItem:
                Prefs.Update(s => s with { Enabled = !s.Enabled });
                break;
            case SkipItem when app != null:
                state.SetSkipped(app.Exe, !settings.Skipped.Contains(app.Exe));
                break;
            case SettingsItem:
                openSettings();
                break;
            case QuitItem:
                Dispose();
                Microsoft.UI.Xaml.Application.Current.Exit();
                break;
        }
    }

    public void Dispose()
    {
        var data = Data(0);
        Shell_NotifyIconW(NIM_DELETE, ref data);
        if (icon != 0) DestroyIcon(icon);
    }

    // MARK: Win32

    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETVERSION = 4;
    private const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_SHOWTIP = 0x80;
    private const uint MF_CHECKED = 0x8, MF_SEPARATOR = 0x800;

    private delegate nint WndProc(nint hwnd, uint message, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize, style;
        public nint lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName, lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public nint hWnd;
        public uint uID, uFlags, uCallbackMessage;
        public nint hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public nint hBalloonIcon;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(ref WNDCLASSEXW type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowExW(uint exStyle, string className, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")] private static extern nint DefWindowProcW(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATAW data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint LoadImageW(nint instance, string name, uint type, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenuW(nint menu, uint flags, nint id, string? text);
    [DllImport("user32.dll")] private static extern int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint hwnd, nint parameters);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("uxtheme.dll", EntryPoint = "#135")] private static extern int SetPreferredAppMode(int mode);
    [DllImport("uxtheme.dll", EntryPoint = "#133")] private static extern bool AllowDarkModeForWindow(nint hwnd, bool allow);
    [DllImport("uxtheme.dll", EntryPoint = "#136")] private static extern void FlushMenuThemes();
}
