using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB CDC (Serial Port) 傳輸層實作
    /// </summary>
    public class UsbCdcTransport : ITransportLayer
    {
        private SerialPort? _serialPort;
        private readonly ILogger _logger;
        private bool _disposed;

        public bool IsConnected => _serialPort != null && _serialPort.IsOpen;

        public UsbCdcTransport(ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
             // 串口連線通常需要指定 PortName 與 BaudRate
             // 這裡提供預設行為，具體配置由 UartOverCdcService 處理
             return IsConnected;
        }

        /// <summary>
        /// 開啟串口
        /// </summary>
        public async Task<bool> OpenAsync(string portName, int baudRate, Parity parity = Parity.None, int dataBits = 8, StopBits stopBits = StopBits.One)
        {
            try
            {
                if (IsConnected) await DisconnectAsync();

                _serialPort = new SerialPort(portName, baudRate, parity, dataBits, stopBits)
                {
                    ReadTimeout = 1000,
                    WriteTimeout = 1000,
                    DtrEnable = true, // 許多 CDC 裝置需要 DTR
                    RtsEnable = true  // 許多 CDC 裝置需要 RTS
                };

                // 在背景執行緒開啟，避免 UI 凍結
                await Task.Run(() => _serialPort.Open());
                
                _logger.Notice($"成功開啟串口: {portName} ({baudRate} bps)");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error($"開啟串口 {portName} 失敗: {ex.Message}");
                return false;
            }
        }

        public Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            if (_serialPort != null)
            {
                if (_serialPort.IsOpen)
                {
                    _serialPort.Close();
                    _logger.Information("已關閉串口連線");
                }
                _serialPort.Dispose();
                _serialPort = null;
            }
            return Task.CompletedTask;
        }

        public async Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            if (!IsConnected) throw new InvalidOperationException("串口未連線");
            await _serialPort!.BaseStream.WriteAsync(data, 0, data.Length, cancellationToken);
        }

        public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default, bool silent = false)
        {
            if (!IsConnected) throw new InvalidOperationException("串口未連線");
            
            if (!silent)
            {
                _logger.Debug($"CDC 發送命令: {command.TrimEnd()}");
            }
            
            byte[] data = Encoding.UTF8.GetBytes(command);
            await SendDataAsync(data, cancellationToken);
        }

        public async Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default)
        {
            if (!IsConnected) throw new InvalidOperationException("串口未連線");
            
            byte[] buffer = new byte[1024];
            int readCount = await _serialPort!.BaseStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
            
            if (readCount == 0) return Array.Empty<byte>();
            
            byte[] result = new byte[readCount];
            Array.Copy(buffer, result, readCount);
            return result;
        }

        public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            byte[] data = await ReceiveDataAsync(cancellationToken);
            return Encoding.UTF8.GetString(data);
        }

        public async Task<byte[]> ReceiveCommandReportAsync(CancellationToken cancellationToken = default)
        {
            return await ReceiveDataAsync(cancellationToken);
        }

        public void SetDtr(bool state)
        {
            if (_serialPort != null && _serialPort.IsOpen)
            {
                _serialPort.DtrEnable = state;
                _logger.Debug($"DTR 狀態設定為: {state}");
            }
        }

        // ITransportLayer 介面中的 Flash 操作在 CDC 模式下不適用
        public Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<byte[]> ReceiveFlashDataAsync(CancellationToken cancellationToken = default) => Task.FromResult(Array.Empty<byte>());
        public Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Dispose()
        {
            if (_disposed) return;
            _serialPort?.Dispose();
            _disposed = true;
        }
    }
}