using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Colonel;

/// A switch with its On or Off on the left, as in Windows' Settings app.
public sealed partial class OnOff : StackPanel
{
    private readonly TextBlock label = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ToggleSwitch toggle = new() { OnContent = null, OffContent = null, MinWidth = 0, Margin = new Thickness(12, 0, -8, 0) };

    public OnOff()
    {
        Orientation = Orientation.Horizontal;
        Children.Add(label);
        Children.Add(toggle);
        Show();
        // The switch takes the name its card gives this, such as "Open at login".
        Loaded += (_, _) => Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(this));
        toggle.Toggled += (_, e) =>
        {
            Show();
            Toggled?.Invoke(this, e);
        };
    }

    public event RoutedEventHandler? Toggled;

    public bool IsOn
    {
        get => toggle.IsOn;
        set
        {
            toggle.IsOn = value;
            Show();
        }
    }

    private void Show() => label.Text = toggle.IsOn ? "On" : "Off";
}
