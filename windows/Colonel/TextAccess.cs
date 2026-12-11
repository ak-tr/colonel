using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using static Colonel.Native;

namespace Colonel;

/// Asks the app in front about its text: where the caret is, whether it's a password field, and to
/// select what was typed. The Mac app's "Accessibility lookups". These calls go to another process and
/// can be slow, so they run on the thread pool, never on the hook or UI thread.
internal static unsafe class TextAccess
{
    private static readonly Lazy<IUIAutomation2> automation = new(() =>
    {
        var a = (IUIAutomation2)new CUIAutomation8();
        // An app that's hung shouldn't hold up typing for long.
        a.ConnectionTimeout = 250;
        a.TransactionTimeout = 250;
        return a;
    });

    /// The bottom-right of the character before the caret, in screen pixels, and the line's height.
    /// Null when the app won't say, and then the mouse pointer stands in.
    public static (POINT Point, int LineHeight)? CaretAnchor()
    {
        // The system caret, which classic Windows text boxes use and many other apps move for magnifiers.
        var thread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var info = new GUITHREADINFO { cbSize = (uint)sizeof(GUITHREADINFO) };
        if (GetGUIThreadInfo(thread, ref info) && info.hwndCaret != 0 && info.rcCaret.Bottom > info.rcCaret.Top)
        {
            var p = new POINT { X = info.rcCaret.Right, Y = info.rcCaret.Bottom };
            ClientToScreen(info.hwndCaret, ref p);
            return (p, info.rcCaret.Bottom - info.rcCaret.Top);
        }

        // UI Automation, which modern apps, Office and browsers support.
        try
        {
            if (CaretRange(Focused()) is { } caret)
            {
                // Empty ranges often have no bounds, so ask for the character before the caret.
                var probe = caret.Clone();
                probe.MoveEndpointByUnit(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, TextUnit.TextUnit_Character, -1);
                foreach (var range in new[] { probe, caret })
                {
                    var r = Bounds(range);
                    if (r.Length >= 4 && r[^1] > 0)
                    {
                        // The last line's rectangle: left, top, width, height.
                        var (x, y, w, h) = (r[^4], r[^3], r[^2], r[^1]);
                        return (new POINT { X = (int)(x + w), Y = (int)(y + h) }, (int)h);
                    }
                }
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { }

        // The older MSAA caret, which Chromium-based apps answer.
        try
        {
            if (PInvoke.AccessibleObjectFromWindow<IAccessible>((HWND)GetForegroundWindow(), 0xFFFFFFF8 /* OBJID_CARET */, out var caret).Succeeded)
            {
                caret.accLocation(out var left, out var top, out var width, out var height, 0);
                if (height > 0 && (left != 0 || top != 0)) return (new POINT { X = left + width, Y = top + height }, height);
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { }
        return null;
    }

    public static bool FocusedIsPassword()
    {
        try
        {
            return Focused()?.CurrentIsPassword == true;
        }
        catch (COMException)
        {
            return false;
        }
    }

    /// Whether each kind of text box (app, UI framework, control class) really selects when asked.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> selects = new();

    /// Selects `text` if it's just before the caret and calls `typeOver`, which replaces it in one step.
    /// Returns false if the app won't select it, and then the caller deletes it with backspaces.
    ///
    /// The selection mustn't reach the screen. Everything slow is asked first, and the select and the typing
    /// go together just after the screen updates. Some apps say they selected but don't, which only shows
    /// by asking again, and the app answers only once it has drawn the selection. So that check is made
    /// the first time for each kind of text box, and remembered.
    public static bool ReplaceBeforeCaret(string text, Action typeOver)
    {
        try
        {
            var element = Focused();
            if (CaretRange(element) is not { } caret
                || element!.GetCurrentPattern(UIA_PATTERN_ID.UIA_TextPatternId) is not IUIAutomationTextPattern pattern) return false;
            var kind = $"{element.CurrentProcessId} {Take(element.CurrentFrameworkId)} {Take(element.CurrentClassName)}";
            if (selects.TryGetValue(kind, out var works) && !works) return false;
            // Only when nothing is selected.
            if (caret.CompareEndpoints(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, caret,
                                       TextPatternRangeEndpoint.TextPatternRangeEndpoint_End) != 0) return false;
            var length = EmojiSearch.Length(text);
            var range = caret.Clone();
            if (range.MoveEndpointByUnit(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, TextUnit.TextUnit_Character, -length) != -length
                || Text(range) != text) return false;
            _ = DwmFlush();
            range.Select();
            if (!works)
            {
                var selection = pattern.GetSelection();
                works = selection is { Length: > 0 } && Text(selection.GetElement(0)) == text;
                selects[kind] = works;
                Log.Write($"{(works ? "can" : "can't")} select in {kind}");
                if (!works)
                {
                    caret.Select();
                    return false;
                }
            }
            typeOver();
            return true;
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            return false;
        }
    }

    private static string Text(IUIAutomationTextRange range) => Take(range.GetText(-1));

    /// A string UI Automation made for us, which we then free.
    private static string Take(BSTR text)
    {
        if (text.Value == null) return "";
        try
        {
            return Marshal.PtrToStringBSTR((nint)text.Value);
        }
        finally
        {
            Marshal.FreeBSTR((nint)text.Value);
        }
    }

    private static IUIAutomationElement? Focused()
    {
        try
        {
            return automation.Value.GetFocusedElement();
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// The empty range at the caret.
    private static IUIAutomationTextRange? CaretRange(IUIAutomationElement? element)
    {
        if (element == null) return null;
        if (element.GetCurrentPattern(UIA_PATTERN_ID.UIA_TextPattern2Id) is IUIAutomationTextPattern2 text2)
        {
            BOOL active;
            if (text2.GetCaretRange(&active) is { } range) return range;
        }
        if (element.GetCurrentPattern(UIA_PATTERN_ID.UIA_TextPatternId) is IUIAutomationTextPattern text
            && text.GetSelection() is { Length: > 0 } selection)
        {
            return selection.GetElement(0);
        }
        return null;
    }

    /// Left, top, width and height for each line of the range, in screen pixels.
    private static double[] Bounds(IUIAutomationTextRange range)
    {
        var array = range.GetBoundingRectangles();
        if (array == null) return [];
        try
        {
            if (SafeArrayGetUBound(array, 1, out var upper) != 0 || SafeArrayAccessData(array, out var data) != 0) return [];
            var bounds = new ReadOnlySpan<double>(data, upper + 1).ToArray();
            SafeArrayUnaccessData(array);
            return bounds;
        }
        finally
        {
            SafeArrayDestroy(array);
        }
    }
}
