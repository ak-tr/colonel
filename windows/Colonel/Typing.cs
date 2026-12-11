using System.Runtime.InteropServices;
using static Colonel.Native;

namespace Colonel;

/// Types into the app in front, as if from the keyboard.
internal static class Typing
{
    /// Deletes the characters before the caret and types `text`, as one burst of keys.
    /// Windows takes a few milliseconds to deliver a burst, and the app draws as the keys arrive, but the
    /// screen only shows what's drawn by its next update. So by default the burst goes just after one,
    /// leaving almost a whole update (about 16 ms) for it to land.
    public static void Replace(int deletes, string text, bool waitForScreen = true)
    {
        // As few keys as possible, since each takes a moment to deliver: Backspace held down (which repeats)
        // and let go once, and the text's keys all pressed before any is let go, so the two halves of an
        // emoji arrive together. Each UTF-16 unit is its own key, which is how Windows types text it has no
        // key for.
        var inputs = new List<INPUT>();
        for (var i = 0; i < deletes; i++) inputs.Add(Key(VK_BACK, '\0', 0));
        if (deletes > 0) inputs.Add(Key(VK_BACK, '\0', KEYEVENTF_KEYUP));
        foreach (var unit in text) inputs.Add(Key(0, unit, KEYEVENTF_UNICODE));
        foreach (var unit in text) inputs.Add(Key(0, unit, KEYEVENTF_UNICODE | KEYEVENTF_KEYUP));
        if (waitForScreen) _ = DwmFlush(); // fails harmlessly when nothing's composing
        SendInput((uint)inputs.Count, [.. inputs], Marshal.SizeOf<INPUT>());
    }

    private static INPUT Key(int vk, char scan, uint flags) => new()
    {
        type = INPUT_KEYBOARD,
        u = new INPUTUNION { ki = new KEYBDINPUT { wVk = (ushort)vk, wScan = scan, dwFlags = flags, dwExtraInfo = KeyWatcher.OwnEventMarker } },
    };
}
