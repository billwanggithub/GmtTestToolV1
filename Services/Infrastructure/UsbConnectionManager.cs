using System;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB 連接生命週期管理器
    /// 負責管理單一 USB 裝置的連接、斷開和狀態管理
    /// </summary>
    public class UsbConnectionManager : IDisposable
    {
        private readonly ILogger _logger;
        private HidDeviceInstanceSimplified? _currentDevice;
        private bool _disposed;

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _currentDevice?.IsConnected ?? false;

        /// <summary>
        /// 當前連接的裝置名稱
        /// </summary>
        public string? ConnectedDeviceName { get; private set; }

        /// <summary>
        /// 連接狀態
        /// </summary>
        public HidConnectionState ConnectionState => _currentDevice?.ConnectionState ?? HidConnectionState.Disconnected;

        /// <summary>
        /// 當前裝置配置
        /// </summary>
        public HidDeviceConfig? CurrentDeviceConfig => _currentDevice?.Config;

        /// <summary>
        /// 當前裝置實例
        /// </summary>
        public HidDeviceInstanceSimplified? CurrentDevice => _currentDevice;

        /// <summary>
        /// 連接狀態變更事件
        /// </summary>
        public event EventHandler<HidConnectionState>? ConnectionStateChanged;

        /// <summary>
        /// 裝置已連接事件
        /// </summary>
        public event EventHandler<string>? DeviceConnected;

        /// <summary>
        /// 裝置已斷開事件
        /// </summary>
        public event EventHandler? DeviceDisconnected;

        public UsbConnectionManager(ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 連接到 USB 裝置
        /// </summary>
        public async Task<bool> ConnectAsync(
            int vid,
            int pid,
            string? authCommand = null,
            string? authResponse = null,
            bool useReportHeader = true,
            string? deviceName = null,
            bool enableLogging = false)
        {
            ThrowIfDisposed();

            // 如果已有裝置，先斷開
            if (_currentDevice != null)
            {
                _logger.Warning("[UsbConnectionManager] 已有裝置連接，先斷開");
                await DisconnectAsync();
            }

            try
            {
                // 建立配置
                var config = new HidDeviceConfig
                {
                    VendorId = vid,
                    ProductId = pid,
                    AuthenticationCommand = authCommand,
                    ExpectedAuthResponse = authResponse,
                    AuthenticationTimeout = 1000,
                    ReadTimeout = 100,
                    ReportSize = 64,
                    EnableBackgroundReading = false, // 預設不啟用
                    UseReportHeader = useReportHeader,
                    EnableLogging = enableLogging,
                    OnDeviceConnected = async () =>
                    {
                        _logger.Debug($"[UsbConnectionManager] 裝置已連接：VID=0x{vid:X4}, PID=0x{pid:X4}");

                        // 啟動背景讀取
                        _currentDevice?.StartBackgroundReading();

                        string displayName = !string.IsNullOrWhiteSpace(deviceName)
                            ? deviceName
                            : $"VID:0x{vid:X4} PID:0x{pid:X4}";

                        ConnectedDeviceName = displayName;
                        DeviceConnected?.Invoke(this, displayName);
                    },
                    OnDeviceRemoved = async () =>
                    {
                        _logger.Warning("[UsbConnectionManager] 裝置已物理移除");
                        DeviceDisconnected?.Invoke(this, EventArgs.Empty);
                    }
                };

                // 建立裝置實例
                _currentDevice = new HidDeviceInstanceSimplified(config, _logger);

                // 訂閱事件
                _currentDevice.ConnectionStateChanged += OnDeviceConnectionStateChanged;
                _currentDevice.AuthenticationFailed += OnDeviceAuthenticationFailed;

                // 嘗試連接
                bool success = await _currentDevice.ConnectAsync();

                if (!success)
                {
                    _logger.Error("[UsbConnectionManager] 連接失敗");
                    await DisconnectAsync();
                    return false;
                }

                _logger.Information($"[UsbConnectionManager] 連接成功：{deviceName ?? $"VID=0x{vid:X4}, PID=0x{pid:X4}"}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error($"[UsbConnectionManager] 連接時發生錯誤：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 斷開連接
        /// </summary>
        public async Task DisconnectAsync()
        {
            var device = _currentDevice;
            if (device != null)
            {
                // 取消訂閱事件
                device.ConnectionStateChanged -= OnDeviceConnectionStateChanged;
                device.AuthenticationFailed -= OnDeviceAuthenticationFailed;

                // 斷開並釋放
                await device.DisconnectAsync();
                device.Dispose();

                _currentDevice = null;
                ConnectedDeviceName = null;

                _logger.Information("[UsbConnectionManager] 裝置已斷開");
            }
        }

        /// <summary>
        /// 設定日誌啟用狀態
        /// </summary>
        public void SetLoggingEnabled(bool enabled)
        {
            if (_currentDevice != null)
            {
                _currentDevice.Config.EnableLogging = enabled;
                _logger.Information($"[UsbConnectionManager] HID 日誌設定: {enabled}");
            }
        }

        private void OnDeviceConnectionStateChanged(object? sender, HidConnectionState state)
        {
            _logger.Information($"[UsbConnectionManager] 連接狀態變更：{state}");
            ConnectionStateChanged?.Invoke(this, state);
        }

        private void OnDeviceAuthenticationFailed(object? sender, string message)
        {
            _logger.Warning($"[UsbConnectionManager] 認證失敗：{message}");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(UsbConnectionManager));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            // 同步斷開
            try
            {
                var disconnectTask = DisconnectAsync();
                if (!disconnectTask.Wait(TimeSpan.FromSeconds(5)))
                {
                    _logger.Warning("[UsbConnectionManager] 斷開超時（5秒）");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[UsbConnectionManager] Dispose 時發生錯誤：{ex.Message}");
            }

            _disposed = true;
        }
    }
}
