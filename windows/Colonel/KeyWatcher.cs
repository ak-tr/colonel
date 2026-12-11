using static Colonel.Native;

namespace Colonel;

/// Sees every key press, click and app switch, as the event tap in Colonel.swift does on the Mac.
/// The hooks get their own thread: Windows quietly removes a hook that's slow to answer, and the
/// UI thread can be busy drawing.
internal sealed unsafe class KeyWatcher
{
    /// Marks the key events Colonel sends itself, so the hook lets them through.
    public static readonly nuint OwnEventMarker = unchecked((nuint)0x434F4C4F4E454CUL);

    private readonly AppState state;
    // Kept here so the garbage collector doesn't free them while Windows still calls them.
    private HookProc? keyProc, mouseProc;
    private WinEventProc? foregroundProc;

    public KeyWatcher(AppState state)
    {
        this.state = state;
        // Every key in every app waits for this thread, so it shouldn't wait behind other work.
        new Thread(Run) { IsBackground = true, Name = "Colonel hooks", Priority = ThreadPriority.Highest }.Start();
    }

    private void Run()
    {
        // A hook that's slow to answer is dropped by Windows for good, and the first search is slow
        // while .NET compiles it. So search once before listening.
        state.WarmUp();
        keyProc = OnKey;
        mouseProc = OnMouse;
        foregroundProc = (_, _, hwnd, _, _, _, _) => state.ForegroundChanged(hwnd);
        var module = GetModuleHandleW(null);
        var keys = SetWindowsHookExW(WH_KEYBOARD_LL, keyProc, module, 0);
        var mouse = SetWindowsHookExW(WH_MOUSE_LL, mouseProc, module, 0);
        Log.Write($"hooks: keyboard {keys != 0}, mouse {mouse != 0}");
        SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, foregroundProc, 0, 0, WINEVENT_OUTOFCONTEXT);
        while (GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(msg);
            DispatchMessageW(msg);
        }
    }

    /// Returning 1 swallows the key.
    private nint OnKey(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && wParam is WM_KEYDOWN or WM_SYSKEYDOWN)
        {
            var k = (KBDLLHOOKSTRUCT*)lParam;
            var own = (k->flags & LLKHF_INJECTED) != 0 && k->dwExtraInfo == OwnEventMarker;
            try
            {
                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                var swallow = !own && state.HandleKey((int)k->vkCode, k->scanCode);
                var took = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                if (took > 30) Log.Write($"slow key: {took:F0} ms");
                if (swallow) return 1;
            }
            catch (Exception e)
            {
                Log.Write(e.ToString());
            }
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    private nint OnMouse(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && wParam is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN)
        {
            state.HandleClick(((MSLLHOOKSTRUCT*)lParam)->pt);
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    private static readonly byte[] keyState = new byte[256];
    private static readonly char[] buffer = new char[8];

    /// What a key types in the foreground app's keyboard layout, or null for a dead key (like ´ before é).
    /// Only on the hook thread.
    public static string? Characters(int vk, uint scan, bool altGr)
    {
        // On-screen keyboards and other apps type characters Windows has no key for this way.
        if (vk == VK_PACKET) return ((char)scan).ToString();
        Array.Clear(keyState);
        foreach (var key in new[] { VK_SHIFT, VK_LSHIFT, VK_RSHIFT })
        {
            if (Down(key)) keyState[key] = 0x80;
        }
        if (altGr)
        {
            foreach (var key in new[] { VK_CONTROL, VK_LCONTROL, VK_MENU, VK_RMENU }) keyState[key] = 0x80;
        }
        if ((GetKeyState(VK_CAPITAL) & 1) != 0) keyState[VK_CAPITAL] = 1;
        var layout = GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out _));
        // Flag 4 leaves the keyboard state alone, so the app still gets its dead keys.
        var count = ToUnicodeEx((uint)vk, scan, keyState, buffer, buffer.Length, 4, layout);
        return count < 0 ? null : new string(buffer, 0, count);
    }
}
