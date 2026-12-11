using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Colonel;

/// One emoji in the popup's grid layout. Like PopupRow, the popup keeps a fixed set of these.
internal sealed partial class PopupCell : UserControl
{
    private readonly Picture picture;
    private bool selected, pointerOver;

    public PopupCell(Action picked)
    {
        InitializeComponent();
        picture = new Picture(Glyph);
        PointerEntered += (_, _) => { pointerOver = true; UpdateState(); };
        PointerExited += (_, _) => { pointerOver = false; UpdateState(); };
        PointerCanceled += (_, _) => { pointerOver = false; UpdateState(); };
        Tapped += (_, _) => picked();
    }

    public void Set(Emoji emoji, bool isSelected, PopupLook look, Brush highlight)
    {
        Back.Width = Back.Height = look.Cell;
        Glyph.Width = Glyph.Height = look.EmojiBox;
        Ring.BorderBrush = highlight;
        picture.Show(EmojiImages.Pixels(emoji.Char));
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
