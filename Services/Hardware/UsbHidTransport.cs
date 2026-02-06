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
        private static readonly Encoding Iso88591 = Encoding.GetEncoding("ISO-8859-1");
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

            string[] safeCommands = ["RTC:set", "*RST", "MEMORY:", "CHECKSUM:", "APP:"];
            return safeCommands.Any(cmd => command.StartsWith(cmd, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 發送資料（原始位元組）
        /// 使用與 SendCommandAsync 相同的格式封裝為 HID 報告
        /// Header 永遠是 0xA1（發送命令時的標準格式）
        /// </summary>
        public async Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            if (IsBootDevice())
            {
                _logger.Warning("[BootProtection] 裝置處於 Boot 模式，已攔截 RAW Data 發送");
                return;
            }

            var device = GetDeviceOrThrow();
            var dataString = Iso88591.GetString(data);
            await device.SendCommandAsync(dataString, cancellationToken);
        }

        /// <summary>
        /// 發送 Flash 資料（用於韌體更新）
        /// Header = 0xA2
        /// </summary>
        public async Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            await GetDeviceOrThrow().SendFlashDataAsync(data, cancellationToken);
        }

        /// <summary>
        /// 接收 Flash 資料（用於韌體更新）
        /// </summary>
        public async Task<byte[]> ReceiveFlashDataAsync(CancellationToken cancellationToken = default)
        {
            return await ExecuteWithTimeoutAsync(
                token => GetDeviceOrThrow().ReportParser.WaitForFlashDataAsync(token),
                10000, "等待 Flash 資料超時", cancellationToken);
        }

        public async Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default)
        {
            return await ExecuteWithTimeoutAsync(
                token => GetDeviceOrThrow().ReportParser.WaitForI2cDataAsync(token),
                5000, "接收 I2C 資料逾時", cancellationToken);
        }

        public async Task<byte[]> ReceiveUartDataAsync(CancellationToken cancellationToken = default)
        {
            var data = await ExecuteWithTimeoutAsync(
                token => GetDeviceOrThrow().ReportParser.WaitForUartDataAsync(token),
                5000, "接收 UART 資料逾時", cancellationToken);

            _logger.Debug($"從 UartDataQueue 讀取 {data.Length} 位元組");
            return data;
        }

        /// <summary>
        /// 清除 UART 接收佇列
        /// </summary>
        public void ClearUartRxBuffer()
        {
            GetDeviceOrThrow().ReportParser.ClearUartQueue();
            _logger.Debug("[UsbHidTransport] UART RX buffer cleared");
        }

        /// <summary>
        /// 發送混合數據（命令 + 二進位資料）
        /// Header = 0xA1, Type = 0x01
        /// </summary>
        public async Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default)
        {
            if (IsBootDevice() && !IsAllowedInBootMode(command))
            {
                _logger.Warning($"[BootProtection] 裝置處於 Boot 模式，已攔截 Mixed Data 指令: {command.TrimEnd()}");
                return;
            }

            await GetDeviceOrThrow().SendMixedDataAsync(command, data, cancellationToken);
        }

        public async Task SendCommandAsync(string command, bool silent = false, CancellationToken cancellationToken = default)
        {
            if (IsBootDevice() && !IsAllowedInBootMode(command))
            {
                if (!silent) _logger.Warning($"[BootProtection] 裝置處於 Boot 模式，已攔截指令: {command.TrimEnd()}");
                return;
            }

            await GetDeviceOrThrow().SendCommandAsync(command, cancellationToken);
            
            if (!silent) _logger.Debug($"USB HID 已發送命令：{command.TrimEnd()}");
        }

        /// <summary>
        /// 接收回應字串
        /// 從命令佇列讀取（由 HidReportParser 自動解析）
        /// 使用事件驅動等待，無 CPU 輪詢
        /// </summary>
        public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            string response = await ExecuteWithTimeoutAsync(
                token => GetDeviceOrThrow().ReportParser.WaitForCommandAsync(token),
                5000, "接收命令回應逾時", cancellationToken);
                
            _logger.Debug($"從 CommandQueue 讀取回應：{response}");
            return response;
        }

        public async Task<byte[]> ReceiveCommandReportAsync(CancellationToken cancellationToken = default)
        {
            byte[] data = await ExecuteWithTimeoutAsync(
                token => GetDeviceOrThrow().ReportParser.WaitForCommandReportAsync(token),
                5000, "接收命令原始報告逾時", cancellationToken);

            _logger.Debug($"從 CommandDataQueue 讀取回應: {data.Length} bytes");
            return data;
        }

        private HidDeviceInstance GetDeviceOrThrow()
        {
            if (!IsConnected) throw new InvalidOperationException("USB 裝置未連接");
            return _deviceManager.CurrentDevice ?? throw new InvalidOperationException("USB 裝置實例為 null");
        }

        private async Task<T> ExecuteWithTimeoutAsync<T>(Func<CancellationToken, Task<T>> action, int timeoutMs, string timeoutMessage, CancellationToken externalToken)
        {
            using var timeoutCts = new CancellationTokenSource(timeoutMs);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken, timeoutCts.Token);

            try
            {
                return await action(linkedCts.Token);
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException($"{timeoutMessage} ({timeoutMs}ms)");
            }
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
