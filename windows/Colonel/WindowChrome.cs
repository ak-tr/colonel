using System.Runtime.InteropServices;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WinRT.Interop;

namespace Colonel;

/// What Colonel's ordinary windows (Settings and Welcome) share: Mica, a title bar drawn by the window,
/// the app's icon, and a size and place on screen.
internal static class WindowChrome
{
    public static string IconPath(string file) => Path.Combine(AppContext.BaseDirectory, "Assets", file);

    public static ImageSource AppIcon => new BitmapImage(new Uri(IconPath("Colonel.png")));

    /// Sizes are in 1/96 inch, centred on the screen with the mouse pointer.
    public static void Prepare(Window window, string title, double width, double height, UIElement? titleBar, bool resizable = true)
    {
        window.Title = title;
        if (MicaController.IsSupported()) window.SystemBackdrop = new MicaBackdrop();
        else if (window.Content is Panel root) root.Background = (Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"]; // Windows 10
        window.ExtendsContentIntoTitleBar = true;
        if (titleBar != null) window.SetTitleBar(titleBar);
        window.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        if (window.Content is FrameworkElement content)
        {
            PaintCaptionButtons(window.AppWindow.TitleBar, content.ActualTheme);
            content.ActualThemeChanged += (_, _) => PaintCaptionButtons(window.AppWindow.TitleBar, content.ActualTheme);
        }
        window.AppWindow.SetIcon(IconPath("Colonel.ico"));
        if (window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsMaximizable = resizable;
            presenter.IsResizable = resizable;
            presenter.IsMinimizable = resizable; // a fixed-size window gets only a close button
        }

        GetCursorPos(out var mouse);
        var area = DisplayArea.GetFromPoint(new Windows.Graphics.PointInt32(mouse.X, mouse.Y), DisplayAreaFallback.Primary).WorkArea;
        var scale = GetDpiForWindow(WindowNative.GetWindowHandle(window)) / 96.0;
        int w = Math.Min((int)(width * scale), area.Width), h = Math.Min((int)(height * scale), area.Height);
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
    }

    /// Left alone, the minimise, maximise and close buttons follow the system's theme rather than the app's, so with
    /// a dark taskbar and light apps they'd be white on a light window. Colours from Windows' own caption buttons.
    private static void PaintCaptionButtons(AppWindowTitleBar bar, ElementTheme theme)
    {
        byte ink = theme == ElementTheme.Dark ? (byte)255 : (byte)0;
        Windows.UI.Color Ink(byte alpha) => Microsoft.UI.ColorHelper.FromArgb(alpha, ink, ink, ink);
        bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
        bar.ButtonForegroundColor = bar.ButtonHoverForegroundColor = Ink(0xE4);
        bar.ButtonPressedForegroundColor = Ink(0x9E);
        bar.ButtonInactiveForegroundColor = Ink(0x5C);
        bar.ButtonHoverBackgroundColor = Ink(theme == ElementTheme.Dark ? (byte)0x0F : (byte)0x09);
        bar.ButtonPressedBackgroundColor = Ink(theme == ElementTheme.Dark ? (byte)0x0A : (byte)0x06);
    }

    /// Shows the window in front, even when Colonel isn't the app in front.
    public static void Bring(Window window)
    {
        window.Activate();
        var hwnd = WindowNative.GetWindowHandle(window);
        if (window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter) presenter.Restore();
        SetForegroundWindow(hwnd);
    }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Native.POINT point);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
}
