using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Colonel;

/// A row of settings like those in Windows' Settings app: an icon, a name and a description on the left,
/// and a control on the right. Its look is in App.xaml.
public sealed partial class Card : ContentControl
{
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(nameof(Header), typeof(string), typeof(Card), new PropertyMetadata("", Changed));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(string), typeof(Card), new PropertyMetadata("", Changed));
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(Card), new PropertyMetadata("", Changed));
    public static readonly DependencyProperty PictureProperty = DependencyProperty.Register(nameof(Picture), typeof(ImageSource), typeof(Card), new PropertyMetadata(null, Changed));

    public Card() => DefaultStyleKey = typeof(Card);

    public string Header { get => (string)GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    /// A Segoe Fluent Icons glyph.
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    /// A picture in place of the glyph, such as an app's icon.
    public ImageSource? Picture { get => (ImageSource?)GetValue(PictureProperty); set => SetValue(PictureProperty, value); }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        Show();
        // Screen readers name the control after its card, as Windows' Settings app does.
        if (Content is DependencyObject control && string.IsNullOrEmpty(Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(control)))
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control, Header);
    }

    private static void Changed(DependencyObject card, DependencyPropertyChangedEventArgs _) => ((Card)card).Show();

    /// Hides the parts with nothing in them, so the rest stays centred.
    private void Show()
    {
        if (GetTemplateChild("DescriptionText") is FrameworkElement description)
            description.Visibility = string.IsNullOrEmpty(Description) ? Visibility.Collapsed : Visibility.Visible;
        if (GetTemplateChild("GlyphIcon") is FrameworkElement glyph)
            glyph.Visibility = string.IsNullOrEmpty(Glyph) || Picture != null ? Visibility.Collapsed : Visibility.Visible;
        if (GetTemplateChild("PictureImage") is FrameworkElement picture)
            picture.Visibility = Picture == null ? Visibility.Collapsed : Visibility.Visible;
    }
}
