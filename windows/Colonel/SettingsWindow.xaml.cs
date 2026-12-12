using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Colonel;

/// Colonel's settings, as SettingsView and its tabs in Views.swift.
internal sealed partial class SettingsWindow : Window
{
    private static readonly string[] sizes = ["small", "medium", "large"];
    private static readonly string[] toneNames = ["Default", "Light", "Medium light", "Medium", "Medium dark", "Dark"];
    /// What the preview shows, as on the Mac.
    private static readonly Emoji[] samples =
        [new("star", "⭐"), new("star_struck", "🤩"), new("star2", "🌟"), new("stars", "🌠"), new("star_and_crescent", "☪️")];

    private readonly AppState state;
    private readonly List<ToggleButton> tones = [];
    private readonly List<(string Name, Ellipse Ring)> colours = [];
    private readonly UISettings uiSettings = new();
    private Ellipse? accentDot;
    /// Set while the controls are being filled in, so their change handlers don't save what they're shown.
    private bool loading;

    public SettingsWindow(AppState state)
    {
        this.state = state;
        InitializeComponent();
        WindowChrome.Prepare(this, "Colonel Settings", 980, 700, TitleBar);
        TitleIcon.Source = WindowChrome.AppIcon;
        Version.Picture = WindowChrome.AppIcon;
        Version.Description = $"Version {typeof(App).Assembly.GetName().Version?.ToString(3)}";
        RelatedCard.Description = ":wow finds 😮 and 🤩." + LanguageNote();
        BuildTones();
        BuildColours();
        Load(Prefs.Current);
        Prefs.Changed += OnPrefsChanged;
        uiSettings.ColorValuesChanged += OnAccentChanged;
        Closed += (_, _) =>
        {
            Prefs.Changed -= OnPrefsChanged;
            uiSettings.ColorValuesChanged -= OnAccentChanged;
            state.Recording = null;
        };
        Nav.SelectedItem = Nav.MenuItems[0];
        // Without a focus ring, which Windows otherwise draws on the first page's tab whenever the last thing
        // pressed was a key.
        Nav.Loaded += (_, _) => ((Control)Nav.MenuItems[0]).Focus(FocusState.Pointer);
    }

    public void Bring() => WindowChrome.Bring(this);

    private void OnPrefsChanged(Settings settings) => DispatcherQueue.TryEnqueue(() => Load(settings));

    private void OnAccentChanged(UISettings sender, object _) => DispatcherQueue.TryEnqueue(() =>
    {
        if (accentDot != null) accentDot.Fill = new SolidColorBrush(sender.GetColorValue(UIColorType.Accent));
        ShowSample(PopupLook.From(Prefs.Current));
    });

    private void OnPageChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = (args.SelectedItem as NavigationViewItem)?.Tag as string;
        foreach (var page in new FrameworkElement[] { General, Appearance, Shortcodes, Skipped, About })
            page.Visibility = page.Name == tag ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = (args.SelectedItem as NavigationViewItem)?.Content as string ?? "";
    }

    /// Shows the settings in the controls.
    private void Load(Settings s)
    {
        loading = true;
        MinLetters.SelectedIndex = Math.Clamp(s.MinLetters, 1, 4) - 1;
        for (var i = 0; i < tones.Count; i++) tones[i].IsChecked = i == s.SkinTone;
        Related.IsOn = s.Related;
        OpenAtLogin.IsOn = Startup.IsOn;
        ShowShortcut(s);
        var look = PopupLook.From(s);
        Style.SelectedIndex = look.Acrylic ? 0 : 1;
        Size.SelectedIndex = Array.IndexOf(sizes, look.Size);
        Layout.SelectedIndex = look.Grid ? 1 : 0;
        foreach (var (name, ring) in colours) ring.Opacity = name == s.Highlight ? 1 : 0;
        ShowShortcodes(s);
        ShowSkipped(s);
        ShowSample(look);
        loading = false;
    }

    // MARK: General

    /// Names the other languages searched, from Windows' language list, as on the Mac.
    private static string LanguageNote()
    {
        var names = AppState.Languages(System.IO.Path.Combine(AppContext.BaseDirectory, "data"))
            .Where(l => l.Code != "en")
            .Select(l => new CultureInfo(l.Code).DisplayName)
            .ToList();
        return names.Count switch
        {
            0 => "",
            1 => $" Also searches in {names[0]}.",
            _ => $" Also searches in {string.Join(", ", names[..^1])} and {names[^1]}.",
        };
    }

    private void BuildTones()
    {
        for (var tone = 0; tone < 6; tone++)
        {
            var index = tone;
            var button = new ToggleButton { Content = Emoji.Toned("👋", tone), MinWidth = 40, Padding = new Thickness(6, 4, 6, 4) };
            ToolTipService.SetToolTip(button, toneNames[tone]);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, toneNames[tone]);
            button.Click += (_, _) => Prefs.Update(s => s with { SkinTone = index });
            tones.Add(button);
            Tones.Children.Add(button);
        }
    }

    private void ShowShortcut(Settings s)
    {
        if (state.Recording != null) return; // still showing "Press a shortcut"
        RepeatShortcut.Content = s.RepeatKey == 0 ? "Off" : s.RepeatLabel;
        RepeatOff.Visibility = s.RepeatKey == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// Colonel's keyboard hook catches the next shortcut pressed, so the app in front never gets it.
    private void OnRecordShortcut(object sender, RoutedEventArgs e)
    {
        if (state.Recording != null)
        {
            state.Recording = null;
            ShowShortcut(Prefs.Current);
            return;
        }
        RepeatShortcut.Content = "Press a shortcut";
        RepeatOff.Visibility = Visibility.Collapsed;
        state.Recording = (vk, mods, label) => DispatcherQueue.TryEnqueue(() =>
        {
            if (vk != 0) Prefs.Update(s => s with { RepeatKey = vk, RepeatMods = mods, RepeatLabel = label });
            ShowShortcut(Prefs.Current);
        });
    }

    private void OnRepeatOff(object sender, RoutedEventArgs e) => Prefs.Update(s => s with { RepeatKey = 0 });

    private void OnMinLetters(object sender, SelectionChangedEventArgs e)
    {
        if (loading || MinLetters.SelectedIndex < 0) return;
        var letters = MinLetters.SelectedIndex + 1;
        Prefs.Update(s => s with { MinLetters = letters });
    }

    private void OnRelated(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        var on = Related.IsOn;
        Prefs.Update(s => s with { Related = on });
    }

    private void OnOpenAtLogin(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        try { Startup.Set(OpenAtLogin.IsOn); }
        catch (Exception x) when (x is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        loading = true;
        OpenAtLogin.IsOn = Startup.IsOn;
        loading = false;
    }

    // MARK: Appearance

    private void BuildColours()
    {
        var accent = new UISettings().GetColorValue(UIColorType.Accent);
        AddColour("accent", "Windows accent colour", new SolidColorBrush(accent), dot => accentDot = dot);
        foreach (var (name, colour) in PopupLook.Colours)
            AddColour(name, CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name), new SolidColorBrush(colour));
        var rainbow = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
        foreach (var (stop, colour) in new[] { (0.0, 0xFFE81123u), (0.25, 0xFFFFB900u), (0.5, 0xFF10893Eu), (0.75, 0xFF0078D4u), (1.0, 0xFF881798u) })
            rainbow.GradientStops.Add(new GradientStop { Offset = stop, Color = Color.FromArgb(0xFF, (byte)(colour >> 16), (byte)(colour >> 8), (byte)colour) });
        AddColour("custom", "Choose a colour", rainbow);
    }

    private void AddColour(string name, string label, Brush fill, Action<Ellipse>? keep = null)
    {
        var dot = new Ellipse { Width = 20, Height = 20, Fill = fill };
        keep?.Invoke(dot);
        var ring = new Ellipse { Width = 28, Height = 28, StrokeThickness = 2, Opacity = 0 };
        ring.Stroke = (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"];
        var button = new Button
        {
            Content = new Grid { Children = { ring, dot } },
            Padding = new Thickness(2),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        ToolTipService.SetToolTip(button, label);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        button.Click += (_, _) =>
        {
            Prefs.Update(s => s with { Highlight = name });
            if (name == "custom") PickColour(button);
        };
        colours.Add((name, ring));
        Colours.Children.Add(button);
    }

    private static void PickColour(FrameworkElement near)
    {
        var picker = new ColorPicker
        {
            Color = PopupLook.Hex(Prefs.Current.HighlightCustom),
            IsAlphaEnabled = false,
            IsMoreButtonVisible = false,
            IsColorChannelTextInputVisible = false,
        };
        picker.ColorChanged += (_, e) =>
        {
            var hex = PopupLook.Hex(e.NewColor);
            Prefs.Update(s => s with { Highlight = "custom", HighlightCustom = hex });
        };
        new Flyout { Content = picker }.ShowAt(near);
    }

    private void OnLook(object sender, SelectionChangedEventArgs e)
    {
        if (loading || Style.SelectedIndex < 0 || Size.SelectedIndex < 0 || Layout.SelectedIndex < 0) return;
        string style = Style.SelectedIndex == 1 ? "solid" : "acrylic", size = sizes[Size.SelectedIndex], layout = Layout.SelectedIndex == 1 ? "grid" : "list";
        Prefs.Update(s => s with { Style = style, Size = size, Layout = layout });
    }

    private void ShowSample(PopupLook look)
    {
        SampleSolid.Visibility = look.Acrylic ? Visibility.Collapsed : Visibility.Visible;
        SampleView.Width = look.Width;
        var shown = samples[..(look.Grid ? 5 : 3)];
        var content = new PopupContent("star", [.. shown.Select(e => e.Toned(Prefs.Current.SkinTone))], 0, false);
        SampleView.Render(content, look);
        // The pictures at this size may not be drawn yet.
        var scale = Content.XamlRoot?.RasterizationScale ?? 1;
        EmojiImages.SetSize(look.EmojiBox, scale);
        var missing = content.Matches.Select(m => m.Char).Where(c => !EmojiImages.IsDrawn(c)).ToList();
        if (missing.Count > 0)
            EmojiImages.Draw(missing, () => DispatcherQueue.TryEnqueue(() => SampleView.Render(content, PopupLook.From(Prefs.Current))));
    }

    // MARK: Shortcodes

    private void ShowShortcodes(Settings s)
    {
        ShortcodeList.Children.Clear();
        NoShortcodes.Visibility = s.Custom.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (name, text) in s.Custom.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            var key = name;
            var card = new Card { Header = $":{name}:", Description = text, Content = RemoveButton($"Remove :{name}:", () =>
                Prefs.Update(s => s with { Custom = s.Custom.Where(c => c.Key != key).ToDictionary() })) };
            ShortcodeList.Children.Add(card);
        }
    }

    private void OnNewChanged(object sender, TextChangedEventArgs e)
    {
        // Only what a shortcode can hold, as it's typed.
        var clean = string.Concat(StringElements(NewName.Text.ToLowerInvariant()).Where(ShortcodeTracker.IsQueryCharacter));
        if (clean != NewName.Text)
        {
            var caret = NewName.SelectionStart;
            NewName.Text = clean;
            NewName.SelectionStart = Math.Min(caret, clean.Length);
        }
        Add.IsEnabled = clean.Length > 0 && NewText.Text.Length > 0;
        var note = clean.Length == 0 ? null
            : Prefs.Current.Custom.ContainsKey(clean) ? $"Replaces your :{clean}:."
            : state.Owner(clean) is { } owner ? $":{clean}: is already {owner}. Yours will come first."
            : null;
        NameNote.Text = note ?? "";
        NameNote.Visibility = note == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        string name = NewName.Text, text = NewText.Text;
        if (name.Length == 0 || text.Length == 0) return;
        Prefs.Update(s => s with { Custom = new Dictionary<string, string>(s.Custom) { [name] = text } });
        NewName.Text = NewText.Text = "";
        NewName.Focus(FocusState.Programmatic);
    }

    private static IEnumerable<string> StringElements(string s)
    {
        var e = StringInfo.GetTextElementEnumerator(s);
        while (e.MoveNext()) yield return e.GetTextElement();
    }

    // MARK: Skipped apps

    private void ShowSkipped(Settings s)
    {
        SkippedList.Children.Clear();
        foreach (var exe in s.Skipped)
        {
            var app = Apps.FromExe(exe);
            var card = new Card { Header = app.Name, Description = exe, Glyph = "", Content = RemoveButton($"Remove {app.Name}", () => state.SetSkipped(exe, false)) };
            if (app.Path != null) _ = ShowIcon(card, app.Path);
            SkippedList.Children.Add(card);
        }
    }

    private static async Task ShowIcon(Card card, string path)
    {
        try
        {
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
            using var thumbnail = await file.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem, 32);
            var picture = new BitmapImage();
            await picture.SetSourceAsync(thumbnail);
            card.Picture = picture;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or ArgumentException)
        {
            // keeps the plain glyph
        }
    }

    private async void OnAddApp(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker { SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.ComputerFolder };
        picker.FileTypeFilter.Add(".exe");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file == null) return;
        state.SetSkipped(Apps.FromPath(file.Path).Exe, true);
    }

    private static Button RemoveButton(string label, Action remove)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 16 },
            Padding = new Thickness(8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        ToolTipService.SetToolTip(button, label);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        button.Click += (_, _) => remove();
        return button;
    }
}
