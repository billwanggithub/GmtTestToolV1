using System;
using System.Collections.Concurrent;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 基於 USB CDC (Serial Port) 的 UART 服務實作
    /// 支援自動接收與手動讀取模式
    /// </summary>
    public class UartOverCdcService : IUartProtocolService
    {
        private readonly UsbCdcTransport _transport;
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private readonly ConcurrentQueue<byte> _receivedBuffer = new ConcurrentQueue<byte>();
        private CancellationTokenSource? _readCts;
        private bool _isAutoReadEnabled;
        private bool _disposed;

        public event EventHandler<byte[]>? DataReceived;

        public bool IsConnected => _transport.IsConnected;

        public bool IsAutoReadEnabled
        {
            get => _isAutoReadEnabled;
            set => _isAutoReadEnabled = value;
        }

        public uint AddressSize { get; set; } = 8;
        public uint ValueSize { get; set; } = 8;
        public int DefaultReadDelay { get; set; } = 10;
        public int DefaultWriteDelay { get; set; } = 10;
        public int DefaultReadTimeout { get; set; } = 2000;
        public int DefaultWriteTimeout { get; set; } = 1000;

        public UartOverCdcService(UsbCdcTransport transport, ILogger logger)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<bool> ConnectAsync(string portName, int baudRate, Parity parity, StopBits stopBits)
        {
            bool success = await _transport.OpenAsync(portName, baudRate, parity, 8, stopBits);
            if (success)
            {
                StartReadLoop();
            }
            return success;
        }

        public async Task<bool> ConnectAsync(string portName, int baudRate)
        {
            return await ConnectAsync(portName, baudRate, Parity.None, StopBits.One);
        }

        public async Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            StopReadLoop();
            await _transport.DisconnectAsync(cancellationToken);
        }

        public async Task SendBytesAsync(byte[] data)
        {
            if (!await _operationLock.WaitAsync(2000)) throw new TimeoutException();
            try
            {
                await _transport.SendDataAsync(data);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public async Task SendRawDataAsync(string data)
        {
            await SendBytesAsync(Encoding.UTF8.GetBytes(data));
        }

        public async Task SendBinaryDataAsync(string hexString)
        {
            // 將 Hex String 轉為 byte[]
            hexString = hexString.Replace(" ", "").ToUpper();
            byte[] data = new byte[hexString.Length / 2];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = Convert.ToByte(hexString.Substring(i * 2, 2), 16);
            }
            await SendBytesAsync(data);
        }

        public async Task<byte[]> ReadManualAsync()
        {
            // 從緩衝區提取目前所有數據
            var list = new System.Collections.Generic.List<byte>();
            while (_receivedBuffer.TryDequeue(out byte b)) list.Add(b);
            return list.ToArray();
        }

        public void ClearBuffer()
        {
            while (_receivedBuffer.TryDequeue(out _)) { }
        }

        public async Task<string> ReceiveStringAsync(string terminator, TimeSpan timeout)
        {
            using var cts = new CancellationTokenSource(timeout);
            StringBuilder sb = new StringBuilder();
            
            while (!cts.IsCancellationRequested)
            {
                if (_receivedBuffer.TryDequeue(out byte b))
                {
                    sb.Append((char)b);
                    if (sb.ToString().EndsWith(terminator))
                        return sb.ToString();
                }
                else
                {
                    await Task.Delay(10, cts.Token);
                }
            }
            throw new TimeoutException("等待儀器回應超時");
        }

        private void StartReadLoop()
        {
            StopReadLoop();
            _readCts = new CancellationTokenSource();
            _ = Task.Run(() => ReadLoopAsync(_readCts.Token));
        }

        private void StopReadLoop()
        {
            _readCts?.Cancel();
            _readCts?.Dispose();
            _readCts = null;
        }

        private async Task ReadLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                if (!IsConnected) break;

                try
                {
                    byte[] data = await _transport.ReceiveDataAsync(ct);
                    if (data.Length > 0)
                    {
                        // 1. 數據先存入內部手動緩衝區 (不論模式)
                        foreach (var b in data) _receivedBuffer.Enqueue(b);

                        if (IsAutoReadEnabled)
                        {
                            // 2. 顯示 (觸發自動接收事件)
                            DataReceived?.Invoke(this, data);

                            // 3. ClearBuffer (自動模式下即刻清空，不留存至手動讀取)
                            ClearBuffer();
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    _logger.Error($"CDC 讀取循環異常: {ex.Message}");
                    await Task.Delay(100, ct);
                }
            }
        }

        // IHardwareInterface 實作 (部分功能可能在 CDC 模式下無效，保留介面相容性)
        public Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default) => Task.FromResult(0u);
        public Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default) => Task.FromResult(new uint[0]);
        public Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<System.Collections.Generic.Dictionary<uint, uint>> ReadRegisterRangeAsync(uint startAddress, uint endAddress, CancellationToken cancellationToken = default) => Task.FromResult(new System.Collections.Generic.Dictionary<uint, uint>());
        public Task<bool> ConnectAsync(CancellationToken cancellationToken = default) => Task.FromResult(IsConnected);
        
        // UART 專用功能
        public Task InitializeAsync(uint baud, int parity, int stops) => Task.CompletedTask;
        public Task ConfigureAsync(uint baud, int parity, int stops) => Task.CompletedTask;
        public Task DeinitializeAsync() => Task.CompletedTask;
        public Task SelectPortAsync(int port) => Task.CompletedTask;
        public Task SetPolarityAsync(int mode) => Task.CompletedTask;
        public Task SetIspPowerAsync(bool state) => Task.CompletedTask;
        public Task SetConsoleModeAsync(int port, bool enable) => Task.CompletedTask;
        public Task SetOutputFormatAsync(int mode) => Task.CompletedTask;

        public Task SetDtrAsync(bool state)
        {
            _transport.SetDtr(state);
            return Task.CompletedTask;
        }

        [Obsolete] public Task InitAsync(uint baud, int parity, int stops) => Task.CompletedTask;
        [Obsolete] public Task ConfigAsync(uint baud, int parity, int stops) => Task.CompletedTask;
        [Obsolete] public Task DeinitAsync() => Task.CompletedTask;

        public void Dispose()
        {
            if (_disposed) return;
            StopReadLoop();
            _transport.Dispose();
            _operationLock.Dispose();
            _disposed = true;
        }
    }
}
