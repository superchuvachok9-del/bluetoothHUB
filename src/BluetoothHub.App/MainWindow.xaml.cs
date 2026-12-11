using System.Collections.ObjectModel;
using System.Diagnostics;
using BluetoothHub.App.Services;
using BluetoothHub.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace BluetoothHub.App;

public sealed partial class MainWindow : Window
{
    private readonly WindowsBluetoothDiscoveryService _discovery = new();
    private readonly ObservableCollection<DeviceRow> _visibleRows = [];
    private readonly List<DeviceSummary> _allDevices = [];
    private CancellationTokenSource? _scanCancellation;
    private string _currentView = "Overview";
    private DeviceSummary? _selectedDevice;
    private bool _isScanning;
    private bool _uiReady;

    public MainWindow()
    {
        InitializeComponent();
        DevicesList.ItemsSource = _visibleRows;
        _uiReady = true;
        Closed += (_, _) => _scanCancellation?.Cancel();
        ShowDeviceDetails(null);
        UpdateCounts();
        ApplyFilters();
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isScanning)
        {
            _scanCancellation?.Cancel();
            ScanStatusText.Text = "Stopping discovery…";
            return;
        }

        _isScanning = true;
        _scanCancellation = new CancellationTokenSource();
        ScanButton.Content = "Stop scan";
        ScanProgress.IsActive = true;
        SidebarStatusText.Text = "Discovering devices";
        ScanStatusText.Text = "Checking paired devices and listening for nearby Bluetooth LE advertisements. Keep this window open.";

        try
        {
            var found = await _discovery.DiscoverAsync(
                TimeSpan.FromSeconds(10),
                _scanCancellation.Token);

            _allDevices.Clear();
            _allDevices.AddRange(found);
            _selectedDevice = null;
            ShowDeviceDetails(null);
            UpdateCounts();
            ApplyFilters();

            SidebarStatusText.Text = _discovery.LastScanWarning is null
                ? "Discovery complete"
                : "Discovery completed with limits";
            ScanStatusText.Text = _discovery.LastScanWarning is null
                ? $"Discovery complete · {found.Count} device(s) found."
                : $"Some results may be missing. {_discovery.LastScanWarning}";
        }
        catch (OperationCanceledException)
        {
            SidebarStatusText.Text = "Scan stopped";
            ScanStatusText.Text = "Discovery was stopped. The previous results are still available.";
        }
        catch (Exception ex)
        {
            SidebarStatusText.Text = "Discovery error";
            ScanStatusText.Text = $"Bluetooth discovery failed: {ex.Message}";
        }
        finally
        {
            _scanCancellation?.Dispose();
            _scanCancellation = null;
            _isScanning = false;
            ScanProgress.IsActive = false;
            ScanButton.Content = "Scan for devices";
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
            "All devices" => "All devices",
            "Nearby" => "Nearby discovery",
            "Battery" => "Battery monitor",
            _ => "Your devices"
        };
        PageSubtitle.Text = view switch
        {
            "Overview" => "Everything connected, paired, or discovered — in one place.",
            "All devices" => "Browse every device Windows knows about and everything found nearby.",
            "Nearby" => "Devices currently advertising over Bluetooth Low Energy.",
            "Battery" => "Battery levels reported by compatible devices. Missing data is never guessed.",
            _ => string.Empty
        };
        ListHeading.Text = view switch
        {
            "Nearby" => "Nearby devices",
            "Battery" => "Battery overview",
            "All devices" => "All Bluetooth devices",
            _ => "Devices"
        };
        DeviceListCaption.Text = view switch
        {
            "Nearby" => "Unpaired devices may appear when they advertise over Bluetooth LE.",
            "Battery" => "Only actual battery readings are shown.",
            _ => "Select a device to inspect its details."
        };

        foreach (var child in NavigationMenu.Children)
        {
            if (child is not Button navButton)
                continue;

            var selected = navButton == button;
            navButton.Background = new SolidColorBrush(selected
                ? Color.FromArgb(255, 33, 52, 75)
                : Color.FromArgb(0, 0, 0, 0));
            navButton.Foreground = new SolidColorBrush(selected
                ? Color.FromArgb(255, 139, 210, 255)
                : Color.FromArgb(255, 170, 182, 199));
        }

        _selectedDevice = null;
        ShowDeviceDetails(null);
        ApplyFilters();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_uiReady)
            ApplyFilters();
    }

    private void CategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiReady)
            ApplyFilters();
    }

    private void DevicesList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not DeviceRow row)
            return;

        _selectedDevice = row.Device;
        ShowDeviceDetails(_selectedDevice);
    }

    private void ApplyFilters()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var category = (CategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All categories";

        var filtered = _allDevices.Where(device =>
        {
            var isNearby = device.Transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true;
            var matchesView = _currentView switch
            {
                "Nearby" => isNearby,
                "Battery" => device.Battery.Percentage.HasValue,
                _ => true
            };

            var matchesQuery = string.IsNullOrWhiteSpace(query) ||
                device.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                device.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                device.Category.ToString().Contains(query, StringComparison.OrdinalIgnoreCase);

            var matchesCategory = category switch
            {
                "Audio" => device.Category == DeviceCategory.Audio,
                "Mouse" => device.Category == DeviceCategory.Mouse,
                "Keyboard" => device.Category == DeviceCategory.Keyboard,
                "Game controller" => device.Category == DeviceCategory.GameController,
                "Phone" => device.Category == DeviceCategory.Phone,
                "Other" => device.Category is DeviceCategory.Other or DeviceCategory.Unknown
                    or DeviceCategory.Sensor or DeviceCategory.Modem,
                _ => true
            };

            return matchesView && matchesQuery && matchesCategory;
        }).ToList();

        _visibleRows.Clear();
        foreach (var device in filtered)
            _visibleRows.Add(new DeviceRow(device));

        VisibleCountText.Text = $"{filtered.Count} {(filtered.Count == 1 ? "DEVICE" : "DEVICES")}";
        DevicesList.Visibility = filtered.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = filtered.Count > 0 ? Visibility.Collapsed : Visibility.Visible;

        if (filtered.Count == 0)
        {
            var noScan = _allDevices.Count == 0;
            EmptyTitle.Text = noScan ? "Your device list is empty" : "No matching devices";
            EmptyDescription.Text = noScan
                ? "Start a scan to load paired devices and discover nearby Bluetooth LE devices."
                : "Try another search, clear the category filter, or switch to another section.";
        }
    }

    private void UpdateCounts()
    {
        DeviceCountText.Text = _allDevices.Count.ToString();
        PairedCountText.Text = _allDevices.Count(device =>
            device.ConnectionState is DeviceConnectionState.Connected or DeviceConnectionState.Paired).ToString();
        BatteryCountText.Text = _allDevices.Count(device => device.Battery.Percentage.HasValue).ToString();
    }

    private void ShowDeviceDetails(DeviceSummary? device)
    {
        if (device is null)
        {
            DetailIcon.Glyph = "\uE702";
            DetailName.Text = "Nothing selected";
            DetailCategory.Text = "Bluetooth device";
            DetailStatus.Text = "Waiting for selection";
            DetailAddress.Text = "—";
            DetailConnection.Text = "—";
            DetailBattery.Text = "Not reported";
            DetailSeen.Text = "—";
            DetailStatePill.Background = new SolidColorBrush(Color.FromArgb(255, 37, 51, 66));
            return;
        }

        DetailIcon.Glyph = DeviceRow.GetIcon(device.Category);
        DetailName.Text = device.Name;
        DetailCategory.Text = device.Category.ToString();
        DetailStatus.Text = DeviceRow.GetState(device.ConnectionState, device.Transport);
        DetailAddress.Text = device.Id;
        DetailConnection.Text = device.ConnectionState switch
        {
            DeviceConnectionState.Connected => "Connected",
            DeviceConnectionState.Paired => "Paired",
            DeviceConnectionState.Disconnected => "Disconnected",
            DeviceConnectionState.Connecting => "Connecting",
            _ => "Detected nearby"
        };
        DetailBattery.Text = device.Battery.Percentage is byte percent ? $"{percent}%" : "Not reported";
        DetailSeen.Text = device.LastSeen is DateTimeOffset seen ? seen.LocalDateTime.ToString("g") : "—";

        var color = device.ConnectionState == DeviceConnectionState.Connected
            ? Color.FromArgb(255, 30, 67, 55)
            : Color.FromArgb(255, 37, 51, 66);
        DetailStatePill.Background = new SolidColorBrush(color);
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
}

public sealed class DeviceRow
{
    public DeviceRow(DeviceSummary device)
    {
        Device = device;
        Name = device.Name;
        Meta = $"{device.Category}  ·  {device.Transport ?? "Bluetooth"}  ·  {ShortId(device.Id)}";
        State = GetState(device.ConnectionState, device.Transport);
        BatteryText = device.Battery.Percentage is byte percent ? $"{percent}% battery" : "No battery data";
        IconGlyph = GetIcon(device.Category);
        StateColor = new SolidColorBrush(device.ConnectionState switch
        {
            DeviceConnectionState.Connected => Color.FromArgb(255, 112, 218, 176),
            DeviceConnectionState.Paired => Color.FromArgb(255, 132, 185, 225),
            DeviceConnectionState.Disconnected => Color.FromArgb(255, 160, 172, 190),
            _ => Color.FromArgb(255, 224, 190, 122)
        });
    }

    public DeviceSummary Device { get; }
    public string Name { get; }
    public string Meta { get; }
    public string State { get; }
    public string BatteryText { get; }
    public string IconGlyph { get; }
    public Brush StateColor { get; }

    public static string GetState(DeviceConnectionState state, string? transport) => state switch
    {
        DeviceConnectionState.Connected => "Connected",
        DeviceConnectionState.Paired => "Paired",
        DeviceConnectionState.Disconnected => "Disconnected",
        DeviceConnectionState.Connecting => "Connecting",
        _ when transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true => "Nearby",
        _ => "Detected"
    };

    public static string GetIcon(DeviceCategory category) => category switch
    {
        DeviceCategory.Audio => "\uE7F6",
        DeviceCategory.Mouse => "\uE962",
        DeviceCategory.Keyboard => "\uE765",
        DeviceCategory.GameController => "\uE7FC",
        DeviceCategory.Phone => "\uE8EA",
        _ => "\uE702"
    };

    private static string ShortId(string id) => id.Length <= 16 ? id : $"…{id[^16..]}";
}
