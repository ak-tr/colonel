using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Colonel;

/// What the popup shows: its matches as a list or a grid, a header, or a note that nothing matched.
/// Used by the popup and by the preview in Settings.
internal sealed partial class PopupView : UserControl
{
    private const int MaxRows = 8, MaxCells = 10;
    private static readonly UISettings colours = new();

    private readonly List<PopupRow> rows = [];
    private readonly List<PopupCell> cells = [];
    private SolidColorBrush? highlight;

    /// A match was clicked.
    public event Action<int>? Picked;

    public PopupView()
    {
        InitializeComponent();
        for (var i = 0; i < MaxRows; i++)
        {
            var index = i;
            var row = new PopupRow(() => Picked?.Invoke(index));
            rows.Add(row);
            Rows.Children.Add(row);
        }
        for (var i = 0; i < PopupLook.Columns; i++) Cells.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var i = 0; i < MaxCells / PopupLook.Columns; i++) Cells.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < MaxCells; i++)
        {
            var index = i;
            var cell = new PopupCell(() => Picked?.Invoke(index));
            Grid.SetColumn(cell, i % PopupLook.Columns);
            Grid.SetRow(cell, i / PopupLook.Columns);
            cells.Add(cell);
            Cells.Children.Add(cell);
        }
    }

    public void Render(PopupContent content, PopupLook look)
    {
        var none = content.Matches.Length == 0;
        Empty.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = $"No emoji for “{content.Query}”";
        Header.Visibility = content.AllRelated && !none ? Visibility.Visible : Visibility.Collapsed;
        Header.Text = $"Related to “{content.Query}”";
        var brush = Highlight(look);
        var grid = look.Grid && !none;
        Rows.Visibility = look.Grid ? Visibility.Collapsed : Visibility.Visible;
        Cells.Visibility = NameLine.Visibility = grid ? Visibility.Visible : Visibility.Collapsed;
        for (var i = 0; i < rows.Count; i++)
        {
            var used = !look.Grid && i < content.Matches.Length;
            if (used) rows[i].Set(content.Matches[i], content.Query, i == content.Selection, look, brush);
            rows[i].Visibility = used ? Visibility.Visible : Visibility.Collapsed;
        }
        for (var i = 0; i < cells.Count; i++)
        {
            var used = grid && i < content.Matches.Length;
            if (used) cells[i].Set(content.Matches[i], i == content.Selection, look, brush);
            cells[i].Visibility = used ? Visibility.Visible : Visibility.Collapsed;
        }
        if (grid && content.Selection < content.Matches.Length)
        {
            NameText.Text = content.Matches[content.Selection].Alias;
            NameLine.FontSize = look.TextSize;
        }
    }

    /// The chosen colour, or Windows' accent colour as its controls use it in this theme.
    private SolidColorBrush Highlight(PopupLook look)
    {
        var colour = look.Highlight ?? colours.GetColorValue(ActualTheme == ElementTheme.Dark ? UIColorType.AccentLight2 : UIColorType.AccentDark1);
        if (highlight?.Color != colour) highlight = new SolidColorBrush(colour);
        return highlight;
    }
}

internal sealed record PopupContent(string Query, Emoji[] Matches, int Selection, bool AllRelated);
