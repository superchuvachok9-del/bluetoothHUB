using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BluetoothHub.App;

public sealed partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void AppNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is not string section) return;
        PageTitle.Text = section switch
        {
            "Overview" => "Your wireless space.",
            "All devices" => "All devices.",
            "Battery monitor" => "Battery intelligence.",
            "Connection monitor" => "Connection activity.",
            "Device discovery" => "Discover devices.",
            "Settings" => "Application settings.",
            _ => "Bluetooth Hub."
        };
        PageSubtitle.Text = section == "Overview"
            ? "A clear view of your connected devices and their status."
            : $"{section} module — foundation build. Hardware integration is coming in the next phase.";
    }
}
