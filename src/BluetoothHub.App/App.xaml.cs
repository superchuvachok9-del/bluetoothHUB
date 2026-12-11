using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BluetoothHub.App;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Temporary isolation test: bypass MainWindow and all Bluetooth services.
        // If this window opens, the crash is inside MainWindow/XAML initialization.
        _window = new Window
        {
            Title = "Bluetooth Hub — startup diagnostic",
            Content = new TextBlock
            {
                Text = "WinUI startup works. MainWindow is temporarily bypassed for diagnosis.",
                FontSize = 20,
                Margin = new Thickness(32),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };

        _window.Activate();
    }
}
