using System;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// USB CDC (虛擬 COM 埠) 傳輸層實現
    /// 封裝 SerialPort，提供統一的傳輸介面
    /// </summary>
    public class UsbCdcTransport : ITransportLayer
    {
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private SerialPort? _serialPort;
        private bool _disposed;

        /// <summary>
        /// 串列埠名稱
        /// </summary>
        public string PortName { get; set; } = "COM1";

        /// <summary>
        /// 鮑率
        /// </summary>
        public int BaudRate { get; set; } = 115200;

        /// <summary>
        /// 讀取超時時間（毫秒）
        /// </summary>
        public int ReadTimeout { get; set; } = 1000;

        /// <summary>
        /// 寫入超時時間（毫秒）
        /// </summary>
        public int WriteTimeout { get; set; } = 1000;

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _serialPort?.IsOpen == true;

        public UsbCdcTransport(ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 異步連接到串列埠
        /// </summary>
        public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.Information($"嘗試連接到串列埠 {PortName}，鮑率 {BaudRate}");

                    _serialPort = new SerialPort(PortName, BaudRate)
                    {
                        DataBits = 8,
                        StopBits = StopBits.One,
                        Parity = Parity.None,
                        ReadTimeout = ReadTimeout,
                        WriteTimeout = WriteTimeout
                    };

                    _serialPort.Open();
                    _logger.Notice($"成功連接到串列埠 {PortName}");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.Error($"連接到串列埠 {PortName} 失敗：{ex.Message}");
                    return false;
                }
            }, cancellationToken);
        }

        /// <summary>
        /// 異步斷開連接
        /// </summary>
        public async Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            await Task.Run(() =>
            {
                if (_serialPort?.IsOpen == true)
                {
                    _serialPort.Close();
                    _logger.Information($"已關閉串列埠 {PortName}");
                }
                _serialPort?.Dispose();
                _serialPort = null;
            }, cancellationToken);
        }

        /// <summary>
        /// 發送資料（原始位元組）
        /// </summary>
        public async Task SendDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                await _serialPort!.BaseStream.WriteAsync(data, 0, data.Length, cancellationToken);
                _logger.Debug($"串列埠已發送 {data.Length} 位元組");
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 接收資料（原始位元組）
        /// </summary>
        public async Task<byte[]> ReceiveDataAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                // 讀取可用的資料
                int bytesToRead = _serialPort!.BytesToRead;
                if (bytesToRead == 0)
                {
                    // 等待一小段時間讓資料到達
                    await Task.Delay(10, cancellationToken);
                    bytesToRead = _serialPort.BytesToRead;
                }

                if (bytesToRead == 0)
                    throw new TimeoutException("串列埠沒有可讀取的資料");

                byte[] buffer = new byte[bytesToRead];
                int bytesRead = await _serialPort.BaseStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);

                _logger.Debug($"串列埠已接收 {bytesRead} 位元組");
                return buffer;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 發送混合數據（命令 + 二進位資料）
        /// 目前 CDC 模式不支援此功能 (這是 HID 特有的封包格式)
        /// </summary>
        public Task SendMixedDataAsync(string command, byte[] data, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("USB CDC 模式目前不支援混合數據傳輸 (HID Mixed Data)");
        }

        /// <summary>
        /// 發送 Flash 資料（用於韌體更新）
        /// 目前 CDC 模式不支援此功能
        /// </summary>
        public Task SendFlashDataAsync(byte[] data, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("USB CDC 模式目前不支援韌體更新 (Flash Data) 傳輸");
        }

        /// <summary>
        /// 接收 Flash 資料（用於韌體更新）
        /// 目前 CDC 模式不支援此功能
        /// </summary>
        public Task<byte[]> ReceiveFlashDataAsync(CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("USB CDC 模式目前不支援韌體更新 (Flash Data) 傳輸");
        }

        /// <summary>
        /// 發送命令字串
        /// </summary>
        public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            byte[] data = Encoding.ASCII.GetBytes(command);
            await SendDataAsync(data, cancellationToken);

            _logger.Debug($"串列埠已發送命令：{command.TrimEnd()}");
        }

        /// <summary>
        /// 接收回應字串（讀取一行，以 \n 結尾）
        /// </summary>
        public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfNotConnected();

            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                // 使用 ReadLineAsync 讀取一行（以 \n 結尾）
                var response = await ReadLineAsync(cancellationToken);

                _logger.Debug($"串列埠已接收回應：{response}");
                return response;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 非同步讀取一行（以 \n 結尾）
        /// </summary>
        private async Task<string> ReadLineAsync(CancellationToken cancellationToken)
        {
            var sb = new StringBuilder();
            byte[] buffer = new byte[1];

            while (!cancellationToken.IsCancellationRequested)
            {
                int bytesRead = await _serialPort!.BaseStream.ReadAsync(buffer, 0, 1, cancellationToken);
                if (bytesRead == 0)
                    break;

                char c = (char)buffer[0];
                if (c == '\n')
                    break;

                if (c != '\r')  // 忽略 \r
                    sb.Append(c);
            }

            return sb.ToString();
        }

        /// <summary>
        /// 取得可用的串列埠列表
        /// </summary>
        public static string[] GetAvailablePorts()
        {
            return SerialPort.GetPortNames();
        }

        private void ThrowIfNotConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("串列埠未連接");
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            DisconnectAsync().GetAwaiter().GetResult();
            _operationLock?.Dispose();
            _disposed = true;
        }
    }
}
