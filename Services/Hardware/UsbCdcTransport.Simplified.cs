using System;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 簡化的 USB CDC (Serial Port) 傳輸層實作
    /// 繼承自 BaseTransport，使用統一的超時和錯誤處理
    /// </summary>
    public class UsbCdcTransportSimplified : BaseTransport
    {
        private SerialPort? _serialPort;

        public override bool IsConnected => _serialPort != null && _serialPort.IsOpen;

        protected override int DefaultTimeoutMs => 5000;

        public UsbCdcTransportSimplified(ILogger logger) : base(logger)
        {
        }

        public override Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
            // 串口連線需要指定 PortName 與 BaudRate
            // 具體配置由使用方（如 UartOverCdcService）通過 OpenAsync 處理
            return Task.FromResult(IsConnected);
        }

        /// <summary>
        /// 開啟串口
        /// </summary>
        public async Task<bool> OpenAsync(
            string portName,
            int baudRate,
            Parity parity = Parity.None,
            int dataBits = 8,
            StopBits stopBits = StopBits.One)
        {
            ThrowIfDisposed();

            try
            {
                if (IsConnected)
                    await DisconnectAsync();

                _serialPort = new SerialPort(portName, baudRate, parity, dataBits, stopBits)
                {
                    ReadTimeout = 1000,
                    WriteTimeout = 1000,
                    DtrEnable = true, // CDC 裝置通常需要
                    RtsEnable = true
                };

                // 在背景執行緒開啟
                await Task.Run(() => _serialPort.Open());

                Logger.Notice($"[UsbCdcTransport] 成功開啟串口: {portName} ({baudRate} bps)");
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error($"[UsbCdcTransport] 開啟串口 {portName} 失敗: {ex.Message}");
                return false;
            }
        }

        public override Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_serialPort != null)
            {
                if (_serialPort.IsOpen)
                {
                    _serialPort.Close();
                    Logger.Information("[UsbCdcTransport] 已關閉串口連線");
                }
                _serialPort.Dispose();
                _serialPort = null;
            }
            return Task.CompletedTask;
        }

        public override async Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            await _serialPort!.BaseStream.WriteAsync(data, 0, data.Length, cancellationToken);
        }

        public override async Task SendCommandAsync(string command, bool silent = false, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (!silent)
            {
                Logger.Debug($"[UsbCdcTransport] CDC 發送命令: {command.TrimEnd()}");
            }

            byte[] data = Encoding.UTF8.GetBytes(command);
            await SendDataAsync(data, cancellationToken);
        }

        public override async Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            byte[] buffer = new byte[1024];
            int readCount = await _serialPort!.BaseStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);

            if (readCount == 0)
                return Array.Empty<byte>();

            byte[] result = new byte[readCount];
            Array.Copy(buffer, result, readCount);
            return result;
        }

        public override async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            byte[] data = await ReceiveDataAsync(cancellationToken);
            return Encoding.UTF8.GetString(data);
        }

        public override async Task<byte[]> ReceiveCommandReportAsync(CancellationToken cancellationToken = default)
        {
            return await ReceiveDataAsync(cancellationToken);
        }

        /// <summary>
        /// 設定 DTR 狀態
        /// </summary>
        public void SetDtr(bool state)
        {
            if (_serialPort != null && _serialPort.IsOpen)
            {
                _serialPort.DtrEnable = state;
                Logger.Debug($"[UsbCdcTransport] DTR 狀態設定為: {state}");
            }
        }

        public override void Dispose()
        {
            if (Disposed)
                return;

            _serialPort?.Dispose();
            _serialPort = null;
            base.Dispose();
        }
    }
}
