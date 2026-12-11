using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Colonel;

public partial class App : Application
{
    private StatusWindow? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Colonel's windows are never in front, so Windows 11 counts it as a background app and runs it slowly
        // to save power ("efficiency mode"). Then every key it typed took a few milliseconds to arrive, and an
        // emoji's swap for the shortcode could be seen happening letter by letter.
        var fullSpeed = new Native.PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = Native.PROCESS_POWER_THROTTLING_EXECUTION_SPEED };
        Native.SetProcessInformation(Native.GetCurrentProcess(), Native.ProcessPowerThrottling, ref fullSpeed,
            System.Runtime.InteropServices.Marshal.SizeOf<Native.PROCESS_POWER_THROTTLING_STATE>());
        var state = new AppState(DispatcherQueue.GetForCurrentThread());
        window = new StatusWindow(state);
        window.Activate();
    }
}
