using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GmtTestTool.Models;
using HidSharp;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB 裝置插拔監控服務
    /// 負責監控指定 USB 裝置的插入和移除事件
    /// </summary>
    public class UsbDeviceMonitor : IDisposable
    {
        private readonly ILogger _logger;
        private Timer? _monitorTimer;
        private List<UsbDeviceInfo> _monitorDevices = new();
        private Dictionary<(int vid, int pid), bool> _lastDeviceStates = new();
        private bool _disposed;

        /// <summary>
        /// 監控間隔（毫秒）
        /// </summary>
        public int MonitorInterval { get; set; } = 500;

        /// <summary>
        /// 是否正在監控
        /// </summary>
        public bool IsMonitoring => _monitorTimer != null;

        /// <summary>
        /// 裝置插入事件
        /// </summary>
        public event EventHandler<UsbDeviceInfo>? DevicePluggedIn;

        /// <summary>
        /// 裝置拔除事件
        /// </summary>
        public event EventHandler<UsbDeviceInfo>? DeviceRemoved;

        public UsbDeviceMonitor(ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 開始監控指定的裝置列表
        /// </summary>
        public void Start(List<UsbDeviceInfo> devices)
        {
            if (devices == null || devices.Count == 0)
            {
                _logger.Warning("[UsbDeviceMonitor] 監控裝置列表為空");
                return;
            }

            _monitorDevices = devices;
            _lastDeviceStates.Clear();

            // 初始化裝置狀態
            foreach (var device in _monitorDevices)
            {
                bool isAvailable = CheckDeviceAvailable(device.Vid, device.Pid);
                _lastDeviceStates[(device.Vid, device.Pid)] = isAvailable;

                if (isAvailable)
                {
                    _logger.Debug($"[UsbDeviceMonitor] 發現已存在裝置：VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4}");
                }
            }

            // 停止現有計時器
            Stop();

            // 建立新計時器
            _monitorTimer = new Timer(MonitorCallback, null, 0, MonitorInterval);

            _logger.Information($"[UsbDeviceMonitor] 已開始監控 {devices.Count} 個裝置");
        }

        /// <summary>
        /// 停止監控
        /// </summary>
        public void Stop()
        {
            _monitorTimer?.Dispose();
            _monitorTimer = null;
            _logger.Information("[UsbDeviceMonitor] 已停止監控");
        }

        /// <summary>
        /// 檢查裝置是否可用
        /// </summary>
        public static bool CheckDeviceAvailable(int vid, int pid)
        {
            try
            {
                var deviceList = DeviceList.Local;
                var device = deviceList.GetHidDevices(vid, pid).FirstOrDefault();
                return device != null;
            }
            catch
            {
                return false;
            }
        }

        private void MonitorCallback(object? state)
        {
            try
            {
                foreach (var device in _monitorDevices)
                {
                    var key = (device.Vid, device.Pid);
                    bool isCurrentlyAvailable = CheckDeviceAvailable(device.Vid, device.Pid);
                    bool wasAvailable = _lastDeviceStates.ContainsKey(key) && _lastDeviceStates[key];

                    // 狀態改變
                    if (isCurrentlyAvailable != wasAvailable)
                    {
                        _lastDeviceStates[key] = isCurrentlyAvailable;

                        if (isCurrentlyAvailable)
                        {
                            _logger.Information($"[UsbDeviceMonitor] 檢測到裝置插入：VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4} ({device.Description ?? "無描述"})");
                            DevicePluggedIn?.Invoke(this, device);
                        }
                        else
                        {
                            _logger.Warning($"[UsbDeviceMonitor] 檢測到裝置拔除：VID=0x{device.Vid:X4}, PID=0x{device.Pid:X4} ({device.Description ?? "無描述"})");
                            DeviceRemoved?.Invoke(this, device);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[UsbDeviceMonitor] 監控時發生錯誤：{ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            Stop();
            _disposed = true;
        }
    }
}
