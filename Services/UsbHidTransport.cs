using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB HID 傳輸層實現
    /// 封裝 UsbDeviceManager 和 HidDeviceInstance，提供統一的傳輸介面
    /// </summary>
    public class UsbHidTransport : ITransportLayer
    {
        private readonly UsbDeviceManager _deviceManager;
        private readonly ILogger _logger;
        private bool _disposed;

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _deviceManager.IsConnected;

        public UsbHidTransport(UsbDeviceManager deviceManager, ILogger logger)
        {
            _deviceManager = deviceManager ?? throw new ArgumentNullException(nameof(deviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 連接到硬體（由 UsbDeviceManager 統一管理）
        /// </summary>
        public bool Connect()
        {
            // USB 連接由 UsbDeviceManager 統一管理
            // 此方法僅返回當前連接狀態
            return IsConnected;
        }

        /// <summary>
        /// 斷開連接（由 UsbDeviceManager 統一管理）
        /// </summary>
        public void Disconnect()
        {
            // USB 斷開由 UsbDeviceManager 統一管理
            _logger.Debug("UsbHidTransport.Disconnect() 被呼叫，但連接由 UsbDeviceManager 統一管理");
        }

        /// <summary>
        /// 發送資料（原始位元組）
        /// </summary>
        public async Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 使用 HidDeviceInstance 的 SendReportAsync 發送原始報告
            await device.SendReportAsync(data, cancellationToken);

            _logger.Debug($"USB HID 已發送 {data.Length} 位元組");
        }

        /// <summary>
        /// 接收資料（原始位元組）
        /// </summary>
        public async Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 使用 HidDeviceInstance 的 ReadReportAsync 接收原始報告
            var data = await device.ReadReportAsync(cancellationToken);

            _logger.Debug($"USB HID 已接收 {data.Length} 位元組");
            return data;
        }

        /// <summary>
        /// 發送命令字串
        /// </summary>
        public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 使用 HidDeviceInstance 的 SendCommandAsync（已包含 HID 報告格式化）
            await device.SendCommandAsync(command, cancellationToken);

            _logger.Debug($"USB HID 已發送命令：{command.TrimEnd()}");
        }

        /// <summary>
        /// 接收回應字串
        /// </summary>
        public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 讀取原始 HID 報告
            var reportData = await device.ReadReportAsync(cancellationToken);

            // 解析回應（格式：[Header][Length][Reserved][Data...]）
            if (reportData.Length < 4)
                throw new InvalidOperationException("USB 回應太短");

            byte header = reportData[0];
            byte length = reportData[1];

            if (length == 0 || length > 61)
                throw new InvalidOperationException($"USB 回應長度無效：{length}");

            // 提取資料部分（跳過 Header、Length、Reserved）
            byte[] dataBytes = new byte[length];
            Array.Copy(reportData, 3, dataBytes, 0, length);

            // 轉換為字串
            string response = Encoding.ASCII.GetString(dataBytes).TrimEnd('\0', '\r', '\n');

            _logger.Debug($"USB HID 已接收回應：{response}");
            return response;
        }

        private void ThrowIfNotConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("USB 裝置未連接");
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            // UsbDeviceManager 由 DI 容器管理，不在此處釋放
        }
    }
}
