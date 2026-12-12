using System.IO;
using System.Text.Json;
using System.Windows;
using BluetoothHub.App.Services;
using BluetoothHub.Core.Models;
using Microsoft.Web.WebView2.Core;
using Windows.Devices.Radios;

namespace BluetoothHub.App;

public partial class MainWindow : Window
{
    private readonly WindowsBluetoothDiscoveryService _discovery = new();
    private readonly WindowsBluetoothControlService _controls = new();
    private CancellationTokenSource? _scanCancellation;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        Closed += (_, _) => { _scanCancellation?.Cancel(); _controls.Dispose(); };
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await Browser.EnsureCoreWebView2Async();
            Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
            Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;

            var webRoot = Path.Combine(AppContext.BaseDirectory, "WebUI");
            if (!Directory.Exists(webRoot))
                throw new DirectoryNotFoundException($"Не найдены файлы интерфейса: {webRoot}");

            Browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "bluetoothhub.local",
                webRoot,
                CoreWebView2HostResourceAccessKind.Allow);

            Browser.CoreWebView2.WebMessageReceived += Browser_WebMessageReceived;
            Browser.CoreWebView2.Navigate("https://bluetoothhub.local/windows.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось запустить интерфейс Bluetooth Hub.\n\n{ex.Message}\n\nУстановите Microsoft Edge WebView2 Runtime.",
                "Bluetooth Hub",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Close();
        }
    }

    private async void Browser_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var message = JsonDocument.Parse(e.WebMessageAsJson);
            var type = message.RootElement.TryGetProperty("type", out var value) ? value.GetString() : null;

            switch (type)
            {
                case "ready":
                case "scan":
                    await ScanAsync();
                    break;
                case "pair":
                case "connect":
                case "disconnect":
                case "forget":
                    await HandleDeviceActionAsync(message.RootElement, type!);
                    break;
                case "setBluetooth":
                    await SetBluetoothAsync(message.RootElement);
                    break;
            }
        }
        catch (Exception ex)
        {
            PostMessage(new { type = "scanFailed", message = ex.Message });
        }
    }


    private async Task HandleDeviceActionAsync(JsonElement message, string action)
    {
        var deviceId = message.TryGetProperty("deviceId", out var idValue) ? idValue.GetString() ?? string.Empty : string.Empty;
        var nativeId = message.TryGetProperty("nativeId", out var nativeValue) ? nativeValue.GetString() ?? string.Empty : string.Empty;
        try
        {
            var result = action switch
            {
                "pair" => await _controls.PairAsync(nativeId, deviceId),
                "connect" => await _controls.ConnectAsync(nativeId, deviceId),
                "disconnect" => await _controls.DisconnectAsync(nativeId, deviceId),
                "forget" => await _controls.ForgetAsync(nativeId, deviceId),
                _ => throw new InvalidOperationException("Неизвестная команда.")
            };
            PostMessage(new { type = "operationResult", deviceId, success = true, message = result });
            await ScanAsync();
        }
        catch (Exception ex)
        {
            PostMessage(new { type = "operationResult", deviceId, success = false, message = ex.Message });
        }
    }

    private async Task SetBluetoothAsync(JsonElement message)
    {
        try
        {
            var enabled = message.TryGetProperty("enabled", out var value) && value.GetBoolean();
            var access = await Radio.RequestAccessAsync();
            if (access != RadioAccessStatus.Allowed)
                throw new InvalidOperationException($"Windows запретила управление Bluetooth-адаптером: {access}.");
            var radios = await Radio.GetRadiosAsync();
            var bluetooth = radios.FirstOrDefault(radio => radio.Kind == RadioKind.Bluetooth);
            if (bluetooth is null) throw new InvalidOperationException("Bluetooth-адаптер не найден.");
            var result = await bluetooth.SetStateAsync(enabled ? RadioState.On : RadioState.Off);
            if (result != RadioAccessStatus.Allowed)
                throw new InvalidOperationException($"Не удалось изменить состояние Bluetooth: {result}.");
            PostMessage(new { type = "adapter", adapterOn = enabled });
            PostMessage(new { type = "operationResult", deviceId = "", success = true, message = enabled ? "Bluetooth включён." : "Bluetooth выключен." });
            if (enabled) await ScanAsync();
        }
        catch (Exception ex)
        {
            PostMessage(new { type = "operationResult", deviceId = "", success = false, message = ex.Message });
        }
    }

    private async Task ScanAsync()
    {
        _scanCancellation?.Cancel();
        _scanCancellation?.Dispose();
        _scanCancellation = new CancellationTokenSource();
        var token = _scanCancellation.Token;
        PostMessage(new { type = "scanStarted" });

        try
        {
            var found = await _discovery.DiscoverAsync(TimeSpan.FromSeconds(8), token);
            var devices = found.Select(ToUiDevice).ToArray();
            PostMessage(new { type = "devices", devices, warning = _discovery.LastScanWarning });
        }
        catch (OperationCanceledException)
        {
            // A newer scan replaced this one.
        }
        catch (Exception ex)
        {
            PostMessage(new { type = "scanFailed", message = ex.Message });
        }
    }

    private static object ToUiDevice(DeviceSummary device)
    {
        var nearby = device.Transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true;
        var status = device.ConnectionState switch
        {
            DeviceConnectionState.Connected => "connected",
            DeviceConnectionState.Paired => "paired",
            DeviceConnectionState.Disconnected => "offline",
            _ when nearby => "nearby",
            _ => "nearby"
        };

        var kind = device.Category switch
        {
            DeviceCategory.Audio => device.Name.Contains("speaker", StringComparison.OrdinalIgnoreCase) ? "speaker" : "headphones",
            DeviceCategory.Mouse => "mouse",
            DeviceCategory.Keyboard => "keyboard",
            DeviceCategory.GameController => "gamepad",
            DeviceCategory.Phone => "phone",
            _ => "unknown"
        };

        object? battery = device.Battery.Percentage is byte percentage
            ? new { kind = "single", level = (int)percentage }
            : null;

        return new
        {
            id = device.Id,
            name = device.Name,
            kind,
            status,
            battery,
            lastActive = status == "connected" ? "Активно сейчас" : nearby ? "Обнаружено поблизости" : "Сохранено в Windows",
            address = device.Id,
            vendor = device.Manufacturer ?? "Неизвестен",
            btVersion = device.Transport ?? "Bluetooth",
            nativeId = device.NativeId,
            profiles = Array.Empty<string>(),
            codec = (string?)null,
            rssi = (int?)null,
            pairedAt = nearby ? null : "Сохранено в Windows",
            autoConnect = false
        };
    }

    private void PostMessage<T>(T message)
    {
        if (Browser.CoreWebView2 is null) return;
        var json = JsonSerializer.Serialize(message);
        Browser.CoreWebView2.PostWebMessageAsJson(json);
    }
}
