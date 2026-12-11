using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BluetoothHub.App.Services;
using BluetoothHub.Core.Models;

namespace BluetoothHub.App;

public partial class MainWindow : Window
{
    private readonly WindowsBluetoothDiscoveryService _discovery = new();
    private readonly ObservableCollection<DeviceRow> _visibleRows = [];
    private readonly List<DeviceSummary> _allDevices = [];
    private CancellationTokenSource? _scanCancellation;
    private string _currentView = "Overview";
    private bool _uiReady;
    private bool _isScanning;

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
            ScanStatusText.Text = "Останавливаем поиск…";
            return;
        }

        _isScanning = true;
        _scanCancellation = new CancellationTokenSource();
        ScanButton.Content = "Остановить";
        ScanProgress.Visibility = Visibility.Visible;
        SidebarStatusText.Text = "Поиск устройств";
        ScanStatusText.Text = "Проверяем сопряжённые устройства и ищем Bluetooth LE поблизости.";

        try
        {
            var found = await _discovery.DiscoverAsync(TimeSpan.FromSeconds(10), _scanCancellation.Token);
            _allDevices.Clear();
            _allDevices.AddRange(found);
            DevicesList.SelectedItem = null;
            ShowDeviceDetails(null);
            UpdateCounts();
            ApplyFilters();
            SidebarStatusText.Text = _discovery.LastScanWarning is null ? "Поиск завершён" : "Поиск завершён с ограничениями";
            ScanStatusText.Text = _discovery.LastScanWarning is null
                ? $"Найдено устройств: {found.Count}."
                : $"Некоторые результаты могут отсутствовать. {_discovery.LastScanWarning}";
        }
        catch (OperationCanceledException)
        {
            SidebarStatusText.Text = "Поиск остановлен";
            ScanStatusText.Text = "Поиск устройств был остановлен.";
        }
        catch (Exception ex)
        {
            SidebarStatusText.Text = "Ошибка поиска";
            ScanStatusText.Text = $"Не удалось выполнить поиск Bluetooth: {ex.Message}";
        }
        finally
        {
            _scanCancellation?.Dispose();
            _scanCancellation = null;
            _isScanning = false;
            ScanProgress.Visibility = Visibility.Collapsed;
            ScanButton.Content = "⌁  Сканировать";
        }
    }

    private void Navigation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string view) return;

        _currentView = view;
        PageTitle.Text = view switch
        {
            "Overview" => "Ваши устройства",
            "All devices" => "Сопряжённые устройства",
            "Nearby" => "Поблизости",
            "Battery" => "Монитор батареи",
            _ => "Ваши устройства"
        };
        PageSubtitle.Text = view switch
        {
            "Overview" => "Подключённые, сопряжённые и найденные устройства.",
            "All devices" => "Устройства, сохранённые в Windows.",
            "Nearby" => "Устройства, обнаруженные поблизости через Bluetooth LE.",
            "Battery" => "Заряд отображается только для совместимых устройств.",
            _ => ""
        };

        foreach (var child in NavigationMenu.Children)
        {
            if (child is not Button nav) continue;
            var selected = nav == button;
            nav.Background = selected ? new SolidColorBrush(Color.FromRgb(57, 51, 79)) : Brushes.Transparent;
            nav.Foreground = selected ? new SolidColorBrush(Color.FromRgb(195, 184, 255)) : new SolidColorBrush(Color.FromRgb(167, 166, 182));
        }

        DevicesList.SelectedItem = null;
        ShowDeviceDetails(null);
        ApplyFilters();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_uiReady) ApplyFilters();
    }

    private void CategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiReady) ApplyFilters();
    }

    private void DevicesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ShowDeviceDetails((DevicesList.SelectedItem as DeviceRow)?.Device);
    }

    private void ApplyFilters()
    {
        var query = SearchBox.Text?.Trim() ?? "";
        var category = (CategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Все типы";

        var filtered = _allDevices.Where(device =>
        {
            var nearby = device.Transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true;
            var viewMatch = _currentView switch
            {
                "Nearby" => nearby,
                "Battery" => device.Battery.Percentage.HasValue,
                "All devices" => device.ConnectionState is DeviceConnectionState.Paired or DeviceConnectionState.Connected or DeviceConnectionState.Disconnected,
                _ => true
            };

            var queryMatch = string.IsNullOrWhiteSpace(query)
                || device.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || device.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                || device.Category.ToString().Contains(query, StringComparison.OrdinalIgnoreCase);

            var categoryMatch = category switch
            {
                "Аудио" => device.Category == DeviceCategory.Audio,
                "Мышь" => device.Category == DeviceCategory.Mouse,
                "Клавиатура" => device.Category == DeviceCategory.Keyboard,
                "Геймпад" => device.Category == DeviceCategory.GameController,
                "Телефон" => device.Category == DeviceCategory.Phone,
                "Другое" => device.Category is DeviceCategory.Other or DeviceCategory.Unknown or DeviceCategory.Sensor or DeviceCategory.Modem,
                _ => true
            };

            return viewMatch && queryMatch && categoryMatch;
        }).ToList();

        _visibleRows.Clear();
        foreach (var device in filtered) _visibleRows.Add(new DeviceRow(device));

        VisibleCountText.Text = $"{filtered.Count} {(filtered.Count == 1 ? "УСТРОЙСТВО" : "УСТРОЙСТВ")}";
        DevicesList.Visibility = filtered.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = filtered.Count > 0 ? Visibility.Collapsed : Visibility.Visible;

        if (filtered.Count == 0)
        {
            var noScan = _allDevices.Count == 0;
            EmptyTitle.Text = noScan ? "Пока нет устройств" : "Ничего не найдено";
            EmptyDescription.Text = noScan
                ? "Запустите сканирование, чтобы загрузить сопряжённые устройства и найти новые."
                : "Измените поисковый запрос, сбросьте фильтр или выберите другой раздел.";
        }
    }

    private void UpdateCounts()
    {
        DeviceCountText.Text = _allDevices.Count.ToString();
    }

    private void ShowDeviceDetails(DeviceSummary? device)
    {
        if (device is null)
        {
            DetailIcon.Text = "◈";
            DetailName.Text = "Ничего не выбрано";
            DetailCategory.Text = "Выберите устройство из списка";
            DetailStatus.Text = "Ожидание выбора";
            DetailAddress.Text = "—";
            DetailConnection.Text = "—";
            DetailBattery.Text = "Нет данных";
            DetailSeen.Text = "—";
            DetailStatePill.Background = new SolidColorBrush(Color.FromRgb(55, 58, 69));
            return;
        }

        DetailIcon.Text = GetCategoryIcon(device.Category);
        DetailName.Text = device.Name;
        DetailCategory.Text = GetCategoryLabel(device.Category);
        DetailStatus.Text = DeviceRow.GetState(device.ConnectionState, device.Transport);
        DetailAddress.Text = device.Id;
        DetailConnection.Text = device.ConnectionState switch
        {
            DeviceConnectionState.Connected => "Подключено",
            DeviceConnectionState.Paired => "Сопряжено",
            DeviceConnectionState.Disconnected => "Отключено",
            DeviceConnectionState.Connecting => "Подключение…",
            _ => device.Transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true ? "Поблизости" : "Обнаружено"
        };
        DetailBattery.Text = device.Battery.Percentage is byte p ? $"{p}%" : "Не передаётся";
        DetailSeen.Text = device.LastSeen is DateTimeOffset seen ? seen.LocalDateTime.ToString("g") : "—";

        DetailStatePill.Background = device.ConnectionState == DeviceConnectionState.Connected
            ? new SolidColorBrush(Color.FromRgb(43, 69, 61))
            : new SolidColorBrush(Color.FromRgb(55, 58, 69));
    }

    private static string GetCategoryLabel(DeviceCategory category) => category switch
    {
        DeviceCategory.Audio => "Аудиоустройство",
        DeviceCategory.Mouse => "Мышь",
        DeviceCategory.Keyboard => "Клавиатура",
        DeviceCategory.GameController => "Геймпад",
        DeviceCategory.Phone => "Телефон",
        DeviceCategory.Modem => "Модем",
        DeviceCategory.Sensor => "Датчик",
        DeviceCategory.Other => "Другое устройство",
        _ => "Неизвестный тип"
    };

    private static string GetCategoryIcon(DeviceCategory category) => category switch
    {
        DeviceCategory.Audio => "♫",
        DeviceCategory.Mouse => "⌁",
        DeviceCategory.Keyboard => "⌨",
        DeviceCategory.GameController => "⌘",
        DeviceCategory.Phone => "▯",
        DeviceCategory.Modem => "◉",
        DeviceCategory.Sensor => "⌖",
        _ => "◈"
    };

    private void OpenBluetoothSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = $"Не удалось открыть настройки Bluetooth Windows: {ex.Message}";
        }
    }
}

public sealed class DeviceRow
{
    public DeviceRow(DeviceSummary device)
    {
        Device = device;
        Name = device.Name;
        Meta = $"{GetCategoryLabel(device.Category)}  ·  {GetTransportLabel(device.Transport)}  ·  {ShortId(device.Id)}";
        State = GetState(device.ConnectionState, device.Transport);
        BatteryText = device.Battery.Percentage is byte p ? $"{p}% заряда" : "Нет данных о заряде";
        StateColor = new SolidColorBrush(device.ConnectionState switch
        {
            DeviceConnectionState.Connected => Color.FromRgb(114, 214, 173),
            DeviceConnectionState.Paired => Color.FromRgb(177, 169, 219),
            DeviceConnectionState.Disconnected => Color.FromRgb(137, 137, 154),
            _ => Color.FromRgb(233, 189, 114)
        });
    }

    public DeviceSummary Device { get; }
    public string Name { get; }
    public string Meta { get; }
    public string State { get; }
    public string BatteryText { get; }
    public Brush StateColor { get; }

    public static string GetState(DeviceConnectionState state, string? transport) => state switch
    {
        DeviceConnectionState.Connected => "Подключено",
        DeviceConnectionState.Paired => "Сопряжено",
        DeviceConnectionState.Disconnected => "Отключено",
        DeviceConnectionState.Connecting => "Подключение…",
        _ when transport?.Contains("Nearby", StringComparison.OrdinalIgnoreCase) == true => "Поблизости",
        _ => "Обнаружено"
    };

    private static string GetCategoryLabel(DeviceCategory category) => category switch
    {
        DeviceCategory.Audio => "Аудио",
        DeviceCategory.Mouse => "Мышь",
        DeviceCategory.Keyboard => "Клавиатура",
        DeviceCategory.GameController => "Геймпад",
        DeviceCategory.Phone => "Телефон",
        DeviceCategory.Modem => "Модем",
        DeviceCategory.Sensor => "Датчик",
        DeviceCategory.Other => "Другое",
        _ => "Неизвестный тип"
    };

    private static string GetTransportLabel(string? transport)
    {
        if (string.IsNullOrWhiteSpace(transport)) return "Bluetooth";
        if (transport.Contains("Nearby", StringComparison.OrdinalIgnoreCase)) return "Рядом";
        if (transport.Contains("LE", StringComparison.OrdinalIgnoreCase)) return "Bluetooth LE";
        return transport;
    }

    private static string ShortId(string id) => id.Length <= 16 ? id : $"…{id[^16..]}";
}