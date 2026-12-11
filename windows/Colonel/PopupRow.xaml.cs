using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Colonel;

/// One row of the popup: the emoji, and its shortcode with the letters typed in bold.
/// The popup keeps a fixed set of these and changes their text, because building new rows on
/// every key press is what made a list control slow.
internal sealed partial class PopupRow : UserControl
{
    private readonly Picture picture;
    private bool selected, pointerOver;
    private PopupLook? look;

    public PopupRow(Action picked)
    {
        InitializeComponent();
        picture = new Picture(Glyph);
        PointerEntered += (_, _) => { pointerOver = true; UpdateState(); };
        PointerExited += (_, _) => { pointerOver = false; UpdateState(); };
        PointerCanceled += (_, _) => { pointerOver = false; UpdateState(); };
        Tapped += (_, _) => picked();
    }

    public void Set(Emoji emoji, string query, bool isSelected, PopupLook look, Brush highlight)
    {
        if (look != this.look)
        {
            this.look = look;
            Back.Height = look.RowHeight;
            Box.Width = new GridLength(look.EmojiBox);
            Glyph.Width = Glyph.Height = look.EmojiBox;
            Label.FontSize = look.TextSize;
            Pill.Height = look.RowHeight / 2;
        }
        Pill.Fill = highlight;
        var alias = emoji.Alias;
        var q = query.ToLowerInvariant();
        var at = alias.IndexOf(q, StringComparison.Ordinal);
        picture.Show(EmojiImages.Pixels(emoji.Char));
        Before.Text = at < 0 ? alias : alias[..at];
        Hit.Text = at < 0 ? "" : alias.Substring(at, q.Length);
        After.Text = at < 0 ? "" : alias[(at + q.Length)..];
        selected = isSelected;
        UpdateState();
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
