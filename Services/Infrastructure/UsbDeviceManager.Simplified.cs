using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 簡化的 USB 裝置管理器
    /// 作為輕量級協調器，委託具體功能給專門的服務
    /// </summary>
    public class UsbDeviceManagerSimplified : IDisposable
    {
        private readonly ILogger _logger;
        private readonly UsbConnectionManager _connectionManager;
        private readonly UsbDeviceMonitor _monitor;
        private bool _disposed;
        private bool _isGlobalMonitoring;

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _connectionManager.IsConnected;

        /// <summary>
        /// 當前連接的裝置名稱
        /// </summary>
        public string? ConnectedDeviceName => _connectionManager.ConnectedDeviceName;

        /// <summary>
        /// 當前連接狀態
        /// </summary>
        public HidConnectionState ConnectionState => _connectionManager.ConnectionState;

        /// <summary>
        /// 當前裝置配置
        /// </summary>
        public HidDeviceConfig? CurrentDeviceConfig => _connectionManager.CurrentDeviceConfig;

        /// <summary>
        /// 當前裝置實例
        /// </summary>
        public HidDeviceInstanceSimplified? CurrentDevice => _connectionManager.CurrentDevice;

        /// <summary>
        /// 可用裝置列表
        /// </summary>
        public ObservableCollection<HidDeviceInfo> AvailableDevices { get; } = new();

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

        /// <summary>
        /// 裝置插入事件（用於自動偵測）
        /// </summary>
        public event EventHandler<(int vid, int pid, string? deviceName, string? authCmd, string? authResp, bool useReportHeader)>? DevicePluggedIn;

        /// <summary>
        /// 日誌訊息接收事件
        /// </summary>
#pragma warning disable CS0067 // Event is never used - reserved for future functionality
        public event EventHandler<string>? LogMessageReceived;
#pragma warning restore CS0067

        public UsbDeviceManagerSimplified(ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _connectionManager = new UsbConnectionManager(logger);
            _monitor = new UsbDeviceMonitor(logger);

            // 訂閱連接管理器事件
            _connectionManager.ConnectionStateChanged += (s, state) => ConnectionStateChanged?.Invoke(this, state);
            _connectionManager.DeviceConnected += (s, name) => DeviceConnected?.Invoke(this, name);
            _connectionManager.DeviceDisconnected += (s, e) => DeviceDisconnected?.Invoke(this, e);

            // 訂閱監控器事件
            _monitor.DevicePluggedIn += OnMonitorDevicePluggedIn;
        }

        /// <summary>
        /// 掃描可用裝置
        /// </summary>
        public async Task<List<HidDeviceInfo>> ScanDevicesAsync()
        {
            try
            {
                // 讀取掃描過濾列表
                List<(int vid, int pid)>? filterDevices = null;
                try
                {
                    var config = SystemConfigLoader.Load();
                    if (config.ScanDevices != null && config.ScanDevices.Count > 0)
                    {
                        filterDevices = config.ScanDevices.Select(d => (d.Vid, d.Pid)).ToList();
                        _logger.Debug($"[UsbDeviceManager] 已載入掃描過濾列表，包含 {filterDevices.Count} 個裝置");
                    }
                }
                catch (Exception ex)
                {
                    _logger.Warning($"[UsbDeviceManager] 讀取掃描過濾列表失敗：{ex.Message}");
                }

                _logger.Debug("[UsbDeviceManager] 開始掃描 USB HID 裝置...");
                var devices = await HidDeviceInstanceSimplified.ScanDevicesAsync(filterDevices);

                // 更新可用裝置列表
                UpdateAvailableDevices(devices);

                _logger.Debug($"[UsbDeviceManager] 掃描完成，找到 {devices.Count} 個裝置");
                return devices;
            }
            catch (Exception ex)
            {
                _logger.Error($"[UsbDeviceManager] 掃描裝置時發生錯誤：{ex.Message}");
                return new List<HidDeviceInfo>();
            }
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
            return await _connectionManager.ConnectAsync(vid, pid, authCommand, authResponse, useReportHeader, deviceName, enableLogging);
        }

        /// <summary>
        /// 斷開連接
        /// </summary>
        public async Task DisconnectAsync()
        {
            await _connectionManager.DisconnectAsync();
        }

        /// <summary>
        /// 開始監控（單一裝置）
        /// </summary>
        public void StartMonitoring()
        {
            ThrowIfDisposed();

            if (CurrentDevice != null)
            {
                _logger.Information("[UsbDeviceManager] 單一裝置監控（功能已簡化）");
            }
            else
            {
                _logger.Warning("[UsbDeviceManager] 無法開始監控：尚未連接裝置");
            }
        }

        /// <summary>
        /// 停止監控
        /// </summary>
        public void StopMonitoring()
        {
            _logger.Information("[UsbDeviceManager] 監控已停止");
        }

        /// <summary>
        /// 啟動全域 USB 監控
        /// </summary>
        public void StartGlobalMonitoring(List<UsbDeviceInfo> devices, bool autoConnect = true)
        {
            ThrowIfDisposed();

            if (devices == null || devices.Count == 0)
            {
                _logger.Warning("[UsbDeviceManager] 監控裝置列表為空");
                return;
            }

            _isGlobalMonitoring = autoConnect;
            _monitor.Start(devices);

            _logger.Information($"[UsbDeviceManager] 全域監控已啟動，監控 {devices.Count} 個裝置，AutoConnect={autoConnect}");

            // 如果有裝置已經可用且啟用自動連接，觸發插入事件
            var availableDevice = devices.FirstOrDefault(d => UsbDeviceMonitor.CheckDeviceAvailable(d.Vid, d.Pid));
            if (availableDevice != null && autoConnect && !IsConnected)
            {
                _logger.Debug($"[UsbDeviceManager] 裝置已存在，觸發插入事件");
                Task.Run(() =>
                {
                    try
                    {
                        DevicePluggedIn?.Invoke(this, (
                            availableDevice.Vid,
                            availableDevice.Pid,
                            availableDevice.Name,
                            availableDevice.AuthCommand,
                            availableDevice.AuthResponse,
                            availableDevice.UseReportHeader));
                    }
                    catch (Exception ex)
                    {
                        _logger.Debug($"[UsbDeviceManager] 觸發插入事件時發生錯誤：{ex.Message}");
                    }
                });
            }
        }

        /// <summary>
        /// 停止全域監控
        /// </summary>
        public void StopGlobalMonitoring()
        {
            _monitor.Stop();
            _isGlobalMonitoring = false;
        }

        /// <summary>
        /// 檢查裝置是否可用
        /// </summary>
        public bool CheckDeviceAvailable(int vid, int pid)
        {
            ThrowIfDisposed();
            return UsbDeviceMonitor.CheckDeviceAvailable(vid, pid);
        }

        /// <summary>
        /// 設定日誌啟用狀態
        /// </summary>
        public void SetLoggingEnabled(bool enabled)
        {
            _connectionManager.SetLoggingEnabled(enabled);
        }

        private void OnMonitorDevicePluggedIn(object? sender, UsbDeviceInfo device)
        {
            if (_isGlobalMonitoring && !IsConnected)
            {
                _logger.Information($"[UsbDeviceManager] 觸發裝置插入事件：VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4}");
                DevicePluggedIn?.Invoke(this, (
                    device.Vid,
                    device.Pid,
                    device.Name,
                    device.AuthCommand,
                    device.AuthResponse,
                    device.UseReportHeader));
            }
        }

        private void UpdateAvailableDevices(List<HidDeviceInfo> devices)
        {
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
                AvailableDevices.Clear();
                foreach (var device in devices)
                {
                    AvailableDevices.Add(device);
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(UsbDeviceManagerSimplified));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            StopGlobalMonitoring();
            _monitor.Dispose();
            _connectionManager.Dispose();
            _disposed = true;
        }
    }
}
