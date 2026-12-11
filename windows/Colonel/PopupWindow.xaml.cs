using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;
using static Colonel.Native;

namespace Colonel;

/// A floating window at the caret that never takes focus from the app being typed in,
/// as PopupPanel and PopupView in Views.swift.
internal sealed partial class PopupWindow : Window
{
    private readonly AppState state;
    private readonly nint hwnd;
    /// The popup being shown, or 0 when hidden.
    private int active;
    private (POINT Point, int LineHeight)? anchor;
    /// Where the window is, in screen pixels, while it's showing.
    private Windows.Graphics.RectInt32? placed;
    /// What to show once the caret is found.
    private PopupContent? latest;
    private PopupLook look = PopupLook.From(Prefs.Current);
    /// The scale of the monitor the popup is on.
    private double scale = 1;

    public PopupWindow(AppState state)
    {
        this.state = state;
        InitializeComponent();
        View.Picked += state.Pick;
        SetLook(look);
        hwnd = WindowNative.GetWindowHandle(this);

        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        var style = GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
        SetWindowLongPtrW(hwnd, GWL_EXSTYLE, (style | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST) & ~WS_EX_APPWINDOW);
        var corners = DWMWCP_ROUND; // Windows 11; Windows 10 keeps square corners, like its menus
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corners, sizeof(int));
        SetWindowPos(hwnd, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);

        // The window is shown once, now, and cloaked (invisible) when not in use, so the first popup
        // doesn't wait for a window to be set up. Rows drawn here get the layout code going too.
        var primary = MonitorFromPoint(default, MONITOR_DEFAULTTOPRIMARY);
        GetDpiForMonitor(primary, 0, out var dpi, out _);
        scale = dpi / 96.0;
        EmojiImages.SetSize(look.EmojiBox, scale);
        View.Render(new PopupContent("joy", [.. Enumerable.Repeat(new Emoji("joy", "😂"), look.Limit)], 0, false), look);
        Cloak(true);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(0, 0, 400, 400));
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    /// Hides or shows the window without unmapping it.
    private void Cloak(bool on)
    {
        var value = on ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref value, sizeof(int));
    }

    /// Changes the style at once; sizes apply from the next update.
    public void SetLook(PopupLook next)
    {
        if (SystemBackdrop == null || next.Acrylic != look.Acrylic)
        {
            SystemBackdrop = next.Acrylic ? new ActiveAcrylicBackdrop() : null;
            Solid.Visibility = next.Acrylic ? Visibility.Collapsed : Visibility.Visible;
        }
        look = next;
        EmojiImages.SetSize(look.EmojiBox, scale);
    }

    public void Show(PopupContent content, int id, bool fresh)
    {
        latest = content;
        if (fresh)
        {
            active = id;
            anchor = null;
            Task.Run(() =>
            {
                var found = TextAccess.CaretAnchor() ?? MouseAnchor();
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (active != id) return;
                    anchor = found;
                    var monitor = MonitorFromPoint(found.Item1, MONITOR_DEFAULTTONEAREST);
                    GetDpiForMonitor(monitor, 0, out var dpi, out _);
                    scale = dpi / 96.0;
                    EmojiImages.SetSize(look.EmojiBox, scale);
                    UpdateWhenDrawn();
                });
            });
        }
        else if (anchor != null)
        {
            UpdateWhenDrawn();
        }
    }

    /// Shows the latest matches once their emoji are drawn. Until then the last ones stay up.
    private void UpdateWhenDrawn()
    {
        var content = latest!;
        var missing = content.Matches.Select(m => m.Char).Where(c => !EmojiImages.IsDrawn(c)).ToList();
        if (missing.Count == 0)
        {
            Update();
            return;
        }
        EmojiImages.Draw(missing, () => DispatcherQueue.TryEnqueue(() =>
        {
            if (latest == content && anchor != null) Update();
        }));
    }

    private void Update()
    {
        View.Render(latest!, look);
        Place();
    }

    public void Hide()
    {
        active = 0;
        anchor = null;
        placed = null;
        Cloak(true);
    }

    /// Many apps don't say where the caret is; then the mouse pointer stands in.
    private static (POINT, int) MouseAnchor()
    {
        GetCursorPos(out var mouse);
        return (new POINT { X = mouse.X, Y = mouse.Y + 8 }, 16);
    }

    /// Below the caret's line, or above it when there's no room below.
    private void Place()
    {
        var (point, line) = anchor!.Value;
        var monitor = MonitorFromPoint(point, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfoW(monitor, ref info);
        GetDpiForMonitor(monitor, 0, out var dpi, out _);
        var scale = dpi / 96.0;
        var work = info.rcWork;
        // The new rows' height, not the last key press's.
        View.Measure(new Windows.Foundation.Size(look.Width, double.PositiveInfinity));
        int w = (int)Math.Ceiling(look.Width * scale), h = (int)Math.Ceiling(View.DesiredSize.Height * scale), gap = (int)(6 * scale);
        var x = Math.Max(Math.Min(point.X - (int)(30 * scale), work.Right - w - 4), work.Left + 4);
        var y = point.Y + gap;
        if (y + h > work.Bottom) y = point.Y - line - gap - h;
        var rect = new Windows.Graphics.RectInt32(x, y, w, h);
        // Something occasionally takes the popup out of the topmost band, and it then opens behind the window
        // being typed in. Seen twice in a row right after Colonel started, never since; the log says if it's back.
        var onTop = (GetWindowLongPtrW(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
        if (!onTop) Log.Write("popup had lost always-on-top");
        if (placed == rect && onTop) return; // resizing the window costs a frame, so only when it changes
        // Through AppWindow, so XAML hears about the new size.
        AppWindow.MoveAndResize(rect);
        // Back above any window that went topmost since.
        if (placed == null || !onTop) SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        if (placed == null) Cloak(false);
        placed = rect;
        state.SetPopupBounds(new RECT { Left = x, Top = y, Right = x + w, Bottom = y + h });
        Log.Write($"popup at {x},{y} {w}x{h}, caret {point.X},{point.Y}");
    }

}

/// Acrylic that always looks active, in the current light or dark theme. The popup never takes focus,
/// and Windows would otherwise draw an inactive window's plain fallback colour.
internal sealed class ActiveAcrylicBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? controller;
    private SystemBackdropConfiguration? configuration;

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnTargetConnected(target, root);
        if (!DesktopAcrylicController.IsSupported()) return;
        configuration = new SystemBackdropConfiguration { IsInputActive = true };
        controller = new DesktopAcrylicController();
        controller.AddSystemBackdropTarget(target);
        controller.SetSystemBackdropConfiguration(configuration);
        if (root.Content is FrameworkElement content)
        {
            FollowTheme(content);
            content.ActualThemeChanged += (sender, _) => FollowTheme(sender);
        }
    }

    private void FollowTheme(FrameworkElement content)
    {
        if (configuration == null) return;
        configuration.Theme = content.ActualTheme == ElementTheme.Dark ? SystemBackdropTheme.Dark : SystemBackdropTheme.Light;
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        base.OnTargetDisconnected(target);
        controller?.RemoveSystemBackdropTarget(target);
        controller?.Dispose();
        controller = null;
    }
}
