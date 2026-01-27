using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB 裝置管理器單例服務
    /// 管理全域的 USB HID 裝置連接、監控和狀態
    /// </summary>
    public class UsbDeviceManager : IDisposable
    {
        private HidDeviceInstance? _currentDevice;
        private readonly ILogger _logger;
        private bool _disposed;
        private System.Threading.Timer? _globalMonitorTimer;
        private List<Models.UsbDeviceInfo> _monitorDevices = new List<Models.UsbDeviceInfo>();
        private bool _isGlobalMonitoring = false;
        private Dictionary<(int vid, int pid), bool> _lastDeviceStates = new Dictionary<(int vid, int pid), bool>();

        /// <summary>
        /// 是否已連接到 USB 裝置（已認證）
        /// </summary>
        public bool IsConnected => _currentDevice?.IsConnected ?? false;

        /// <summary>
        /// 當前連接的裝置名稱
        /// </summary>
        public string? ConnectedDeviceName { get; private set; }

        /// <summary>
        /// 當前連接狀態
        /// </summary>
        public HidConnectionState ConnectionState => _currentDevice?.ConnectionState ?? HidConnectionState.Disconnected;

        /// <summary>
        /// 當前裝置的配置
        /// </summary>
        public HidDeviceConfig? CurrentDeviceConfig => _currentDevice?.Config;

        /// <summary>
        /// 當前 HID 裝置實例（供 UsbHidService 使用）
        /// </summary>
        public HidDeviceInstance? CurrentDevice => _currentDevice;

        /// <summary>
        /// 可用的 HID 裝置列表（用於 UI 綁定）
        /// </summary>
        public ObservableCollection<HidDeviceInfo> AvailableDevices { get; } = new ObservableCollection<HidDeviceInfo>();

        /// <summary>
        /// 連接狀態變更事件
        /// </summary>
        public event EventHandler<HidConnectionState>? ConnectionStateChanged;

        /// <summary>
        /// 裝置已連接事件（攜帶裝置名稱）
        /// </summary>
        public event EventHandler<string>? DeviceConnected;

        /// <summary>
        /// 裝置已斷開事件
        /// </summary>
        public event EventHandler? DeviceDisconnected;

        /// <summary>
        /// 裝置已插入事件（用於觸發自動偵測流程）
        /// </summary>
        public event EventHandler<(int vid, int pid, string? deviceName, string? authCmd, string? authResp, bool useReportHeader)>? DevicePluggedIn;

        /// <summary>
        /// 日誌訊息接收事件
        /// </summary>
        public event EventHandler<string>? LogMessageReceived;

        public UsbDeviceManager(ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 掃描可用的 USB HID 裝置
        /// </summary>
        /// <returns>找到的裝置列表</returns>
        public async Task<System.Collections.Generic.List<HidDeviceInfo>> ScanDevicesAsync()
        {
            try
            {
                // 嘗試從 usbconfig.json 讀取掃描過濾列表
                List<(int vid, int pid)>? filterDevices = null;
                try
                {
                    string configPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "usbconfig.json");
                    if (System.IO.File.Exists(configPath))
                    {
                        var config = Models.SystemConfigLoader.Load();
                        if (config.ScanDevices != null && config.ScanDevices.Count > 0)
                        {
                            filterDevices = config.ScanDevices
                                .Select(d => (d.Vid, d.Pid))
                                .ToList();

                            _logger.Debug($"已載入掃描過濾列表，包含 {filterDevices.Count} 個裝置：");
                            foreach (var device in config.ScanDevices)
                            {
                                _logger.Debug($"  - VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4} ({device.Description ?? "無描述"})");
                            }
                        }
                        else
                        {
                            _logger.Information("未設定掃描過濾列表，將掃描所有 HID 裝置");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.Warning($"讀取掃描過濾列表失敗，將掃描所有 HID 裝置：{ex.Message}");
                }

                _logger.Debug("開始掃描 USB HID 裝置...");
                var devices = await HidDeviceInstance.ScanDevicesAsync(filterDevices);

                // 更新可用裝置列表（在 UI 執行緒上）
                // OPT-4: 檢查 Application.Current 是否可用，避免啟動階段的 STA 執行緒錯誤
                if (System.Windows.Application.Current != null)
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        AvailableDevices.Clear();
                        foreach (var device in devices)
                        {
                            AvailableDevices.Add(device);
                        }
                    });
                }
                else
                {
                    // 如果 Application 尚未就緒，直接在當前執行緒更新（啟動階段）
                    AvailableDevices.Clear();
                    foreach (var device in devices)
                    {
                        AvailableDevices.Add(device);
                    }
                }

                _logger.Debug($"掃描完成，找到 {devices.Count} 個 HID 裝置");
                return devices;
            }
            catch (Exception ex)
            {
                _logger.Error($"掃描 USB 裝置時發生錯誤：{ex.Message}");
                return new System.Collections.Generic.List<HidDeviceInfo>();
            }
        }

        /// <summary>
        /// 連接到 USB 裝置
        /// </summary>
        /// <param name="vid">Vendor ID</param>
        /// <param name="pid">Product ID</param>
        /// <param name="authCommand">認證命令（可選）</param>
        /// <param name="authResponse">預期認證回應（可選）</param>
        /// <param name="useReportHeader">是否使用 HID 報告標頭（預設：true）</param>
        /// <param name="deviceName">裝置名稱（可選，用於顯示）</param>
        /// <param name="enableLogging">是否啟用詳細日誌（預設：false）</param>
        /// <returns>是否成功連接</returns>
        public async Task<bool> ConnectAsync(int vid, int pid, string? authCommand = null, string? authResponse = null, bool useReportHeader = true, string? deviceName = null, bool enableLogging = false)
        {
            ThrowIfDisposed();

            try
            {
                // 如果已有裝置連接，先斷開（等待完成以確保舊的背景讀取迴圈已停止）
                if (_currentDevice != null)
                {
                    _logger.Warning("已有裝置連接，先斷開現有連接");
                    await DisconnectAsync();
                }

                // 建立裝置配置
                var config = new HidDeviceConfig
                {
                    VendorId = vid,
                    ProductId = pid,
                    AuthenticationCommand = authCommand,
                    ExpectedAuthResponse = authResponse,
                    AuthenticationTimeout = 1000,
                    ReadTimeout = 100,
                    MonitorInterval = 500,
                    ReportSize = 64,
                    EnableBackgroundReading = false,  // 預設不啟用背景讀取
                    UseReportHeader = useReportHeader,  // 設置報告格式
                    EnableLogging = enableLogging, // 設置日誌開關
                    OnDeviceConnected = async () =>
                    {
                        _logger.Debug($"USB 裝置已連接並認證：VID=0x{vid:X4}, PID=0x{pid:X4}");

                        // 啟動背景 HID 報告讀取（用於 parser 自動解析）
                        _currentDevice?.StartBackgroundReading();
                        _logger.Debug("背景 HID 報告讀取已啟動");

                        // 如果有提供設備名稱則使用，否則使用 VID/PID
                        string displayName = !string.IsNullOrWhiteSpace(deviceName)
                            ? deviceName
                            : $"VID:0x{vid:X4} PID:0x{pid:X4}";
                        
                        ConnectedDeviceName = displayName;
                        DeviceConnected?.Invoke(this, displayName);
                    },
                    OnDeviceRemoved = async () =>
                    {
                        _logger.Warning("USB 裝置已物理移除");
                        DeviceDisconnected?.Invoke(this, EventArgs.Empty);
                    }
                };

                // 建立裝置實例
                _currentDevice = new HidDeviceInstance(config);

                // 訂閱事件
                _currentDevice.ConnectionStateChanged += OnDeviceConnectionStateChanged;
                _currentDevice.AuthenticationFailed += OnDeviceAuthenticationFailed;
                _currentDevice.LogMessageReceived += OnDeviceLogMessageReceived;

                // 嘗試連接
                bool success = _currentDevice.Connect();

                if (!success)
                {
                    _logger.Error("USB 裝置連接失敗");
                    await DisconnectAsync();  // 清理資源
                    return false;
                }

                _logger.Debug("USB 裝置連接成功，等待認證...");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error($"連接 USB 裝置時發生錯誤：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 斷開與 USB 裝置的連接
        /// </summary>
        public async Task DisconnectAsync()
        {
            // 使用局部變數快照避免多執行緒競爭條件
            var device = _currentDevice;
            if (device != null)
            {
                // 停止背景讀取（等待完成以確保迴圈完全停止）
                await device.StopBackgroundReadingAsync().ConfigureAwait(false);

                // 取消訂閱事件
                device.ConnectionStateChanged -= OnDeviceConnectionStateChanged;
                device.AuthenticationFailed -= OnDeviceAuthenticationFailed;
                device.LogMessageReceived -= OnDeviceLogMessageReceived;

                // 斷開連接並釋放資源
                device.Disconnect();
                device.Dispose();
                _currentDevice = null;
                ConnectedDeviceName = null;

                _logger.Information("USB 裝置已斷開");
            }
        }

        /// <summary>
        /// 同步斷開連接（用於 Dispose）
        /// 使用超時機制避免無限等待
        /// </summary>
        private void DisconnectSync()
        {
            // 使用局部變數快照避免多執行緒競爭條件
            var device = _currentDevice;
            if (device != null)
            {
                try
                {
                    // 使用 Task.Run 和超時來避免死鎖
                    var disconnectTask = Task.Run(async () => await DisconnectAsync());
                    if (!disconnectTask.Wait(TimeSpan.FromSeconds(5)))
                    {
                        _logger.Warning("警告：斷開連接超時（5秒），強制繼續清理");

                        // 超時後強制清理（再次獲取快照）
                        device = _currentDevice;
                        if (device != null)
                        {
                            device.ConnectionStateChanged -= OnDeviceConnectionStateChanged;
                            device.AuthenticationFailed -= OnDeviceAuthenticationFailed;
                            device.LogMessageReceived -= OnDeviceLogMessageReceived;
                            device.Disconnect();
                            device.Dispose();
                            _currentDevice = null;
                        }
                    }
                }
                catch (AggregateException ex)
                {
                    // 忽略取消異常
                    if (ex.InnerException is not OperationCanceledException)
                    {
                        _logger.Error($"斷開連接時發生錯誤：{ex.InnerException?.Message ?? ex.Message}");
                    }

                    // 確保清理（再次獲取快照）
                    device = _currentDevice;
                    if (device != null)
                    {
                        device.ConnectionStateChanged -= OnDeviceConnectionStateChanged;
                        device.AuthenticationFailed -= OnDeviceAuthenticationFailed;
                        device.LogMessageReceived -= OnDeviceLogMessageReceived;
                        device.Disconnect();
                        device.Dispose();
                        _currentDevice = null;
                    }
                }
            }
        }

        /// <summary>
        /// 開始監控裝置插拔
        /// </summary>
        public void StartMonitoring()
        {
            ThrowIfDisposed();

            if (_currentDevice != null)
            {
                _currentDevice.StartMonitoring();
                _logger.Information("USB 裝置監控已開始");
            }
            else
            {
                _logger.Warning("無法開始監控：尚未連接裝置");
            }
        }

        /// <summary>
        /// 停止監控裝置插拔
        /// </summary>
        public void StopMonitoring()
        {
            if (_currentDevice != null)
            {
                _currentDevice.StopMonitoring();
                _logger.Information("USB 裝置監控已停止");
            }
        }

        /// <summary>
        /// 檢查指定的 USB 裝置是否可用
        /// </summary>
        public bool CheckDeviceAvailable(int vid, int pid)
        {
            ThrowIfDisposed();

            try
            {
                var deviceList = HidSharp.DeviceList.Local;
                var device = deviceList.GetHidDevices(vid, pid).FirstOrDefault();
                return device != null;
            }
            catch
            {
                return false;
            }
        }

        private void OnDeviceConnectionStateChanged(object? sender, HidConnectionState state)
        {
            _logger.Information($"USB 連接狀態變更：{state}");
            ConnectionStateChanged?.Invoke(this, state);
        }

        private void OnDeviceAuthenticationFailed(object? sender, string message)
        {
            _logger.Warning($"USB 裝置認證失敗：{message}");
        }

        private void OnDeviceLogMessageReceived(object? sender, string message)
        {
            // 轉發日誌訊息到 ViewModel（由 ViewModel 負責記錄，避免重複）
            LogMessageReceived?.Invoke(this, message);
        }

        /// <summary>
        /// 設定當前及未來連接的裝置是否啟用詳細日誌
        /// </summary>
        public void SetLoggingEnabled(bool enabled)
        {
            if (_currentDevice != null)
            {
                _currentDevice.Config.EnableLogging = enabled;
                _logger.Information($"已更新 HID 日誌設定: {enabled}");
            }
        }

        /// <summary>
        /// 啟動全域 USB 監控（無論是否已連接）
        /// 監控多個設備，找到任何一個時自動連接
        /// </summary>
        /// <param name="devices">要監控的裝置列表</param>
        /// <param name="autoConnect">檢測到裝置時是否自動連接</param>
        public void StartGlobalMonitoring(List<Models.UsbDeviceInfo> devices, bool autoConnect = true)
        {
            ThrowIfDisposed();

            if (devices == null || devices.Count == 0)
            {
                _logger.Warning("監控裝置列表為空，無法啟動全域監控");
                return;
            }

            _monitorDevices = devices;
            _isGlobalMonitoring = autoConnect;

            // 初始化所有裝置的狀態
            _lastDeviceStates.Clear();
            Models.UsbDeviceInfo? availableDevice = null;

            foreach (var device in _monitorDevices)
            {
                bool isAvailable = CheckDeviceAvailable(device.Vid, device.Pid);
                _lastDeviceStates[(device.Vid, device.Pid)] = isAvailable;

                // 記錄第一個可用的裝置
                if (isAvailable && availableDevice == null)
                {
                    availableDevice = device;
                }
            }

            // 停止現有的全域監控定時器
            _globalMonitorTimer?.Dispose();

            // 建立新的全域監控定時器（每 500ms 檢查一次）
            _globalMonitorTimer = new System.Threading.Timer(GlobalMonitorCallback, null, 0, 500);

            _logger.Debug($"全域 USB 監控已啟動，監控 {devices.Count} 個裝置，AutoConnect={autoConnect}");
            foreach (var device in devices)
            {
                _logger.Debug($"  - VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4} ({device.Description ?? "無描述"})");
            }

            // 如果有裝置已經可用且啟用自動連接，觸發插入事件（讓 ViewModel 顯示進度視窗）
            if (availableDevice != null && autoConnect && !IsConnected)
            {
                _logger.Debug($"裝置已存在，觸發插入事件以啟動自動偵測流程：VID=0x{availableDevice.Vid:X4}, PID=0x{availableDevice.Pid:X4}");

                // 觸發裝置插入事件，讓 ViewModel 顯示進度視窗並執行自動偵測
                // 使用 Task.Run 確保不阻塞當前執行緒
                var deviceToConnect = availableDevice;
                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        DevicePluggedIn?.Invoke(this, (deviceToConnect.Vid, deviceToConnect.Pid, deviceToConnect.Name, deviceToConnect.AuthCommand, deviceToConnect.AuthResponse, deviceToConnect.UseReportHeader));
                    }
                    catch (Exception ex)
                    {
                        _logger.Debug($"觸發裝置插入事件時發生錯誤（可能因程式關閉）：{ex.Message}");
                    }
                });
            }
        }

        /// <summary>
        /// 停止全域 USB 監控
        /// </summary>
        public void StopGlobalMonitoring()
        {
            _globalMonitorTimer?.Dispose();
            _globalMonitorTimer = null;
            _isGlobalMonitoring = false;
            _logger.Information("全域 USB 監控已停止");
        }

        /// <summary>
        /// 全域監控回調函數
        /// 遍歷所有監控的裝置，檢查可用性變化
        /// </summary>
        private void GlobalMonitorCallback(object? state)
        {
            try
            {
                foreach (var device in _monitorDevices)
                {
                    var key = (device.Vid, device.Pid);
                    bool isCurrentlyAvailable = CheckDeviceAvailable(device.Vid, device.Pid);
                    bool wasAvailable = _lastDeviceStates.ContainsKey(key) ? _lastDeviceStates[key] : false;

                    // 檢查裝置狀態是否改變
                    if (isCurrentlyAvailable != wasAvailable)
                    {
                        _lastDeviceStates[key] = isCurrentlyAvailable;

                        if (isCurrentlyAvailable)
                        {
                            _logger.Information($"檢測到 USB 裝置插入：VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4} ({device.Description ?? "無描述"})");

                            // 如果啟用自動連接且目前未連接，觸發插入事件
                            if (_isGlobalMonitoring && !IsConnected)
                            {
                                _logger.Information("觸發裝置插入事件，準備啟動自動偵測流程...");

                                // 觸發裝置插入事件，讓 ViewModel 顯示進度視窗
                                DevicePluggedIn?.Invoke(this, (device.Vid, device.Pid, device.Name, device.AuthCommand, device.AuthResponse, device.UseReportHeader));

                                // 找到第一個可用的裝置後就停止檢查其他裝置
                                break;
                            }
                        }
                        else
                        {
                            _logger.Warning($"檢測到 USB 裝置拔除：VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4} ({device.Description ?? "無描述"})");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"全域監控時發生錯誤：{ex.Message}");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(UsbDeviceManager));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            StopGlobalMonitoring();
            // 使用同步版本避免死鎖
            DisconnectSync();
            _disposed = true;
        }
    }
}
