using System.Collections.ObjectModel;
using System.Diagnostics;
using BluetoothHub.App.Services;
using BluetoothHub.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BluetoothHub.App;

public sealed partial class MainWindow : Window
{
    private readonly WindowsBluetoothDiscoveryService _discovery = new();
    private readonly ObservableCollection<string> _visibleRows = [];
    private readonly List<DeviceSummary> _allDevices = [];
    private CancellationTokenSource? _scanCancellation;
    private string _currentView = "Overview";
    private bool _isScanning;

    public MainWindow()
    {
        InitializeComponent();
        DevicesList.ItemsSource = _visibleRows;
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isScanning)
        {
            _scanCancellation?.Cancel();
            ScanStatusText.Text = "Cancelling scan…";
            return;
        }

        _isScanning = true;
        _scanCancellation = new CancellationTokenSource();
        ScanButton.Content = "Cancel scan";
        ScanProgress.IsActive = true;
        SidebarStatusText.Text = "Scanning…";
        ScanStatusText.Text = "Reading paired devices and listening for nearby Bluetooth LE advertisements. This may take about 10 seconds.";

        try
        {
            var found = await _discovery.DiscoverAsync(TimeSpan.FromSeconds(10), _scanCancellation.Token);
            _allDevices.Clear();
            _allDevices.AddRange(found);

            DeviceCountText.Text = found.Count.ToString();
            PairedCountText.Text = found.Count(d => d.ConnectionState is DeviceConnectionState.Connected or DeviceConnectionState.Paired).ToString();
            BatteryCountText.Text = found.Count(d => d.Battery.Percentage.HasValue).ToString();

            SidebarStatusText.Text = _discovery.LastScanWarning is null ? "Scan complete" : "Partial results";
            ScanStatusText.Text = _discovery.LastScanWarning is null
                ? $"Scan complete. Found {found.Count} device(s)."
                : $"Scan completed with limitations. {_discovery.LastScanWarning}";
            ApplyFilters();
        }
        catch (OperationCanceledException)
        {
            SidebarStatusText.Text = "Scan cancelled";
            ScanStatusText.Text = "Scan cancelled. Results from the previous completed scan are retained.";
        }
        catch (Exception ex)
        {
            SidebarStatusText.Text = "Scan error";
            ScanStatusText.Text = $"Could not scan Bluetooth devices: {ex.Message}";
        }
        finally
        {
            _scanCancellation?.Dispose();
            _scanCancellation = null;
            _isScanning = false;
            ScanProgress.IsActive = false;
            ScanButton.Content = "Scan nearby";
        }
    }

    private void Navigation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string view)
            return;

        _currentView = view;
        PageTitle.Text = view switch
        {
            "Overview" => "Your devices",
            "All devices" => "All Bluetooth devices",
            "Nearby" => "Nearby discovery",
            "Battery" => "Battery monitor",
            _ => "Your devices"
        };
        PageSubtitle.Text = view switch
        {
            "Overview" => "Discover and review Bluetooth devices around you.",
            "All devices" => "Paired devices and nearby devices reported by Windows.",
            "Nearby" => "Unpaired devices heard through Bluetooth Low Energy advertisements.",
            "Battery" => "Only real battery readings supplied by compatible devices are shown.",
            _ => string.Empty
        };
        ListHeading.Text = view switch
        {
            "Nearby" => "Nearby Bluetooth LE devices",
            "Battery" => "Devices with battery information",
            "All devices" => "All discovered devices",
            _ => "Bluetooth devices"
        };

        foreach (var child in NavigationMenu.Children)
        {
            if (child is not Button navButton) continue;
            var selected = navButton == button;
            navButton.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                selected ? Windows.UI.Color.FromArgb(255, 23, 52, 71) : Windows.UI.Color.FromArgb(0, 0, 0, 0));
            navButton.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                selected ? Windows.UI.Color.FromArgb(255, 101, 213, 250) : Windows.UI.Color.FromArgb(255, 180, 195, 208));
        }

        ApplyFilters();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilters();

    private void ApplyFilters()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var filtered = _allDevices.Where(device =>
        {
            var nearby = device.Transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true;
            return (string.IsNullOrWhiteSpace(query) ||
                    device.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    device.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    device.Category.ToString().Contains(query, StringComparison.OrdinalIgnoreCase)) &&
                   (_currentView switch
                   {
                       "Nearby" => nearby,
                       "Battery" => device.Battery.Percentage.HasValue,
                       _ => true
                   });
        }).ToList();

        _visibleRows.Clear();
        foreach (var device in filtered)
        {
            var state = device.ConnectionState switch
            {
                DeviceConnectionState.Connected => "Connected",
                DeviceConnectionState.Paired => "Paired",
                DeviceConnectionState.Disconnected => "Disconnected",
                DeviceConnectionState.Connecting => "Connecting",
                _ => "Nearby / detected"
            };
            var battery = device.Battery.Percentage is byte percent ? $"{percent}% battery" : "Battery not reported";
            var lastSeen = device.LastSeen is DateTimeOffset seen ? $" · Seen {seen.LocalDateTime:HH:mm:ss}" : string.Empty;
            _visibleRows.Add($"{device.Name}\n{device.Category}  ·  {device.Transport ?? "Bluetooth"}\n{state}  ·  {battery}{lastSeen}\nAddress / ID: {ShortId(device.Id)}");
        }

        var hasRows = _visibleRows.Count > 0;
        DevicesList.Visibility = hasRows ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = hasRows ? Visibility.Collapsed : Visibility.Visible;
        if (!hasRows)
        {
            EmptyTitle.Text = _allDevices.Count == 0 ? "No devices yet" : "No matching devices";
            EmptyDescription.Text = _allDevices.Count == 0
                ? _currentView == "Battery"
                    ? "No device has reported a battery percentage yet. Run a scan or check a compatible device."
                    : "Start a scan. Paired devices and nearby Bluetooth LE devices will appear here."
                : "Try another search or switch to a different section.";
        }
    }

    private static string ShortId(string id) => id.Length <= 18 ? id : id[^18..];

    private void OpenBluetoothSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = $"Could not open Windows Bluetooth settings: {ex.Message}";
        }
    }

    protected override void OnClosed(WindowEventArgs args)
    {
        _scanCancellation?.Cancel();
        base.OnClosed(args);
    }
}