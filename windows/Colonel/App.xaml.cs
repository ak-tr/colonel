using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Colonel;

public partial class App : Application
{
    /// Held while Colonel runs, so a second copy knows to hand over instead.
    private static Mutex? running;
    private AppState? state;
    private Tray? tray;
    private SettingsWindow? settings;
    private WelcomeWindow? welcome;

    public App()
    {
        InitializeComponent();
        // Colonel runs with no window open, until Quit.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Opening Colonel again, from the Start menu say, opens Settings in the copy that's running.
        var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Colonel.Open", out _);
        running = new Mutex(true, @"Local\Colonel", out var first);
        if (!first)
        {
            AllowSetForegroundWindow(-1); // so the copy that's running can bring Settings to the front
            wake.Set();
            Exit();
            return;
        }

        // Colonel's windows are never in front, so Windows 11 counts it as a background app and runs it slowly
        // to save power ("efficiency mode"). Then every key it typed took a few milliseconds to arrive, and an
        // emoji's swap for the shortcode could be seen happening letter by letter.
        var fullSpeed = new Native.PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = Native.PROCESS_POWER_THROTTLING_EXECUTION_SPEED };
        Native.SetProcessInformation(Native.GetCurrentProcess(), Native.ProcessPowerThrottling, ref fullSpeed,
            System.Runtime.InteropServices.Marshal.SizeOf<Native.PROCESS_POWER_THROTTLING_STATE>());

        var ui = DispatcherQueue.GetForCurrentThread();
        state = new AppState(ui);
        tray = new Tray(state, OpenSettings);
        new Thread(() =>
        {
            while (wake.WaitOne()) ui.TryEnqueue(OpenSettings);
        }) { IsBackground = true, Name = "Colonel reopened" }.Start();

        if (!Prefs.Current.Welcomed) OpenWelcome();
        else if (!Environment.GetCommandLineArgs().Contains(Startup.BackgroundArgument)) OpenSettings();
    }

    private void OpenSettings()
    {
        if (settings == null)
        {
            settings = new SettingsWindow(state!);
            settings.Closed += (_, _) => settings = null;
        }
        settings.Bring();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int pid);

    private void OpenWelcome()
    {
        if (welcome == null)
        {
            welcome = new WelcomeWindow();
            welcome.Closed += (_, _) =>
            {
                welcome = null;
                Prefs.Update(s => s with { Welcomed = true });
            };
        }
        welcome.Bring();
    }
}
