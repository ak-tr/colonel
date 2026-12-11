using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace Colonel;

/// One row of the popup: the emoji, and its shortcode with the letters typed in bold.
/// The popup keeps a fixed set of these and changes their text, because building new rows on
/// every key press is what made a list control slow.
internal sealed partial class PopupRow : UserControl
{
    private bool selected, pointerOver;
    /// This row's emoji picture, reused for each emoji it shows.
    private WriteableBitmap? picture;
    private byte[]? shown;

    public PopupRow(Action picked)
    {
        InitializeComponent();
        PointerEntered += (_, _) => { pointerOver = true; UpdateState(); };
        PointerExited += (_, _) => { pointerOver = false; UpdateState(); };
        PointerCanceled += (_, _) => { pointerOver = false; UpdateState(); };
        Tapped += (_, _) => picked();
    }

    public void Set(Emoji emoji, string query, bool isSelected)
    {
        var alias = emoji.Alias;
        var q = query.ToLowerInvariant();
        var at = alias.IndexOf(q, StringComparison.Ordinal);
        ShowPicture(EmojiImages.Pixels(emoji.Char));
        Before.Text = at < 0 ? alias : alias[..at];
        Hit.Text = at < 0 ? "" : alias.Substring(at, q.Length);
        After.Text = at < 0 ? "" : alias[(at + q.Length)..];
        selected = isSelected;
        UpdateState();
    }

    /// Copying pixels into the same picture is much quicker than making a new one.
    private void ShowPicture(byte[]? pixels)
    {
        if (ReferenceEquals(pixels, shown)) return;
        shown = pixels;
        if (pixels == null)
        {
            Glyph.Source = null;
            return;
        }
        var size = (int)Math.Sqrt(pixels.Length / 4);
        if (picture == null || picture.PixelWidth != size) picture = new WriteableBitmap(size, size);
        using (var stream = picture.PixelBuffer.AsStream()) stream.Write(pixels);
        picture.Invalidate();
        Glyph.Source = picture;
    }

    private void UpdateState() => VisualStateManager.GoToState(this,
        (selected, pointerOver) switch
        {
            (true, true) => "SelectedPointerOver",
            (true, false) => "Selected",
            (false, true) => "PointerOver",
            _ => "Normal",
        }, false);
}
