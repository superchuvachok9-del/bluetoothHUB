using BluetoothHub.Core.Models;

namespace BluetoothHub.Core.Abstractions;

public interface IDeviceDiscoveryService
{
    Task<IReadOnlyList<DeviceSummary>> DiscoverAsync(
        TimeSpan scanDuration,
        CancellationToken cancellationToken = default);
}
