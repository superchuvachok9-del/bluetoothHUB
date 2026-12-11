using BluetoothHub.Core.Models;

namespace BluetoothHub.Core.Abstractions;

public interface IDeviceDiscoveryService
{
    IAsyncEnumerable<DeviceSummary> GetKnownDevicesAsync(CancellationToken cancellationToken = default);
}
