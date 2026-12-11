using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.DirectWrite;

namespace Colonel;

/// Which emoji this Windows can draw. Windows 10's emoji font stopped at Emoji 12, and Windows 11's
/// gains new emoji a year or so after Unicode adds them; the others would show as boxes, or as their
/// parts side by side. Asking the font itself covers every version of Windows.
internal static unsafe class EmojiSupport
{
    /// The emoji, without those the emoji font lacks.
    public static List<Emoji> Filter(List<Emoji> all)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            PInvoke.DWriteCreateFactory(DWRITE_FACTORY_TYPE.DWRITE_FACTORY_TYPE_SHARED, out IDWriteFactory dwrite).ThrowOnFailure();
            dwrite.GetSystemFontCollection(out var fonts, false);
            fonts.FindFamilyName("Segoe UI Emoji", out var index, out var exists);
            if (!exists) return all;
            fonts.GetFontFamily(index, out var family);
            family.GetFirstMatchingFont(DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_NORMAL, DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_NORMAL,
                DWRITE_FONT_STYLE.DWRITE_FONT_STYLE_NORMAL, out var font);
            dwrite.CreateTextFormat("Segoe UI Emoji", null, DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_NORMAL,
                DWRITE_FONT_STYLE.DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_NORMAL, 20, "en-us", out var format);
            float Width(string text)
            {
                dwrite.CreateTextLayout(text, (uint)text.Length, format, 1000, 1000, out var layout);
                layout.GetMetrics(out var metrics);
                return metrics.widthIncludingTrailingWhitespace;
            }
            var one = Width("😀");
            var supported = new Dictionary<string, bool>();
            bool Drawable(string emoji)
            {
                if (supported.TryGetValue(emoji, out var known)) return known;
                // Every character in the font (joiners and variation selectors aside), and drawn as one
                // picture: a sequence the font doesn't join comes out two or more emoji wide.
                var ok = emoji.EnumerateRunes().All(r => r.Value is 0x200D or 0xFE0F or 0xFE0E || Has(font, r.Value))
                    && Width(emoji) < one * 1.5;
                supported[emoji] = ok;
                return ok;
            }
            var kept = all.Where(e => Drawable(e.Char)).ToList();
            Log.Write($"{all.Count - kept.Count} emoji the font can't draw, checked in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
            return kept;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            Log.Write($"couldn't check the emoji font: {e.Message}");
            return all;
        }
    }

    private static bool Has(IDWriteFont font, int c)
    {
        font.HasCharacter((uint)c, out BOOL has);
        return has;
    }
}
