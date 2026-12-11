using System.Collections.ObjectModel;
using BluetoothHub.App.Services;
using BluetoothHub.Core.Models;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BluetoothHub.App;

public sealed partial class MainWindow : Window
{
    private readonly WindowsBluetoothDiscoveryService _discoveryService = new();
    private readonly ObservableCollection<DeviceRow> _devices = [];
    private bool _isScanning;

    public MainWindow()
    {
        InitializeComponent();
        DevicesList.ItemsSource = _devices;
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isScanning)
            return;

        _isScanning = true;
        ScanButton.IsEnabled = false;
        ScanButton.Content = "Scanning…";
        ScanProgress.Visibility = Visibility.Visible;
        EmptyState.Visibility = Visibility.Collapsed;
        ScanStatusText.Text = "Checking paired devices and listening for nearby Bluetooth LE advertisements…";

        try
        {
            var found = await _discoveryService.DiscoverAsync(TimeSpan.FromSeconds(8));
            _devices.Clear();

            foreach (var device in found)
            {
                _devices.Add(new DeviceRow(
                    device.Name,
                    $"{device.Category}  ·  {device.Transport}  ·  {ShortId(device.Id)}",
                    device.ConnectionState switch
                    {
                        DeviceConnectionState.Connected => "Connected",
                        DeviceConnectionState.Paired => "Paired",
                        _ => "Nearby"
                    },
                    device.Battery.Percentage is byte level ? $"Battery {level}%" : "Battery unavailable"));
            }

            DeviceCountText.Text = _devices.Count.ToString();
            PairedCountText.Text = found.Count(device =>
                device.ConnectionState is DeviceConnectionState.Connected or DeviceConnectionState.Paired).ToString();
            BatteryCountText.Text = found.Count(device => device.Battery.Percentage.HasValue).ToString();
            EmptyState.Visibility = _devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ScanStatusText.Text = _devices.Count == 0
                ? "Scan complete. No devices were reported by Windows. Make sure Bluetooth is enabled and nearby devices are discoverable."
                : $"Scan complete. Found {_devices.Count} device(s).";
        }
        catch (OperationCanceledException)
        {
            ScanStatusText.Text = "Scan cancelled.";
            EmptyState.Visibility = _devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = $"Bluetooth scan failed: {ex.Message}";
            EmptyState.Visibility = _devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            ScanProgress.Visibility = Visibility.Collapsed;
            ScanButton.IsEnabled = true;
            ScanButton.Content = "Scan for devices";
            _isScanning = false;
        }
    }

    private void AppNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is not string section)
            return;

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

        PageSubtitle.Text = section switch
        {
            "Overview" => "Discover nearby devices and inspect your Bluetooth connections.",
            "All devices" => "Paired devices and nearby Bluetooth LE devices found by Windows.",
            "Battery monitor" => "Battery readings are shown only when supported by the device.",
            "Connection monitor" => "Current connection and pairing states reported by Windows.",
            "Device discovery" => "Scan for paired devices and nearby Bluetooth LE advertisers.",
            _ => "Bluetooth Hub application settings."
        };
    }

    private static string ShortId(string id) =>
        id.Length <= 12 ? id : id[^12..];

    private sealed record DeviceRow(string Name, string Detail, string State, string Battery);
}
