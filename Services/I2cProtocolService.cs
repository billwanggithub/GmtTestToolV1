using System;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// I2C 協議服務
    /// 實現 I2C 協議並透過 ITransportLayer 進行通訊
    /// </summary>
    public class I2cProtocolService : IHardwareInterface
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private bool _disposed;

        /// <summary>
        /// I2C 設備地址（7位元或10位元）
        /// </summary>
        public byte DeviceAddress { get; set; } = 0x50;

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

        public I2cProtocolService(ITransportLayer transport, ILogger logger)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 讀取暫存器
        /// 協議格式：I2C_READ:DEVICE_ADDR:REG_ADDR\n
        /// 回應格式：VALUE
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

                // 建立 I2C 讀取命令（格式：I2C_READ:DEVICE_ADDR:REG_ADDR\n）
                string deviceAddrHex = DeviceAddress.ToString("X2");
                string regAddrHex = address.ToString($"X{addressHexDigits}");
                string command = $"I2C_READ:{deviceAddrHex}:{regAddrHex}\n";

                _logger.Debug($"發送 I2C 讀取命令：{command.TrimEnd()}");

                // 發送命令並讀取回應
                var responseTask = SendCommandAndReadResponseAsync(command);
                responseTask.Wait();
                string response = responseTask.Result;

                // 解析回應
                uint value = ParseReadResponse(response);

                string valueHex = value.ToString($"X{valueHexDigits}");
                _logger.Debug($"I2C 讀取成功：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 值=0x{valueHex}");
                return value;
            }
            catch (Exception ex)
            {
                _logger.Error($"I2C 讀取暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 寫入暫存器
        /// 協議格式：I2C_WRITE:DEVICE_ADDR:REG_ADDR:VALUE\n
        /// 回應格式：OK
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

                // 建立 I2C 寫入命令（格式：I2C_WRITE:DEVICE_ADDR:REG_ADDR:VALUE\n）
                string deviceAddrHex = DeviceAddress.ToString("X2");
                string regAddrHex = address.ToString($"X{addressHexDigits}");
                string valueHex = value.ToString($"X{valueHexDigits}");
                string command = $"I2C_WRITE:{deviceAddrHex}:{regAddrHex}:{valueHex}\n";

                _logger.Debug($"發送 I2C 寫入命令：{command.TrimEnd()}");

                // 發送命令並等待確認
                var sendTask = SendCommandAndWaitConfirmationAsync(command);
                sendTask.Wait();

                _logger.Debug($"I2C 寫入成功：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 值=0x{valueHex}");
            }
            catch (Exception ex)
            {
                _logger.Error($"I2C 寫入暫存器時發生錯誤：{ex.Message}");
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
                throw new TimeoutException("等待 I2C 回應超時");
            }
        }

        /// <summary>
        /// 發送命令並等待確認
        /// </summary>
        private async Task SendCommandAndWaitConfirmationAsync(string command)
        {
            // 發送命令
            await _transport.SendCommandAsync(command);

            // 等待確認
            var responseTask = _transport.ReceiveResponseAsync();

            // 使用 5 秒超時
            using var cts = new CancellationTokenSource(5000);
            var completedTask = await Task.WhenAny(responseTask, Task.Delay(-1, cts.Token));

            if (completedTask == responseTask)
            {
                string response = await responseTask;
                if (!response.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.Error($"I2C 寫入失敗，收到回應：{response}");
                    throw new InvalidOperationException($"I2C 寫入失敗：{response}");
                }
            }
            else
            {
                throw new TimeoutException("等待 I2C 確認超時");
            }
        }

        /// <summary>
        /// 解析讀取回應
        /// 回應格式：VALUE（十六進位）
        /// </summary>
        private uint ParseReadResponse(string response)
        {
            // 檢查錯誤回應
            if (response.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
            {
                string errorMsg = response.Substring(6).Trim();
                _logger.Error($"I2C 讀取錯誤：{errorMsg}");
                throw new InvalidOperationException($"I2C 讀取錯誤：{errorMsg}");
            }

            // 解析十六進位值
            string valueStr = response.Trim();
            if (!uint.TryParse(valueStr, System.Globalization.NumberStyles.HexNumber, null, out uint value))
            {
                _logger.Error($"無法解析 I2C 回應值：{valueStr}");
                throw new InvalidOperationException($"無法解析 I2C 回應值：{valueStr}");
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
