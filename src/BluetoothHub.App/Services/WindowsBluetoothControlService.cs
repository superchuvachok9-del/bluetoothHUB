using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace BluetoothHub.App.Services;

public sealed class WindowsBluetoothControlService : IDisposable
{
    private readonly Dictionary<string, (BluetoothLEDevice Device, GattSession Session)> _connections = new(StringComparer.OrdinalIgnoreCase);

    public async Task<string> PairAsync(string nativeId, string address)
    {
        var info = await GetDeviceInformationAsync(nativeId, address);
        if (info is null) throw new InvalidOperationException("Windows больше не видит это устройство. Запустите сканирование ещё раз.");
        if (!info.Pairing.IsPaired)
        {
            if (!info.Pairing.CanPair) throw new InvalidOperationException("Это устройство не разрешает сопряжение через Windows.");
            var result = await info.Pairing.PairAsync();
            if (result.Status is not (DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired))
                throw new InvalidOperationException($"Windows не выполнила сопряжение: {result.Status}.");
        }
        return "Устройство сопряжено.";
    }

    public async Task<string> ForgetAsync(string nativeId, string address)
    {
        var info = await GetDeviceInformationAsync(nativeId, address);
        if (info is null) throw new InvalidOperationException("Не удалось найти сопряжённое устройство в Windows.");
        if (!info.Pairing.IsPaired) throw new InvalidOperationException("Устройство уже не сопряжено.");
        var result = await info.Pairing.UnpairAsync();
        if (result.Status != DeviceUnpairingResultStatus.Unpaired)
            throw new InvalidOperationException($"Windows не смогла удалить сопряжение: {result.Status}.");
        return "Сопряжение удалено.";
    }

    public async Task<string> ConnectAsync(string nativeId, string address)
    {
        if (string.IsNullOrWhiteSpace(nativeId))
            throw new InvalidOperationException("Для этого устройства Windows не предоставила идентификатор. Повторите сканирование.");

        if (_connections.Remove(address, out var previous))
        {
            previous.Session.Dispose();
            previous.Device.Dispose();
        }

        var device = await BluetoothLEDevice.FromIdAsync(nativeId);
        if (device is null)
            throw new InvalidOperationException("Windows не предоставляет универсальное подключение для этого классического Bluetooth-устройства. Сопряжение и удаление устройства доступны прямо в приложении.");

        try
        {
            var session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId);
            if (session is null) throw new InvalidOperationException("Windows не создала GATT-сессию для устройства.");
            session.MaintainConnection = true;
            _connections[address] = (device, session);
            return "Запрос на подключение отправлен.";
        }
        catch
        {
            device.Dispose();
            throw;
        }
    }

    public async Task<string> DisconnectAsync(string nativeId, string address)
    {
        if (_connections.Remove(address, out var connection))
        {
            connection.Session.MaintainConnection = false;
            connection.Session.Dispose();
            connection.Device.Dispose();
            return "Запрос на отключение отправлен.";
        }

        if (string.IsNullOrWhiteSpace(nativeId))
            throw new InvalidOperationException("Windows не предоставила идентификатор устройства для отключения.");
        var device = await BluetoothLEDevice.FromIdAsync(nativeId);
        if (device is null)
            throw new InvalidOperationException("Windows не предоставляет программное отключение для этого классического Bluetooth-устройства.");
        try
        {
            var session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId);
            if (session is null) throw new InvalidOperationException("Не удалось получить BLE-сессию устройства.");
            session.MaintainConnection = false;
            session.Dispose();
            return "Запрос на отключение отправлен.";
        }
        finally
        {
            device.Dispose();
        }
    }

    private static async Task<DeviceInformation?> GetDeviceInformationAsync(string nativeId, string address)
    {
        if (!string.IsNullOrWhiteSpace(nativeId))
        {
            try { return await DeviceInformation.CreateFromIdAsync(nativeId); }
            catch { }
        }

        var normalized = new string((address ?? string.Empty).Where(Uri.IsHexDigit).ToArray());
        if (normalized.Length != 12 || !ulong.TryParse(normalized, System.Globalization.NumberStyles.HexNumber, null, out var bluetoothAddress))
            return null;
        var device = await BluetoothLEDevice.FromBluetoothAddressAsync(bluetoothAddress);
        return device?.DeviceInformation;
    }

    public void Dispose()
    {
        foreach (var connection in _connections.Values)
        {
            connection.Session.MaintainConnection = false;
            connection.Session.Dispose();
            connection.Device.Dispose();
        }
        _connections.Clear();
    }
}