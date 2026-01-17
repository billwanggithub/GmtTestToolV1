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

        /// <summary>
        /// 取得當前裝置實例（用於訪問 HidReportParser）
        /// </summary>
        public HidDeviceInstance? CurrentDevice => _deviceManager.CurrentDevice;

        public UsbHidTransport(UsbDeviceManager deviceManager, ILogger logger)
        {
            _deviceManager = deviceManager ?? throw new ArgumentNullException(nameof(deviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 異步連接到硬體（由 UsbDeviceManager 統一管理）
        /// </summary>
        public Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
            // USB 連接由 UsbDeviceManager 統一管理
            // 此方法僅返回當前連接狀態
            return Task.FromResult(IsConnected);
        }

        /// <summary>
        /// 異步斷開連接（由 UsbDeviceManager 統一管理）
        /// </summary>
        public Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            // USB 斷開由 UsbDeviceManager 統一管理
            _logger.Debug("UsbHidTransport.DisconnectAsync() 被呼叫，但連接由 UsbDeviceManager 統一管理");
            return Task.CompletedTask;
        }

        private bool IsBootDevice()
        {
            return _deviceManager.ConnectedDeviceName?.Equals("Boot", StringComparison.OrdinalIgnoreCase) == true;
        }

        private bool IsAllowedInBootMode(string command)
        {
            if (string.IsNullOrEmpty(command)) return false;
            
            // 允許的韌體更新相關指令
            if (command.StartsWith("RTC:set", StringComparison.OrdinalIgnoreCase)) return true; // Enter Bootloader (Safe to ignore if already in boot)
            if (command.StartsWith("*RST", StringComparison.OrdinalIgnoreCase)) return true;    // Reset
            if (command.StartsWith("MEMORY:", StringComparison.OrdinalIgnoreCase)) return true; // Flash RW
            if (command.StartsWith("CHECKSUM:", StringComparison.OrdinalIgnoreCase)) return true; // Checksum
            if (command.StartsWith("APP:", StringComparison.OrdinalIgnoreCase)) return true;      // App Jump (if any)
            
            return false;
        }

        /// <summary>
        /// 發送資料（原始位元組）
        /// 使用與 SendCommandAsync 相同的格式封裝為 HID 報告
        /// Header 永遠是 0xA1（發送命令時的標準格式）
        /// </summary>
        public async Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            // Boot 模式下，除非確認是安全的 RAW Data，否則攔截
            // 由於這裡無法判斷內容，且 SendDataAsync 通常用於特殊協議，建議攔截
            if (IsBootDevice())
            {
                _logger.Warning("[BootProtection] 裝置處於 Boot 模式，已攔截 RAW Data 發送");
                return;
            }

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 直接調用 HidDeviceInstance.SendCommandAsync()
            // 它會自動處理 HID 報告格式（Header=0xA1, Length, Reserved）
            // 並使用 ISO-8859-1 編碼保留所有位元組值（0x00-0xFF）
            var dataString = System.Text.Encoding.GetEncoding("ISO-8859-1").GetString(data);
            await device.SendCommandAsync(dataString, cancellationToken);
        }

        /// <summary>
        /// 發送 Flash 資料（用於韌體更新）
        /// Header = 0xA2
        /// </summary>
        public async Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            // SendFlashDataAsync 是韌體更新專用的，所以允許
            // 但仍需確保裝置實例存在

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            await device.SendFlashDataAsync(data, cancellationToken);
        }

        /// <summary>
        /// 接收 Flash 資料（用於韌體更新）
        /// </summary>
        public async Task<byte[]> ReceiveFlashDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 事件驅動：等待 Flash 資料到達（無 CPU 輪詢）
            // 使用 10 秒超時作為安全措施 (Flash 操作可能較慢)
            using var timeoutCts = new CancellationTokenSource(10000);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                byte[] data = await device.ReportParser.WaitForFlashDataAsync(linkedCts.Token);
                return data;
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException("等待 Flash 資料超時");
            }
        }

        /// <summary>
        /// 接收資料（原始位元組）
        /// 從 I2C 資料佇列讀取（由 HidReportParser 自動解析）
        /// 使用事件驅動等待，無 CPU 輪詢
        /// </summary>
        public async Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 事件驅動：等待 I2C 資料到達（無 CPU 輪詢）
            // 使用 5 秒超時作為安全措施
            using var timeoutCts = new CancellationTokenSource(5000);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                byte[] data = await device.ReportParser.WaitForI2cDataAsync(linkedCts.Token);
                return data;
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException("接收 I2C 資料逾時（5000ms）");
            }
        }

        /// <summary>
        /// 接收 UART 資料（原始位元組）
        /// 從 UART 資料佇列讀取（由 HidReportParser 自動解析）
        /// </summary>
        public async Task<byte[]> ReceiveUartDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 事件驅動：等待 UART 資料到達（無 CPU 輪詢）
            // 使用 5 秒超時作為安全措施
            using var timeoutCts = new CancellationTokenSource(5000);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                byte[] data = await device.ReportParser.WaitForUartDataAsync(linkedCts.Token);
                _logger.Debug($"從 UartDataQueue 讀取 {data.Length} 位元組");
                return data;
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException("接收 UART 資料逾時（5000ms）");
            }
        }

        /// <summary>
        /// 發送混合數據（命令 + 二進位資料）
        /// Header = 0xA1, Type = 0x01
        /// </summary>
        public async Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            if (IsBootDevice() && !IsAllowedInBootMode(command))
            {
                _logger.Warning($"[BootProtection] 裝置處於 Boot 模式，已攔截 Mixed Data 指令: {command.TrimEnd()}");
                return;
            }

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            await device.SendMixedDataAsync(command, data, cancellationToken);
        }

        /// <summary>
        /// 發送命令字串
        /// </summary>
        public async Task SendCommandAsync(string command, bool silent = false, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            if (IsBootDevice() && !IsAllowedInBootMode(command))
            {
                if (!silent)
                {
                    _logger.Warning($"[BootProtection] 裝置處於 Boot 模式，已攔截指令: {command.TrimEnd()}");
                }
                return;
            }

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 使用 HidDeviceInstance 的 SendCommandAsync（已包含 HID 報告格式化）
            await device.SendCommandAsync(command, cancellationToken);
            
            if (!silent)
            {
                _logger.Debug($"USB HID 已發送命令：{command.TrimEnd()}");
            }
        }

        /// <summary>
        /// 接收回應字串
        /// 從命令佇列讀取（由 HidReportParser 自動解析）
        /// 使用事件驅動等待，無 CPU 輪詢
        /// </summary>
        public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            // 事件驅動：等待命令回應到達（無 CPU 輪詢）
            // 使用 5 秒超時作為安全措施
            using var timeoutCts = new CancellationTokenSource(5000);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                string response = await device.ReportParser.WaitForCommandAsync(linkedCts.Token);
                _logger.Debug($"從 CommandQueue 讀取回應：{response}");
                return response;
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException("接收命令回應逾時（5000ms）");
            }
        }

        /// <summary>
        /// 接收命令回應原始位元組
        /// </summary>
        public async Task<byte[]> ReceiveCommandReportAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");

            using var timeoutCts = new CancellationTokenSource(5000);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                byte[] data = await device.ReportParser.WaitForCommandReportAsync(linkedCts.Token);
                _logger.Debug($"從 CommandDataQueue 讀取回應: {data.Length} bytes");
                return data;
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException("接收命令原始報告逾時（5000ms）");
            }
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
