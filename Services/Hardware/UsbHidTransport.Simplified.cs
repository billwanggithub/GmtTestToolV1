using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 簡化的 USB HID 傳輸層實現
    /// 繼承自 BaseTransport，使用統一的超時和錯誤處理
    /// </summary>
    public class UsbHidTransportSimplified : BaseTransport
    {
        private readonly UsbDeviceManagerSimplified _deviceManager;
        private static readonly Encoding Iso88591 = Encoding.GetEncoding("ISO-8859-1");

        public override bool IsConnected => _deviceManager.IsConnected;

        /// <summary>
        /// 取得當前裝置實例
        /// </summary>
        public HidDeviceInstanceSimplified? CurrentDevice => _deviceManager.CurrentDevice;

        public UsbHidTransportSimplified(UsbDeviceManagerSimplified deviceManager, ILogger logger)
            : base(logger)
        {
            _deviceManager = deviceManager ?? throw new ArgumentNullException(nameof(deviceManager));
        }

        public override Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
            // USB 連接由 UsbDeviceManager 統一管理
            return Task.FromResult(IsConnected);
        }

        public override Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            // USB 斷開由 UsbDeviceManager 統一管理
            Logger.Debug("[UsbHidTransport] DisconnectAsync 被呼叫，但連接由 UsbDeviceManager 管理");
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
            return Array.Exists(safeCommands, cmd => command.StartsWith(cmd, StringComparison.OrdinalIgnoreCase));
        }

        public override async Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (IsBootDevice())
            {
                Logger.Warning("[UsbHidTransport] Boot 模式：已攔截 RAW Data 發送");
                return;
            }

            var device = GetDeviceOrThrow();
            var dataString = Iso88591.GetString(data);
            await device.SendCommandAsync(dataString, cancellationToken);
        }

        public override Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            var device = GetDeviceOrThrow();
            return device.SendFlashDataAsync(data, cancellationToken);
        }

        public override async Task<byte[]> ReceiveFlashDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            var device = GetDeviceOrThrow();
            return await ExecuteWithDefaultTimeoutAsync(
                token => device.ReportParser.WaitForFlashDataAsync(token),
                "等待 Flash 資料",
                cancellationToken);
        }

        public override async Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            var device = GetDeviceOrThrow();
            return await ExecuteWithDefaultTimeoutAsync(
                token => device.ReportParser.WaitForI2cDataAsync(token),
                "接收 I2C 資料",
                cancellationToken);
        }

        public async Task<byte[]> ReceiveUartDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            var device = GetDeviceOrThrow();
            var data = await ExecuteWithDefaultTimeoutAsync(
                token => device.ReportParser.WaitForUartDataAsync(token),
                "接收 UART 資料",
                cancellationToken);

            Logger.Debug($"[UsbHidTransport] 從 UartDataQueue 讀取 {data.Length} 位元組");
            return data;
        }

        public override Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (IsBootDevice() && !IsAllowedInBootMode(command))
            {
                Logger.Warning($"[UsbHidTransport] Boot 模式：已攔截 Mixed Data 指令: {command.TrimEnd()}");
                return Task.CompletedTask;
            }

            var device = GetDeviceOrThrow();
            return device.SendMixedDataAsync(command, data, cancellationToken);
        }

        public override async Task SendCommandAsync(string command, bool silent = false, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (IsBootDevice() && !IsAllowedInBootMode(command))
            {
                if (!silent)
                    Logger.Warning($"[UsbHidTransport] Boot 模式：已攔截指令: {command.TrimEnd()}");
                return;
            }

            var device = GetDeviceOrThrow();
            await device.SendCommandAsync(command, cancellationToken);

            if (!silent)
                Logger.Debug($"[UsbHidTransport] USB HID 已發送命令：{command.TrimEnd()}");
        }

        public override async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            var device = GetDeviceOrThrow();
            string response = await ExecuteWithDefaultTimeoutAsync(
                token => device.ReportParser.WaitForCommandAsync(token),
                "接收命令回應",
                cancellationToken);

            Logger.Debug($"[UsbHidTransport] 從 CommandQueue 讀取回應：{response}");
            return response;
        }

        public override async Task<byte[]> ReceiveCommandReportAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            var device = GetDeviceOrThrow();
            byte[] data = await ExecuteWithDefaultTimeoutAsync(
                token => device.ReportParser.WaitForCommandReportAsync(token),
                "接收命令原始報告",
                cancellationToken);

            Logger.Debug($"[UsbHidTransport] 從 CommandDataQueue 讀取 {data.Length} 位元組");
            return data;
        }

        private HidDeviceInstanceSimplified GetDeviceOrThrow()
        {
            var device = _deviceManager.CurrentDevice;
            if (device == null)
                throw new InvalidOperationException("USB 裝置實例為 null");
            return device;
        }

        public override void Dispose()
        {
            if (Disposed)
                return;

            // UsbDeviceManager 由 DI 容器管理，不在此處釋放
            base.Dispose();
        }
    }
}
