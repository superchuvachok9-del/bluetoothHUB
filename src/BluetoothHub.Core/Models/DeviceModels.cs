namespace BluetoothHub.Core.Models;

public enum DeviceConnectionState { Unknown, Connected, Disconnected, Connecting, Paired }
public enum DeviceCategory { Unknown, Audio, Mouse, Keyboard, GameController, Phone, Modem, Sensor, Other }
public enum BatteryDataState { Available, Unavailable, Stale, Unsupported, Error }

public sealed record BatteryReading(byte? Percentage, BatteryDataState State, string? Source, DateTimeOffset? LastUpdated, string? Details = null)
{
    public static BatteryReading Unavailable(string? details = null) => new(null, BatteryDataState.Unavailable, null, null, details);
}

public sealed record DeviceSummary(string Id, string Name, string? Manufacturer, DeviceCategory Category, DeviceConnectionState ConnectionState, BatteryReading Battery, string? Transport, DateTimeOffset? LastSeen, string? NativeId = null);
