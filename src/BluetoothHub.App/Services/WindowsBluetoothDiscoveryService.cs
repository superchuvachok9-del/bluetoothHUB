using System.Collections.Concurrent;
using BluetoothHub.Core.Abstractions;
using BluetoothHub.Core.Models;
using Windows.Devices.Bluetooth;
using Windows.Foundation;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Enumeration;

namespace BluetoothHub.App.Services;

/// <summary>
/// Reads paired classic/BLE devices from Windows and listens for nearby BLE advertisements.
/// Classic Bluetooth devices that are not paired are not guaranteed to appear in a BLE scan.
/// </summary>
public sealed class WindowsBluetoothDiscoveryService : IDeviceDiscoveryService
{
    private static readonly string[] DeviceProperties =
    [
        "System.Devices.Aep.DeviceAddress",
        "System.Devices.Aep.IsConnected"
    ];

    public string? LastScanWarning { get; private set; }

    public async Task<IReadOnlyList<DeviceSummary>> DiscoverAsync(
        TimeSpan scanDuration,
        CancellationToken cancellationToken = default)
    {
        LastScanWarning = null;
        var warnings = new List<string>();
        var devices = new ConcurrentDictionary<string, DeviceSummary>(StringComparer.OrdinalIgnoreCase);

        await ReadPairedDevicesAsync(
            BluetoothDevice.GetDeviceSelectorFromPairingState(true),
            "Bluetooth",
            devices,
            warnings,
            cancellationToken);

        await ReadPairedDevicesAsync(
            BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),
            "Bluetooth LE",
            devices,
            warnings,
            cancellationToken);

        await ScanForNearbyBleDevicesAsync(
            scanDuration < TimeSpan.FromSeconds(3) ? TimeSpan.FromSeconds(3) : scanDuration,
            devices,
            warnings,
            cancellationToken);

        LastScanWarning = warnings.Count == 0 ? null : string.Join(" ", warnings.Distinct());
        return devices.Values
            .OrderByDescending(device => device.ConnectionState == DeviceConnectionState.Connected)
            .ThenByDescending(device => device.ConnectionState == DeviceConnectionState.Paired)
            .ThenBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    private static async Task ReadPairedDevicesAsync(
        string selector,
        string transport,
        ConcurrentDictionary<string, DeviceSummary> devices,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        DeviceInformationCollection found;
        try
        {
            found = await DeviceInformation.FindAllAsync(selector, DeviceProperties);
        }
        catch (Exception ex)
        {
            warnings.Add($"Windows could not read the paired {transport} device list ({ex.Message}).");
            return;
        }

        foreach (var item in found)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var address = GetString(item, "System.Devices.Aep.DeviceAddress");
            var id = NormalizeAddress(address) ?? item.Id;
            if (string.IsNullOrWhiteSpace(id))
                continue;

            var connected = GetBoolean(item, "System.Devices.Aep.IsConnected");
            var name = string.IsNullOrWhiteSpace(item.Name) ? "Unnamed Bluetooth device" : item.Name;
            devices[id] = new DeviceSummary(
                id,
                name,
                null,
                Categorize(name),
                connected ? DeviceConnectionState.Connected : DeviceConnectionState.Paired,
                BatteryReading.Unavailable("Windows has not provided a battery report for this device."),
                transport,
                DateTimeOffset.Now,
                item.Id);
        }
    }

    private static async Task ScanForNearbyBleDevicesAsync(
        TimeSpan duration,
        ConcurrentDictionary<string, DeviceSummary> devices,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        BluetoothLEAdvertisementWatcher? watcher = null;
        TypedEventHandler<BluetoothLEAdvertisementWatcher, BluetoothLEAdvertisementReceivedEventArgs>? received = null;

        try
        {
            watcher = new BluetoothLEAdvertisementWatcher
            {
                ScanningMode = BluetoothLEScanningMode.Active
            };

            received = (_, args) =>
            {
                var id = args.BluetoothAddress.ToString("X12");
                if (string.IsNullOrWhiteSpace(id))
                    return;

                var name = args.Advertisement.LocalName;
                if (string.IsNullOrWhiteSpace(name))
                    name = "Unnamed nearby device";

                var key = NormalizeAddress(id) ?? id;
                devices.AddOrUpdate(
                    key,
                    _ => new DeviceSummary(
                        key,
                        name,
                        null,
                        Categorize(name),
                        DeviceConnectionState.Unknown,
                        BatteryReading.Unavailable("Bluetooth advertisements do not provide a reliable battery percentage."),
                        "Bluetooth LE · Nearby",
                        DateTimeOffset.Now),
                    (_, existing) => existing with
                    {
                        Name = existing.Name == "Unnamed nearby device" && name != "Unnamed nearby device"
                            ? name
                            : existing.Name,
                        LastSeen = DateTimeOffset.Now,
                        Transport = existing.ConnectionState == DeviceConnectionState.Paired
                            ? existing.Transport
                            : "Bluetooth LE · Nearby"
                    });
            };

            watcher.Received += received;
            watcher.Start();

            if (watcher.Status != BluetoothLEAdvertisementWatcherStatus.Started)
                warnings.Add($"Bluetooth LE scan did not start (watcher status: {watcher.Status}).");

            await Task.Delay(duration, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            warnings.Add($"Nearby Bluetooth LE discovery is unavailable ({ex.Message}). Paired devices are still shown when Windows can read them.");
        }
        finally
        {
            if (watcher is not null)
            {
                if (received is not null)
                    watcher.Received -= received;

                if (watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started)
                    watcher.Stop();
            }
        }
    }

    private static string? GetString(DeviceInformation item, string key) =>
        item.Properties.TryGetValue(key, out var value) ? value?.ToString() : null;

    private static bool GetBoolean(DeviceInformation item, string key)
    {
        if (!item.Properties.TryGetValue(key, out var value) || value is null)
            return false;

        return value is bool boolean
            ? boolean
            : bool.TryParse(value.ToString(), out var parsed) && parsed;
    }

    private static string? NormalizeAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var normalized = new string(address.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
        return normalized.Length == 12 ? normalized : null;
    }

    private static DeviceCategory Categorize(string? name)
    {
        var value = name?.ToLowerInvariant() ?? string.Empty;
        if (value.Contains("headphone") || value.Contains("headset") || value.Contains("earbud") || value.Contains("speaker"))
            return DeviceCategory.Audio;
        if (value.Contains("mouse")) return DeviceCategory.Mouse;
        if (value.Contains("keyboard")) return DeviceCategory.Keyboard;
        if (value.Contains("controller") || value.Contains("gamepad") || value.Contains("xbox") || value.Contains("playstation"))
            return DeviceCategory.GameController;
        if (value.Contains("phone") || value.Contains("iphone") || value.Contains("pixel") || value.Contains("galaxy"))
            return DeviceCategory.Phone;
        if (value.Contains("modem") || value.Contains("hotspot")) return DeviceCategory.Modem;
        return DeviceCategory.Unknown;
    }
}
