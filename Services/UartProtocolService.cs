using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// UART 協議服務
    /// 實現 UART 協議（R:ADDR\n, W:ADDR:VALUE\n）並透過 ITransportLayer 進行通訊
    /// </summary>
    public class UartProtocolService : IHardwareInterface
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private bool _disposed;

        /// <summary>
        /// 位址寬度（位元數）
        /// </summary>
        public uint AddressSize { get; set; } = 8;

        /// <summary>
        /// 數值寬度（位元數）
        /// </summary>
        public uint ValueSize { get; set; } = 8;

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _transport.IsConnected;

        public UartProtocolService(ITransportLayer transport, ILogger logger)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 讀取暫存器
        /// 協議格式：R:ADDR\n
        /// 回應格式：ADDR:VALUE（透過 USB/HID）或 V:VALUE（透過 USB/CDC）
        /// </summary>
        public uint ReadRegister(uint address)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法讀取暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            _operationLock.Wait();
            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                // 建立讀取命令（格式：R:ADDR\n）
                string addressHex = address.ToString($"X{addressHexDigits}");
                string command = $"R:{addressHex}\n";

                _logger.Debug($"發送 UART 讀取命令：{command.TrimEnd()}");

                // 發送命令並讀取回應
                var responseTask = SendCommandAndReadResponseAsync(command);
                responseTask.Wait();
                string response = responseTask.Result;

                // 解析回應
                uint value = ParseReadResponse(response, addressHex);

                string valueHex = value.ToString($"X{valueHexDigits}");
                _logger.Debug($"UART 讀取成功：位址=0x{addressHex}, 值=0x{valueHex}");
                return value;
            }
            catch (Exception ex)
            {
                _logger.Error($"UART 讀取暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 寫入暫存器
        /// 協議格式：W:ADDR:VALUE\n
        /// 回應格式：OK（透過 USB/CDC）或無回應（透過 USB/HID）
        /// </summary>
        public void WriteRegister(uint address, uint value)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法寫入暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            _operationLock.Wait();
            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                // 建立寫入命令（格式：W:ADDR:VALUE\n）
                string addressHex = address.ToString($"X{addressHexDigits}");
                string valueHex = value.ToString($"X{valueHexDigits}");
                string command = $"W:{addressHex}:{valueHex}\n";

                _logger.Debug($"發送 UART 寫入命令：{command.TrimEnd()}");

                // 發送命令（不等待回應）
                var sendTask = _transport.SendCommandAsync(command);
                sendTask.Wait();

                _logger.Debug($"UART 寫入成功：位址=0x{addressHex}, 值=0x{valueHex}");
            }
            catch (Exception ex)
            {
                _logger.Error($"UART 寫入暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 連接到硬體（由傳輸層管理）
        /// </summary>
        public bool Connect()
        {
            return _transport.Connect();
        }

        /// <summary>
        /// 斷開連接（由傳輸層管理）
        /// </summary>
        public void Disconnect()
        {
            _transport.Disconnect();
        }

        /// <summary>
        /// 發送命令並讀取回應
        /// </summary>
        private async Task<string> SendCommandAndReadResponseAsync(string command)
        {
            // 發送命令
            await _transport.SendCommandAsync(command);

            // 等待回應（使用較長的超時時間）
            var responseTask = _transport.ReceiveResponseAsync();

            // 使用 5 秒超時
            using var cts = new CancellationTokenSource(5000);
            var completedTask = await Task.WhenAny(responseTask, Task.Delay(-1, cts.Token));

            if (completedTask == responseTask)
            {
                return await responseTask;
            }
            else
            {
                throw new TimeoutException("等待 UART 回應超時");
            }
        }

        /// <summary>
        /// 解析讀取回應
        /// 支援兩種格式：
        /// - USB/HID：ADDR:VALUE 或 ERROR:message
        /// - USB/CDC：V:VALUE
        /// </summary>
        private uint ParseReadResponse(string response, string expectedAddress)
        {
            // 檢查錯誤回應
            if (response.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
            {
                string errorMsg = response.Substring(6).Trim();
                _logger.Error($"UART 讀取錯誤：{errorMsg}");
                throw new InvalidOperationException($"UART 讀取錯誤：{errorMsg}");
            }

            // 解析回應
            var parts = response.Split(':');
            if (parts.Length < 2)
            {
                _logger.Error($"UART 回應格式錯誤：{response}");
                throw new InvalidOperationException($"UART 回應格式錯誤：{response}");
            }

            // 判斷回應格式
            string valueStr;
            if (parts[0].Trim().Equals("V", StringComparison.OrdinalIgnoreCase))
            {
                // USB/CDC 格式：V:VALUE
                valueStr = parts[1].Trim();
            }
            else
            {
                // USB/HID 格式：ADDR:VALUE
                valueStr = parts[1].Trim();
            }

            // 解析十六進位值
            if (!uint.TryParse(valueStr, System.Globalization.NumberStyles.HexNumber, null, out uint value))
            {
                _logger.Error($"無法解析 UART 回應值：{valueStr}");
                throw new InvalidOperationException($"無法解析 UART 回應值：{valueStr}");
            }

            return value;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _operationLock?.Dispose();
            _disposed = true;
            // ITransportLayer 由 DI 容器管理，不在此處釋放
        }
    }
}
