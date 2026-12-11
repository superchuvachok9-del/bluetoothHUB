using System.Collections.ObjectModel;
using System.Diagnostics;
using BluetoothHub.App.Services;
using BluetoothHub.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BluetoothHub.App;

public sealed partial class MainWindow : Window
{
    private readonly WindowsBluetoothDiscoveryService _discoveryService = new();
    private readonly ObservableCollection<DeviceRow> _visibleDevices = [];
    private readonly List<DeviceRow> _allDevices = [];
    private CancellationTokenSource? _scanCancellation;
    private string _currentView = "Overview";
    private bool _isScanning;

    public MainWindow()
    {
        InitializeComponent();
        DevicesList.ItemsSource = _visibleDevices;
        SetEmptyState(true, "Nothing here yet",
            "Start a scan. Paired devices and nearby Bluetooth LE advertisers will appear here.");
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isScanning)
        {
            _scanCancellation?.Cancel();
            return;
        }

        _isScanning = true;
        _scanCancellation = new CancellationTokenSource();
        ScanButton.Content = "Cancel scan";
        ScanButton.IsEnabled = true;
        ScanProgress.IsActive = true;
        SidebarStatusText.Text = "Scanning…";
        StatusDot.Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.DeepSkyBlue);
        ScanStatusText.Text = "Reading paired devices and listening for nearby Bluetooth LE advertisements…";

        try
        {
            var found = await _discoveryService.DiscoverAsync(
                TimeSpan.FromSeconds(10), _scanCancellation.Token);

            _allDevices.Clear();
            foreach (var device in found)
                _allDevices.Add(ToRow(device));

            DeviceCountText.Text = found.Count.ToString();
            PairedCountText.Text = found.Count(d =>
                d.ConnectionState is DeviceConnectionState.Connected or DeviceConnectionState.Paired).ToString();
            BatteryCountText.Text = found.Count(d => d.Battery.Percentage.HasValue).ToString();

            if (_discoveryService.LastScanWarning is { Length: > 0 } warning)
            {
                ScanStatusText.Text = $"Scan completed with limitations. {warning}";
                SidebarStatusText.Text = "Partial results";
                StatusDot.Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Orange);
            }
            else
            {
                ScanStatusText.Text = found.Count == 0
                    ? "Scan finished. Windows did not report any devices. Check that Bluetooth is enabled and nearby devices are discoverable."
                    : $"Scan finished · {found.Count} device(s) found.";
                SidebarStatusText.Text = "Scan complete";
                StatusDot.Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.LightGreen);
            }

            ApplyFilters();
        }
        catch (OperationCanceledException)
        {
            ScanStatusText.Text = "Scan cancelled. Previously displayed results have been kept.";
            SidebarStatusText.Text = "Scan cancelled";
            ApplyFilters();
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = $"Could not complete the scan: {ex.Message}";
            SidebarStatusText.Text = "Scan error";
            StatusDot.Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.OrangeRed);
            ApplyFilters();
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
            "Overview" => "One clear place for your Bluetooth connections.",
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
            _ => "Your Bluetooth devices"
        };

        foreach (var child in ((Grid)button.Parent).Children)
        {
            if (child is Button navButton)
            {
                var selected = navButton == button;
                navButton.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    selected ? Microsoft.UI.ColorHelper.FromArgb(255, 23, 52, 71) : Microsoft.UI.Colors.Transparent);
                navButton.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    selected ? Microsoft.UI.ColorHelper.FromArgb(255, 101, 213, 250) : Microsoft.UI.ColorHelper.FromArgb(255, 180, 195, 208));
            }
        }

        ApplyFilters();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilters();
    private void CategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilters();

    private void ApplyFilters()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var category = (CategoryFilter.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";

        var filtered = _allDevices.Where(device =>
            (string.IsNullOrWhiteSpace(query) ||
             device.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             device.Detail.Contains(query, StringComparison.OrdinalIgnoreCase)) &&
            (category == "All" || device.Category == category) &&
            (_currentView switch
            {
                "Nearby" => device.IsNearby,
                "Battery" => device.HasBattery,
                _ => true
            })).ToList();

        _visibleDevices.Clear();
        foreach (var device in filtered)
            _visibleDevices.Add(device);

        var showEmpty = filtered.Count == 0;
        EmptyState.Visibility = showEmpty ? Visibility.Visible : Visibility.Collapsed;
        DevicesList.Visibility = showEmpty ? Visibility.Collapsed : Visibility.Visible;

        if (showEmpty)
        {
            var hasResults = _allDevices.Count > 0;
            EmptyTitle.Text = hasResults ? "No matching devices" : "Nothing here yet";
            EmptyDescription.Text = hasResults
                ? "Try another search or category filter."
                : _currentView == "Battery"
                    ? "No compatible device has reported a battery percentage yet."
                    : _currentView == "Nearby"
                        ? "No nearby Bluetooth LE advertisements were received. Make sure the device is discoverable."
                        : "Start a scan. Paired devices and nearby Bluetooth LE advertisers will appear here.";
        }
    }

    private void SetEmptyState(bool visible, string title, string description)
    {
        EmptyState.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = title;
        EmptyDescription.Text = description;
    }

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

    private static DeviceRow ToRow(DeviceSummary device)
    {
        var isNearby = device.Transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true;
        var state = device.ConnectionState switch
        {
            DeviceConnectionState.Connected => "Connected",
            DeviceConnectionState.Paired => "Paired",
            DeviceConnectionState.Connecting => "Connecting",
            DeviceConnectionState.Disconnected => "Disconnected",
            _ => "Nearby"
        };

        var category = device.Category.ToString();
        var battery = device.Battery.Percentage is byte level ? $"{level}% battery" : "Not reported";
        var seen = device.LastSeen is DateTimeOffset lastSeen
            ? (isNearby ? $"Seen {lastSeen.LocalDateTime:HH:mm:ss}" : "Windows device")
            : "—";

        var icon = device.Category switch
        {
            DeviceCategory.Audio => "\uE7F5",
            DeviceCategory.Phone => "\uE8EA",
            DeviceCategory.Keyboard => "\uE765",
            DeviceCategory.Mouse => "\uE962",
            DeviceCategory.GameController => "\uE7FC",
            _ => "\uE702"
        };

        return new DeviceRow(
            device.Name,
            $"{category}  ·  {ShortId(device.Id)}",
            state,
            device.Transport ?? "Bluetooth",
            battery,
            seen,
            category,
            isNearby,
            device.Battery.Percentage.HasValue,
            icon);
    }

    private static string ShortId(string id) => id.Length <= 12 ? id : id[^12..];

    private sealed record DeviceRow(
        string Name, string Detail, string State, string Transport, string Battery,
        string Seen, string Category, bool IsNearby, bool HasBattery, string Icon);
}
