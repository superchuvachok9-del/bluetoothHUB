using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using BluetoothHub.App.Services;
using BluetoothHub.Core.Models;
using Microsoft.Web.WebView2.Core;

namespace BluetoothHub.App;

public partial class MainWindow : Window
{
    private readonly WindowsBluetoothDiscoveryService _discovery = new();
    private CancellationTokenSource? _scanCancellation;
    private bool _browserReady;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        Closed += (_, _) => _scanCancellation?.Cancel();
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
            Browser.CoreWebView2.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess && !_browserReady)
                {
                    _browserReady = true;
                    _ = ScanAsync();
                }
            };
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
                case "openBluetoothSettings":
                    Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
                    break;
            }
        }
        catch (Exception ex)
        {
            PostMessage(new { type = "scanFailed", message = ex.Message });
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
