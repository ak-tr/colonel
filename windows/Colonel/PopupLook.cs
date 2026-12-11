using Windows.UI;

namespace Colonel;

/// How the popup looks and how big it is, from the Appearance settings, as PopupLook in Views.swift.
/// Sizes are in the popup's units (1/96 inch).
internal sealed record PopupLook(string Style, string Size, string Layout, Color? Highlight)
{
    public const int Columns = 5;

    public static PopupLook From(Settings s) =>
        new(s.Style == "solid" ? "solid" : "acrylic", s.Size is "small" or "large" ? s.Size : "medium",
            s.Layout == "grid" ? "grid" : "list", HighlightColor(s.Highlight, s.HighlightCustom));

    public bool Grid => Layout == "grid";
    public bool Acrylic => Style == "acrylic";
    private int Pick(int small, int medium, int large) => Size switch { "small" => small, "large" => large, _ => medium };

    /// A list row's height, without its margin.
    public double RowHeight => Pick(28, 32, 40);
    public double TextSize => Pick(12, 14, 16);
    /// A grid cell, square.
    public double Cell => Pick(40, 48, 60);
    /// The box an emoji picture fills: in a row, or in a grid cell.
    public double EmojiBox => Grid ? Pick(28, 34, 44) : Pick(22, 28, 34);
    public double Width => Grid ? Columns * (Cell + 4) + 8 : Pick(260, 300, 350);
    public int Limit => Grid ? 10 : 8;

    /// The colours on offer besides Windows' accent colour and a custom one, as on the Mac.
    public static readonly (string Name, Color Color)[] Colours =
    [
        ("blue", Color.FromArgb(255, 0x00, 0x78, 0xD4)),
        ("purple", Color.FromArgb(255, 0x88, 0x64, 0xB8)),
        ("pink", Color.FromArgb(255, 0xE3, 0x00, 0x8C)),
        ("orange", Color.FromArgb(255, 0xF7, 0x63, 0x0C)),
        ("green", Color.FromArgb(255, 0x10, 0x7C, 0x10)),
        ("graphite", Color.FromArgb(255, 0x69, 0x79, 0x7E)),
    ];

    /// Null for Windows' accent colour.
    public static Color? HighlightColor(string name, string custom)
    {
        if (name == "custom") return Hex(custom);
        foreach (var (n, c) in Colours)
        {
            if (n == name) return c;
        }
        return null;
    }

    /// From "#RRGGBB"; anything else gives teal, as on the Mac.
    public static Color Hex(string hex)
    {
        var v = hex.Length == 7 && hex[0] == '#' && uint.TryParse(hex[1..], System.Globalization.NumberStyles.HexNumber, null, out var n) ? n : 0x30B0C7;
        return Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
