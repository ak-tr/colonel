using Microsoft.UI.Xaml;

namespace Colonel;

/// Shown the first time Colonel opens.
internal sealed partial class WelcomeWindow : Window
{
    public WelcomeWindow()
    {
        InitializeComponent();
        WindowChrome.Prepare(this, "Welcome to Colonel", 560, 600, TitleBar, resizable: false);
        Icon.Source = WindowChrome.AppIcon;
        OpenAtLogin.IsOn = Startup.IsOn;
        // Return closes the window. Focus set this way draws no focus ring, which Windows otherwise puts on the
        // first control whenever the last thing pressed was a key.
        Done.Loaded += (_, _) => Done.Focus(FocusState.Pointer);
    }

    public void Bring() => WindowChrome.Bring(this);

    private void OnOpenAtLogin(object sender, RoutedEventArgs e)
    {
        try { Startup.Set(OpenAtLogin.IsOn); }
        catch (Exception x) when (x is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    private void OnDone(object sender, RoutedEventArgs e) => Close();
}
