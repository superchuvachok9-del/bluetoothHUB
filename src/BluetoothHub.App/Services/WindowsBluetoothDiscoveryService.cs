using System.Collections.Concurrent;
using BluetoothHub.Core.Abstractions;
using BluetoothHub.Core.Models;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Enumeration;

namespace BluetoothHub.App.Services;

/// <summary>
/// Discovers paired Bluetooth devices and nearby BLE advertisers using Windows APIs.
/// Windows only reports battery data for devices that expose a supported battery service;
/// this discovery service deliberately does not fabricate battery percentages.
/// </summary>
public sealed class WindowsBluetoothDiscoveryService : IDeviceDiscoveryService
{
    private static readonly string[] DeviceProperties =
    [
        "System.Devices.Aep.DeviceAddress",
        "System.Devices.Aep.IsConnected",
        "System.Devices.Aep.Bluetooth.Le.IsConnectable"
    ];

    public async Task<IReadOnlyList<DeviceSummary>> DiscoverAsync(
        TimeSpan scanDuration,
        CancellationToken cancellationToken = default)
    {
        var devices = new ConcurrentDictionary<string, DeviceSummary>(StringComparer.OrdinalIgnoreCase);

        await AddPairedDevicesAsync(
            BluetoothDevice.GetDeviceSelectorFromPairingState(true),
            devices,
            cancellationToken);

        await AddPairedDevicesAsync(
            BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),
            devices,
            cancellationToken);

        await ScanForNearbyBleDevicesAsync(
            scanDuration < TimeSpan.FromSeconds(2) ? TimeSpan.FromSeconds(2) : scanDuration,
            devices,
            cancellationToken);

        return devices.Values
            .OrderByDescending(device => device.ConnectionState == DeviceConnectionState.Connected)
            .ThenBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    private static async Task AddPairedDevicesAsync(
        string selector,
        ConcurrentDictionary<string, DeviceSummary> devices,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        DeviceInformationCollection found;
        try
        {
            found = await DeviceInformation.FindAllAsync(selector, DeviceProperties);
        }
        catch (Exception)
        {
            // Some Bluetooth radio/driver combinations do not expose one of the selectors.
            return;
        }

        foreach (var item in found)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var address = GetString(item, "System.Devices.Aep.DeviceAddress");
            var id = string.IsNullOrWhiteSpace(address) ? item.Id : address;
            if (string.IsNullOrWhiteSpace(id))
                continue;

            var connected = GetBoolean(item, "System.Devices.Aep.IsConnected");
            devices[id] = new DeviceSummary(
                id,
                string.IsNullOrWhiteSpace(item.Name) ? "Unknown device" : item.Name,
                null,
                Categorize(item.Name),
                connected ? DeviceConnectionState.Connected : DeviceConnectionState.Paired,
                BatteryReading.Unavailable("This device has not exposed battery information yet."),
                "Bluetooth",
                DateTimeOffset.Now);
        }
    }

    private static async Task ScanForNearbyBleDevicesAsync(
        TimeSpan duration,
        ConcurrentDictionary<string, DeviceSummary> devices,
        CancellationToken cancellationToken)
    {
        var watcher = new BluetoothLEAdvertisementWatcher
        {
            ScanningMode = BluetoothLEScanningMode.Active
        };

        void OnReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
        {
            var id = args.BluetoothAddress.ToString("X12");
            var name = args.Advertisement.LocalName;
            if (string.IsNullOrWhiteSpace(name))
                name = "Bluetooth LE device";

            devices.AddOrUpdate(
                id,
                _ => new DeviceSummary(
                    id,
                    name,
                    null,
                    Categorize(name),
                    DeviceConnectionState.Disconnected,
                    BatteryReading.Unavailable("Battery data is not included in Bluetooth discovery advertisements."),
                    "Bluetooth LE",
                    DateTimeOffset.Now),
                (_, existing) => existing with
                {
                    Name = name,
                    LastSeen = DateTimeOffset.Now,
                    Transport = "Bluetooth LE"
                });
        }

        watcher.Received += OnReceived;
        try
        {
            watcher.Start();
            await Task.Delay(duration, cancellationToken);
        }
        finally
        {
            watcher.Received -= OnReceived;
            if (watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started)
                watcher.Stop();
        }
    }

    private static string? GetString(DeviceInformation item, string key) =>
        item.Properties.TryGetValue(key, out var value) ? value?.ToString() : null;

    private static bool GetBoolean(DeviceInformation item, string key) =>
        item.Properties.TryGetValue(key, out var value) && value is bool result && result;

    private static DeviceCategory Categorize(string? name)
    {
        var value = name?.ToLowerInvariant() ?? string.Empty;
        if (value.Contains("headphone") || value.Contains("headset") || value.Contains("earbud") || value.Contains("speaker"))
            return DeviceCategory.Audio;
        if (value.Contains("mouse"))
            return DeviceCategory.Mouse;
        if (value.Contains("keyboard"))
            return DeviceCategory.Keyboard;
        if (value.Contains("controller") || value.Contains("gamepad") || value.Contains("xbox") || value.Contains("playstation"))
            return DeviceCategory.GameController;
        if (value.Contains("phone") || value.Contains("iphone") || value.Contains("pixel") || value.Contains("galaxy"))
            return DeviceCategory.Phone;
        if (value.Contains("modem") || value.Contains("hotspot"))
            return DeviceCategory.Modem;
        return DeviceCategory.Unknown;
    }
}
