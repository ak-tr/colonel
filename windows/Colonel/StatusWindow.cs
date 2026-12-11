using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace Colonel;

/// The prototype's only window, until there's a tray icon. Closing it quits Colonel.
internal sealed class StatusWindow : Window
{
    private readonly TextBlock app = new() { TextWrapping = TextWrapping.Wrap };

    public StatusWindow(AppState state)
    {
        Title = "Colonel prototype";
        SystemBackdrop = new MicaBackdrop(); // Windows 11; Windows 10 shows a plain background
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(28) };
        panel.Children.Add(new TextBlock { Text = "Colonel is running", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        panel.Children.Add(new TextBlock
        {
            Text = "Type a colon and a few letters in any app, like :joy. Pick with ↑ and ↓, then press Enter or Tab. Esc closes the popup.",
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(app);
        panel.Children.Add(new TextBlock
        {
            Text = "Close this window to quit Colonel.",
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        });
        Content = panel;
        ShowApp(state.FrontApp, state.ActiveInFrontApp);
        state.FrontAppChanged += ShowApp;
        AppWindow.Resize(new SizeInt32(560, 300));
        Closed += (_, _) => Application.Current.Exit();
    }

    private void ShowApp(string name, bool active) =>
        app.Text = name.Length == 0 ? "" : active ? $"On in {name}." : $"Off in {name}, which has its own shortcodes.";
}
