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

        /// <summary>
        /// 是否已連接到 USB 裝置（已認證）
        /// </summary>
        public bool IsConnected => _currentDevice?.IsConnected ?? false;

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
                _logger.Information("開始掃描 USB HID 裝置...");
                var devices = await HidDeviceInstance.ScanDevicesAsync();

                // 更新可用裝置列表（在 UI 執行緒上）
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    AvailableDevices.Clear();
                    foreach (var device in devices)
                    {
                        AvailableDevices.Add(device);
                    }
                });

                _logger.Information($"掃描完成，找到 {devices.Count} 個 HID 裝置");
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
        /// <returns>是否成功連接</returns>
        public bool Connect(int vid, int pid, string? authCommand = null, string? authResponse = null)
        {
            ThrowIfDisposed();

            try
            {
                // 如果已有裝置連接，先斷開
                if (_currentDevice != null)
                {
                    _logger.Warning("已有裝置連接，先斷開現有連接");
                    Disconnect();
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
                    OnDeviceConnected = async () =>
                    {
                        _logger.Information($"USB 裝置已連接並認證：VID=0x{vid:X4}, PID=0x{pid:X4}");
                        DeviceConnected?.Invoke(this, $"VID:0x{vid:X4} PID:0x{pid:X4}");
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
                    Disconnect();  // 清理資源
                    return false;
                }

                _logger.Information("USB 裝置連接成功，等待認證...");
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
        public void Disconnect()
        {
            if (_currentDevice != null)
            {
                // 取消訂閱事件
                _currentDevice.ConnectionStateChanged -= OnDeviceConnectionStateChanged;
                _currentDevice.AuthenticationFailed -= OnDeviceAuthenticationFailed;
                _currentDevice.LogMessageReceived -= OnDeviceLogMessageReceived;

                // 斷開連接並釋放資源
                _currentDevice.Disconnect();
                _currentDevice.Dispose();
                _currentDevice = null;

                _logger.Information("USB 裝置已斷開");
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
            // 轉發日誌訊息
            LogMessageReceived?.Invoke(this, message);
            _logger.Debug($"[USB] {message}");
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

            Disconnect();
            _disposed = true;
        }
    }
}
