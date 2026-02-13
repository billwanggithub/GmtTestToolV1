using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Views;
using Microsoft.Extensions.DependencyInjection;

namespace GmtTestTool.ViewModels;

/// <summary>
/// USB 連接管理 ViewModel
/// 完全獨立的模組，負責 USB 裝置掃描、連接、監控
/// </summary>
public partial class UsbConnectionViewModel : ObservableObject
{
    private readonly UsbDeviceManager _usbDeviceManager;
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly ITransportLayer _transport;
    private readonly IHardwareInitializationService _hardwareInitService;
    private readonly UserPreferencesService _preferencesService;
    private readonly TaskCompletionSource<bool> _initialDetectionTcs = new();
    private bool _isInitialAutoDetectActive = false;
    private bool _hasSetInitialDetection = false;
    private bool _isLoadingFromService = false;  // 防止循環保存

    /// <summary>
    /// 供外部等待初始 USB 偵測完成的 Task
    /// </summary>
    public Task InitialDetectionTask => _initialDetectionTcs.Task;

    private void SetInitialDetectionResult(bool result)
    {
        if (!_hasSetInitialDetection)
        {
            _initialDetectionTcs.TrySetResult(result);
            _hasSetInitialDetection = true;
            _logger.Debug($"初始 USB 偵測已完成 (Result={result})");
        }
    }


    /// <summary>連接狀態文字</summary>
    [ObservableProperty]
    private string _connectionStatus = "未連接";

    /// <summary>當前連接的裝置名稱</summary>
    [ObservableProperty]
    private string? _connectedDeviceName = null;

    /// <summary>韌體版本</summary>
    [ObservableProperty]
    private string? _firmwareVersion = null;

    /// <summary>是否正在掃描</summary>
    [ObservableProperty]
    private bool _isScanning = false;

    /// <summary>選中的裝置</summary>
    [ObservableProperty]
    private HidDeviceInfo? _selectedDevice;

    /// <summary>VID (Vendor ID)</summary>
    [ObservableProperty]
    private string _vendorId = "0x1234";

    /// <summary>PID (Product ID)</summary>
    [ObservableProperty]
    private string _productId = "0x5678";

    /// <summary>認證命令（可選）</summary>
    [ObservableProperty]
    private string _authCommand = "";

    /// <summary>預期認證回應（可選）</summary>
    [ObservableProperty]
    private string _authResponse = "";

    /// <summary>是否啟用自動連接</summary>
    [ObservableProperty]
    private bool _isAutoConnectEnabled = true;

    /// <summary>是否啟用詳細日誌</summary>
    [ObservableProperty]
    private bool _isLoggingEnabled = false;

    partial void OnIsLoggingEnabledChanged(bool value)
    {
        _usbDeviceManager.SetLoggingEnabled(value);

        // OPT-5: 自動保存到 UserPreferencesService
        if (!_isLoadingFromService)
        {
            _ = _preferencesService.UpdateLoggingEnabledAsync(value, sender: this);
        }
    }

    partial void OnIsAutoConnectEnabledChanged(bool value)
    {
        // OPT-5: 自動保存到 UserPreferencesService
        if (!_isLoadingFromService)
        {
            _ = _preferencesService.UpdateAutoConnectAsync(value, sender: this);
        }
    }

    partial void OnVendorIdChanged(string value)
    {
        // OPT-5: 自動保存到 UserPreferencesService
        if (!_isLoadingFromService)
        {
            _ = _preferencesService.UpdateUsbVendorIdAsync(value, sender: this);
        }
    }

    partial void OnProductIdChanged(string value)
    {
        // OPT-5: 自動保存到 UserPreferencesService
        if (!_isLoadingFromService)
        {
            _ = _preferencesService.UpdateUsbProductIdAsync(value, sender: this);
        }
    }

    /// <summary>可用的 USB HID 裝置列表</summary>
    public ObservableCollection<HidDeviceInfo> AvailableDevices => _usbDeviceManager.AvailableDevices;

    /// <summary>是否已連接</summary>
    public bool IsConnected => _usbDeviceManager.IsConnected;

    /// <summary>當前裝置配置</summary>
    public HidDeviceConfig? CurrentDeviceConfig => _usbDeviceManager.CurrentDeviceConfig;

    public UsbConnectionViewModel(
        UsbDeviceManager usbDeviceManager,
        ILogger logger,
        IServiceProvider serviceProvider,
        ITransportLayer transport,
        IHardwareInitializationService hardwareInitService,
        UserPreferencesService preferencesService)
    {
        _usbDeviceManager = usbDeviceManager;
        _logger = logger;
        _serviceProvider = serviceProvider;
        _transport = transport;
        _hardwareInitService = hardwareInitService;
        _preferencesService = preferencesService;

        // 訂閱連接狀態變更事件
        _usbDeviceManager.ConnectionStateChanged += OnConnectionStateChanged;
        _usbDeviceManager.DeviceConnected += OnDeviceConnected;
        _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;
        _usbDeviceManager.DevicePluggedIn += OnDevicePluggedIn;  // 訂閱裝置插入事件
        _usbDeviceManager.LogMessageReceived += OnLogMessageReceived;

        _logger.Debug("UsbConnectionViewModel 已初始化");

        // OPT-5: 從 UserPreferencesService 載入使用者偏好（VID/PID/AutoConnect/Logging）
        LoadPreferencesFromService();

        // 仍然從 usbconfig.json 載入裝置掃描列表（用於全域監控）
        LoadVidPidFromSystemConfig();

        // 啟動時自動掃描裝置（延遲到 UI 執行緒上執行，避免跨執行緒綁定問題）
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () => await ScanDevicesAsync());
    }

    /// <summary>
    /// 掃描可用的 USB HID 裝置
    /// </summary>
    [RelayCommand]
    private async Task ScanDevicesAsync()
    {
        try
        {
            IsScanning = true;
            ConnectionStatus = "正在掃描 USB 裝置...";

            var devices = await _usbDeviceManager.ScanDevicesAsync();

            ConnectionStatus = $"找到 {devices.Count} 個 USB HID 裝置";
            _logger.Information($"USB 裝置掃描完成，找到 {devices.Count} 個裝置");

            // 如果有裝置且沒有選中，自動選中第一個
            if (devices.Count > 0 && SelectedDevice == null)
            {
                SelectedDevice = devices[0];
            }

            // 掃描完成後啟動全域監控（無論是否找到裝置）
            await TryStartGlobalMonitoringAsync();

            // 延遲一下，看看有沒有觸發 ShowProgressAndAutoDetectAsync
            await Task.Delay(300);

            // 如果 300ms 後還沒有進入自動偵測流程且沒有連接，則視為初始偵測完成
            if (!_isInitialAutoDetectActive && !IsConnected)
            {
                SetInitialDetectionResult(true);
            }
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"掃描失敗: {ex.Message}";
            _logger.Exception("USB 裝置掃描失敗", ex);
            SetInitialDetectionResult(false);
        }
        finally
        {
            IsScanning = false;
        }
    }

    /// <summary>
    /// 連接到選中的 USB 裝置
    /// </summary>
    [RelayCommand]
    private async Task ConnectAsync()
    {
        try
        {
            if (SelectedDevice == null)
            {
                ConnectionStatus = "請先選擇要連接的裝置";
                _logger.Warning("嘗試連接，但未選擇裝置");
                return;
            }

            ConnectionStatus = $"正在連接到 {SelectedDevice.ProductName}...";
            _logger.Information($"嘗試連接到 USB 裝置: {SelectedDevice.ProductName} (VID=0x{SelectedDevice.VendorId:X4}, PID=0x{SelectedDevice.ProductId:X4})");

            // 解析 VID 和 PID（如果使用者手動輸入）
            int vid = ParseHexValue(VendorId, SelectedDevice.VendorId);
            int pid = ParseHexValue(ProductId, SelectedDevice.ProductId);

            // 準備認證參數
            string? authCmd = string.IsNullOrWhiteSpace(AuthCommand) ? null : AuthCommand;
            string? authResp = string.IsNullOrWhiteSpace(AuthResponse) ? null : AuthResponse;

            // 連接裝置（異步，等待舊連接完全關閉）
            bool success = await _usbDeviceManager.ConnectAsync(vid, pid, authCmd, authResp, enableLogging: IsLoggingEnabled);

            if (success)
            {
                ConnectionStatus = $"已連接到 {SelectedDevice.ProductName}";
                _logger.Notice($"成功連接到 USB 裝置: {SelectedDevice.ProductName}");

                // 開始監控裝置插拔
                _usbDeviceManager.StartMonitoring();

                OnPropertyChanged(nameof(IsConnected));
            }
            else
            {
                ConnectionStatus = "連接失敗";
                _logger.Error("USB 裝置連接失敗");
            }
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"連接錯誤: {ex.Message}";
            _logger.Exception("USB 裝置連接時發生錯誤", ex);
        }
    }

    /// <summary>
    /// 斷開 USB 連接
    /// </summary>
    [RelayCommand]
    private async Task DisconnectAsync()
    {
        try
        {
            _usbDeviceManager.StopMonitoring();
            await _usbDeviceManager.DisconnectAsync();

            ConnectionStatus = "已斷開連接";
            _logger.Information("已斷開 USB 連接");

            OnPropertyChanged(nameof(IsConnected));
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"斷開連接錯誤: {ex.Message}";
            _logger.Exception("斷開 USB 連接時發生錯誤", ex);
        }
    }

    /// <summary>
    /// 當選中的裝置變更時，更新 VID 和 PID
    /// </summary>
    partial void OnSelectedDeviceChanged(HidDeviceInfo? value)
    {
        if (value != null)
        {
            VendorId = $"0x{value.VendorId:X4}";
            ProductId = $"0x{value.ProductId:X4}";
            _logger.Debug($"選中裝置: {value.ProductName} (VID={VendorId}, PID={ProductId})");
        }
    }

    /// <summary>
    /// 解析十六進位字串為整數
    /// </summary>
    private int ParseHexValue(string hexString, int defaultValue)
    {
        try
        {
            // 移除 "0x" 前綴
            string cleanHex = hexString.Replace("0x", "").Replace("0X", "").Trim();

            if (int.TryParse(cleanHex, System.Globalization.NumberStyles.HexNumber, null, out int result))
            {
                return result;
            }
        }
        catch
        {
            // 解析失敗，使用預設值
        }

        return defaultValue;
    }

    private void OnConnectionStateChanged(object? sender, HidConnectionState state)
    {
        // 在 UI 執行緒上更新狀態
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            ConnectionStatus = $"連接狀態: {state}";
            OnPropertyChanged(nameof(IsConnected));
        });
    }

    private void OnDeviceConnected(object? sender, string deviceName)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            ConnectedDeviceName = deviceName;
            ConnectionStatus = $"裝置已連接: {deviceName}";
        });

        // 無論裝置名稱為何，都執行自動初始化序列
        // 這確保了 USB 拔掉再插回時也會重新查詢韌體版本
        _ = Task.Run(async () =>
        {
            try
            {
                // 等待背景 HID 讀取完全啟動（重要！）
                // 背景讀取在 UsbDeviceManager.ConnectAsync 的 OnDeviceConnected 回調中啟動
                // 我們需要給它一點時間來初始化
                _logger.Debug("等待背景 HID 讀取啟動...");
                await Task.Delay(500);

                // 步驟 0: 停止可能殘留的硬體擷取（MCU 斷電重連後 capture 可能仍在執行）
                if (deviceName == "Normal" && _transport.IsConnected)
                {
                    try
                    {
                        await _transport.SendCommandAsync("CAP:init:0:95:999999:-1\n", silent: true);
                        await _transport.SendCommandAsync("CAP:init:1:95:999999:-1\n", silent: true);
                        await _transport.SendCommandAsync("CAP:stop:0\n", silent: true);
                        await _transport.SendCommandAsync("CAP:stop:1\n", silent: true);
                        _logger.Debug("已發送 CAP:init + CAP:stop (ch0+ch1) 停止殘留硬體擷取");
                    }
                    catch (Exception ex)
                    {
                        _logger.Debug($"CAP:init/stop 發送失敗（可忽略）: {ex.Message}");
                    }
                }

                // 步驟 1: 查詢韌體版本
                // 注意：僅在 Normal 模式下查詢版本，避免在 Boot 模式（如韌體更新中）發送額外命令干擾流程
                if (deviceName == "Normal")
                {
                    _logger.Information($"裝置已連接 (Name={deviceName})，開始查詢韌體版本...");
                    await QueryFirmwareVersionAsync();
                }
                else
                {
                    _logger.Debug($"裝置模式為 '{deviceName}'，跳過韌體版本查詢");
                }

                // 韌體版本查詢完成後，MainViewModel 會透過 PropertyChanged 事件自動觸發版本比對

                // 步驟 2: 僅對 Normal 模式設備執行硬體初始化序列
                // Boot 模式不需要初始化 GPIO/I2C/PWM
                if (deviceName == "Normal")
                {
                    _logger.Information("開始執行硬體自動初始化序列...");
                    bool initSuccess = await _hardwareInitService.InitializeHardwareAsync();
                    if (initSuccess)
                    {
                        _logger.Information("硬體自動初始化序列完成");
                    }
                    else
                    {
                        _logger.Warning("硬體自動初始化序列部分失敗");
                    }
                }
                else
                {
                    _logger.Debug($"裝置模式為 '{deviceName}'，跳過硬體初始化序列");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"裝置連接後的初始化流程發生錯誤: {ex.Message}");
                _logger.Exception("OnDeviceConnected 初始化流程例外詳情", ex);
            }
        });
    }

    public async Task QueryFirmwareVersionAsync()
    {
        try
        {
            _logger.Information("正在查詢韌體版本...");
            
            // 檢查 Transport 是否已連接
            if (!_transport.IsConnected)
            {
                _logger.Warning("Transport 層未連接，無法查詢韌體版本");
                return;
            }

            // 清空舊的命令回應隊列，確保讀取到的是最新的版本號
            if (_usbDeviceManager.CurrentDevice != null)
            {
                _logger.Debug("清空 HID 報告隊列...");
                _usbDeviceManager.CurrentDevice.ReportParser.ClearAllQueues();
            }
            else
            {
                _logger.Warning("CurrentDevice 為 null，無法清空隊列");
            }

            _logger.Debug("發送 VERSION? 命令...");
            await _transport.SendCommandAsync("VERSION?\n");
            
            // 等待回應，超時時間 2 秒
            _logger.Debug("等待韌體版本回應（超時 2 秒）...");
            using var cts = new CancellationTokenSource(2000);
            string response = await _transport.ReceiveResponseAsync(cts.Token);
            
            _logger.Debug($"收到韌體版本回應: '{response}'");
            
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                FirmwareVersion = response.Trim();
                _logger.Notice($"成功獲取韌體版本: {FirmwareVersion}");
            });
        }
        catch (OperationCanceledException)
        {
            _logger.Warning("查詢韌體版本超時（2 秒無回應）");
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                FirmwareVersion = null;
            });
        }
        catch (Exception ex)
        {
            _logger.Warning($"查詢韌體版本失敗: {ex.Message}");
            _logger.Exception("QueryFirmwareVersionAsync 例外詳情", ex);
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                FirmwareVersion = null;
            });
        }
    }

    private void OnDeviceDisconnected(object? sender, EventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            ConnectedDeviceName = null;
            FirmwareVersion = null;
            ConnectionStatus = "裝置已斷開";
            OnPropertyChanged(nameof(IsConnected));
        });
    }

    private void OnLogMessageReceived(object? sender, string message)
    {
        // 記錄 USB 調試訊息到 ConsoleWindow（不會輸出到 VS Output 視窗）
        _logger.Debug($"[USB] {message}");
    }

    /// <summary>
    /// 處理裝置插入事件（啟動時或重新插入時）
    /// </summary>
    private void OnDevicePluggedIn(object? sender, (int vid, int pid, string? deviceName, string? authCmd, string? authResp, bool useReportHeader) args)
    {
        _logger.Debug($"收到裝置插入事件：VID=0x{args.vid:X4}, PID=0x{args.pid:X4}, Name={args.deviceName ?? "N/A"}, UseReportHeader={args.useReportHeader}");

        // 在 UI 執行緒上顯示進度視窗並執行自動偵測
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            await ShowProgressAndAutoDetectAsync(args.vid, args.pid, args.deviceName, args.authCmd, args.authResp, args.useReportHeader);
        });
    }

    /// <summary>
    /// OPT-5: 從 UserPreferencesService 載入使用者偏好
    /// </summary>
    private async void LoadPreferencesFromService()
    {
        try
        {
            _isLoadingFromService = true;

            var settings = await _preferencesService.GetSettingsAsync();

            // 載入 USB 連接設定
            VendorId = settings.UsbConnection.VendorId;
            ProductId = settings.UsbConnection.ProductId;
            IsAutoConnectEnabled = settings.UsbConnection.AutoConnectEnabled;
            IsLoggingEnabled = settings.UsbConnection.LoggingEnabled;

            _logger.Debug($"已從 UserPreferencesService 載入配置: VID={VendorId}, PID={ProductId}, AutoConnect={IsAutoConnectEnabled}, Logging={IsLoggingEnabled}");
        }
        catch (Exception ex)
        {
            _logger.Warning($"從 UserPreferencesService 載入配置失敗，使用預設值: {ex.Message}");
        }
        finally
        {
            _isLoadingFromService = false;
        }
    }

    /// <summary>
    /// 從 usbconfig.json 載入 VID/PID 和自動連接設定
    /// </summary>
    private void LoadVidPidFromSystemConfig()
    {
        try
        {
            // 從檔案系統或嵌入式資源載入配置
            var sysCfg = SystemConfigLoader.Load();

            // 載入全局設定
            IsAutoConnectEnabled = sysCfg.EnableAutoConnect;
            IsLoggingEnabled = sysCfg.EnableLogging;

            // 如果有 ScanDevices 列表，從第一個裝置載入 UI 顯示資料
            if (sysCfg.ScanDevices != null && sysCfg.ScanDevices.Count > 0)
            {
                var firstDevice = sysCfg.ScanDevices[0];

                // 更新 UI 顯示
                VendorId = $"0x{firstDevice.Vid:X4}";
                ProductId = $"0x{firstDevice.Pid:X4}";

                // 載入認證參數（如果有設定）
                if (!string.IsNullOrWhiteSpace(firstDevice.AuthCommand))
                {
                    AuthCommand = firstDevice.AuthCommand;
                }
                if (!string.IsNullOrWhiteSpace(firstDevice.AuthResponse))
                {
                    AuthResponse = firstDevice.AuthResponse;
                }

                _logger.Debug($"已從 usbconfig.json 載入配置: {sysCfg.ScanDevices.Count} 個裝置, 第一個裝置 VID={VendorId}, PID={ProductId}, AutoConnect={IsAutoConnectEnabled}");
            }
            else
            {
                _logger.Warning("usbconfig.json 中未設定 ScanDevices 列表");
            }
        }
        catch (FileNotFoundException ex)
        {
            _logger.Warning($"usbconfig.json 不存在（檔案系統或嵌入式資源），使用預設值: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.Error($"載入 usbconfig.json 失敗: {ex.Message}");
        }
    }

    /// <summary>
    /// 嘗試啟動全域 USB 監控（使用 usbconfig.json 中的 ScanDevices 列表）
    /// 監控會在背景運行，當偵測到裝置插入時會觸發 DevicePluggedIn 事件
    /// </summary>
    private async Task TryStartGlobalMonitoringAsync()
    {
        // 檢查是否啟用自動連接
        if (!IsAutoConnectEnabled)
        {
            _logger.Debug("自動連接已停用，跳過全域監控");
            return;
        }

        try
        {
            // 等待一小段時間，確保掃描完全完成
            await Task.Delay(500);

            // 從檔案系統或嵌入式資源載入配置
            var config = SystemConfigLoader.Load();
            if (config.ScanDevices == null || config.ScanDevices.Count == 0)
            {
                _logger.Warning("usbconfig.json 中未設定 ScanDevices 列表，跳過全域監控");
                return;
            }

            // 啟動全域監控（會在偵測到裝置時觸發 DevicePluggedIn 事件）
            _usbDeviceManager.StartGlobalMonitoring(config.ScanDevices, autoConnect: true);

            _logger.Debug($"全域 USB 監控已啟動，監控 {config.ScanDevices.Count} 個裝置，等待裝置插入事件...");
        }
        catch (FileNotFoundException ex)
        {
            _logger.Warning($"usbconfig.json 不存在（檔案系統或嵌入式資源），跳過全域監控: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.Error($"啟動全域監控時發生錯誤: {ex.Message}");
        }
    }

    /// <summary>
    /// 顯示進度視窗並執行 USB 自動偵測（5 秒超時）
    /// </summary>
    private async Task ShowProgressAndAutoDetectAsync(int vid, int pid, string? deviceName, string? authCmd, string? authResp, bool useReportHeader = true)
    {
        _isInitialAutoDetectActive = true;
        ProgressWindow? progressWindow = null;
        CancellationTokenSource? cts = null;
        bool deviceDetected = false;

        try
        {
            // 建立進度視窗
            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
            progressWindow.Owner = System.Windows.Application.Current.MainWindow;

            // 設定為超時模式（5 秒超時，用於 USB 自動偵測）
            progressWindow.ViewModel.SetTimeoutMode(5);

            // 訂閱連接成功事件
            EventHandler<string>? deviceConnectedHandler = null;
            deviceConnectedHandler = (s, deviceName) =>
            {
                deviceDetected = true;
                _usbDeviceManager.DeviceConnected -= deviceConnectedHandler;
            };
            _usbDeviceManager.DeviceConnected += deviceConnectedHandler;

            // 顯示進度視窗（非 modal，允許背景執行）
            progressWindow.Show();

            _logger.Debug($"開始 USB 自動偵測：VID=0x{vid:X4}, PID=0x{pid:X4}, UseReportHeader={useReportHeader}，超時時間: 5 秒");

            // 嘗試連接到裝置（在背景執行緒上，故意不等待以避免阻塞 UI）
            _ = Task.Run(async () =>
            {
                bool success = await _usbDeviceManager.ConnectAsync(vid, pid, authCmd, authResp, useReportHeader, deviceName, enableLogging: IsLoggingEnabled);
                if (success)
                {
                    _logger.Debug($"USB 裝置連接成功：VID=0x{vid:X4}, PID=0x{pid:X4}");
                    // 開始裝置級別的監控（偵測拔除）
                    _usbDeviceManager.StartMonitoring();
                }
                else
                {
                    _logger.Warning($"USB 裝置連接失敗：VID=0x{vid:X4}, PID=0x{pid:X4}");
                }
            });

            // 建立 CancellationTokenSource 用於超時控制
            cts = new CancellationTokenSource();

            // 執行 5 秒倒數計時
            for (int i = 5; i > 0; i--)
            {
                progressWindow.ViewModel.UpdateRemainingSeconds(i);

                // 檢查是否已連接
                if (IsConnected || deviceDetected)
                {
                    _logger.Notice($"USB 裝置已連接：VID=0x{vid:X4}, PID=0x{pid:X4}");
                    progressWindow.ViewModel.UpdateMessage("USB 裝置已連接！");
                    await Task.Delay(500);  // 顯示成功訊息 0.5 秒
                    progressWindow.Close();
                    return;
                }

                // 等待 1 秒（每 100ms 檢查一次連接狀態）
                for (int j = 0; j < 10; j++)
                {
                    await Task.Delay(100, cts.Token);

                    // 再次檢查連接狀態
                    if (IsConnected || deviceDetected)
                    {
                        _logger.Notice($"USB 裝置已連接：VID=0x{vid:X4}, PID=0x{pid:X4}");
                        progressWindow.ViewModel.UpdateMessage("USB 裝置已連接！");
                        await Task.Delay(500);  // 顯示成功訊息 0.5 秒
                        progressWindow.Close();
                        return;
                    }
                }
            }

            // 5 秒後仍未偵測到裝置
            _logger.Warning($"USB 自動偵測超時：未偵測到裝置 (VID=0x{vid:X4}, PID=0x{pid:X4})");
            progressWindow.ViewModel.UpdateMessage("Device not found");
            progressWindow.ViewModel.UpdateRemainingSeconds(0);

            // 顯示錯誤訊息 1 秒
            await Task.Delay(1000);

            // 關閉進度視窗
            progressWindow.Close();

            // 在 UI 上顯示通知
            ConnectionStatus = "未偵測到 USB 裝置 (已超時 5 秒)";

            // 取消訂閱事件
            _usbDeviceManager.DeviceConnected -= deviceConnectedHandler;
        }
        catch (TaskCanceledException)
        {
            _logger.Debug("USB 自動偵測已取消");
        }
        catch (Exception ex)
        {
            _logger.Error($"USB 自動偵測時發生錯誤：{ex.Message}");
            ConnectionStatus = $"自動偵測錯誤: {ex.Message}";
        }
        finally
        {
            cts?.Dispose();

            // 確保進度視窗已關閉
            if (progressWindow != null && progressWindow.IsLoaded)
            {
                progressWindow.Close();
            }

            // 標記初始偵測完成
            SetInitialDetectionResult(true);
            _isInitialAutoDetectActive = false;
        }
    }

    /// <summary>
    /// 從 usbconfig.json 載入系統配置
    /// </summary>
    [RelayCommand]
    private void LoadSystemConfig()
    {
        try
        {
            // 從檔案系統或嵌入式資源載入配置
            var sysCfg = SystemConfigLoader.Load();
            VendorId = $"0x{sysCfg.Vid:X4}";
            ProductId = $"0x{sysCfg.Pid:X4}";
            IsAutoConnectEnabled = sysCfg.EnableAutoConnect;
            IsLoggingEnabled = sysCfg.EnableLogging;

            if (!string.IsNullOrWhiteSpace(sysCfg.AuthCommand))
                AuthCommand = sysCfg.AuthCommand;
            if (!string.IsNullOrWhiteSpace(sysCfg.AuthResponse))
                AuthResponse = sysCfg.AuthResponse;

            ConnectionStatus = "已載入 usbconfig.json 配置";
            _logger.Debug($"已從 usbconfig.json 載入配置: VID={VendorId}, PID={ProductId}");
        }
        catch (FileNotFoundException ex)
        {
            ConnectionStatus = "usbconfig.json 不存在（檔案系統或嵌入式資源）";
            _logger.Warning($"usbconfig.json 不存在: {ex.Message}");
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"載入配置失敗: {ex.Message}";
            _logger.Exception("載入 usbconfig.json 失敗", ex);
        }
    }

    /// <summary>
    /// 儲存當前配置到 usbconfig.json
    /// </summary>
    [RelayCommand]
    private void SaveSystemConfig()
    {
        try
        {
            // 解析 VID/PID
            int vid = ParseHexValue(VendorId, 0);
            int pid = ParseHexValue(ProductId, 0);

            if (vid == 0 || pid == 0)
            {
                ConnectionStatus = "無效的 VID/PID，無法儲存";
                _logger.Warning($"無效的 VID/PID: VID={VendorId}, PID={ProductId}");
                return;
            }

            var sysCfg = new SystemConfig
            {
                Vid = vid,
                Pid = pid,
                EnableAutoConnect = IsAutoConnectEnabled,
                EnableLogging = IsLoggingEnabled,
                AuthCommand = string.IsNullOrWhiteSpace(AuthCommand) ? null : AuthCommand,
                AuthResponse = string.IsNullOrWhiteSpace(AuthResponse) ? null : AuthResponse
            };

            SystemConfigLoader.Save(sysCfg);

            ConnectionStatus = "已儲存到 usbconfig.json";
            _logger.Information($"已儲存配置到 usbconfig.json: VID={VendorId}, PID={ProductId}");
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"儲存配置失敗: {ex.Message}";
            _logger.Exception("儲存 usbconfig.json 失敗", ex);
        }
    }
}
