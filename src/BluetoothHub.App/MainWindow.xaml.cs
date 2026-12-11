using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace BluetoothHub.App;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void Navigation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string view)
            return;

        PageTitle.Text = view switch
        {
            "Overview" => "Your devices",
            "All devices" => "All Bluetooth devices",
            "Nearby" => "Nearby discovery",
            "Battery" => "Battery monitor",
            _ => "Your devices"
        };

        ContentHeading.Text = view switch
        {
            "Overview" => "Bluetooth Hub is ready",
            "All devices" => "All Bluetooth devices",
            "Nearby" => "Nearby discovery",
            "Battery" => "Battery monitor",
            _ => "Bluetooth Hub"
        };

        ContentDescription.Text = view switch
        {
            "Overview" => "The main window layout is back. Device scanning and live data are being reconnected step by step.",
            "All devices" => "Paired devices and devices discovered nearby will appear here after scanning is restored.",
            "Nearby" => "Bluetooth Low Energy devices detected around this PC will appear here.",
            "Battery" => "Battery percentages will be shown only when compatible devices report them to Windows.",
            _ => string.Empty
        };

        foreach (var child in NavigationMenu.Children)
        {
            if (child is not Button navButton)
                continue;

            var selected = navButton == button;
            navButton.Background = new SolidColorBrush(
                selected
                    ? Windows.UI.Color.FromArgb(255, 23, 52, 71)
                    : Windows.UI.Color.FromArgb(0, 0, 0, 0));
            navButton.Foreground = new SolidColorBrush(
                selected
                    ? Windows.UI.Color.FromArgb(255, 101, 213, 250)
                    : Windows.UI.Color.FromArgb(255, 180, 195, 208));
        }
    }
}
