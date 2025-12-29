using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// UART 協議服務（UART over HID）
    /// 實現 UART over HID 協議並透過 ITransportLayer 進行通訊
    ///
    /// 協議格式：
    /// - 配置 UART: UART:config:[baud]:[parity]:[stop]\n
    /// - 初始化 UART: UART:deinit\n + UART:handle:0\n + UART:init:[baud]:[parity]:[stop]\n
    /// - 寫入 Binary: UART:setb:[byte_count]\n[hex_string]\n
    /// - 反初始化: UART:deinit\n
    ///
    /// 暫存器讀寫命令透過 UART:setb 格式發送：
    /// - 讀取: R:ADDR\n
    /// - 寫入: W:ADDR:VALUE\n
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
        /// UART 鮑率（bps）
        /// </summary>
        public uint BaudRate { get; set; } = 9600;

        /// <summary>
        /// 校驗位（0=None, 1=Odd, 2=Even）
        /// </summary>
        public int Parity { get; set; } = 0;

        /// <summary>
        /// 停止位（0=1 stop bit, 1=2 stop bits）
        /// </summary>
        public int StopBits { get; set; } = 0;

        /// <summary>
        /// 預設讀取延遲時間（毫秒）
        /// </summary>
        public int DefaultReadDelay { get; set; } = 10;

        /// <summary>
        /// 預設寫入延遲時間（毫秒）
        /// </summary>
        public int DefaultWriteDelay { get; set; } = 5;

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
        /// 配置 UART 參數（不重新初始化）
        /// 協議格式：UART:config:[baud]:[parity]:[stop]\n
        /// </summary>
        /// <param name="baudRate">鮑率（bps）</param>
        /// <param name="parity">校驗位（0=None, 1=Odd, 2=Even）</param>
        /// <param name="stopBits">停止位（0=1 bit, 1=2 bits）</param>
        public async Task ConfigAsync(uint baudRate, int parity = 0, int stopBits = 0)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法配置 UART");
                throw new InvalidOperationException("傳輸層未連接");
            }

            await _operationLock.WaitAsync();
            try
            {
                // 更新屬性
                BaudRate = baudRate;
                Parity = parity;
                StopBits = stopBits;

                // 組合命令：UART:config:[baud]:[parity]:[stop]\n
                string command = $"UART:config:{baudRate}:{parity}:{stopBits}\n";
                _logger.Debug($"發送 UART 配置命令：{command.TrimEnd()}");

                await _transport.SendCommandAsync(command);

                _logger.Information($"UART 配置成功：鮑率={baudRate}, 校驗位={parity}, 停止位={stopBits}");
            }
            catch (Exception ex)
            {
                _logger.Error($"配置 UART 時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 完整初始化 UART（包含反初始化和清除 handle）
        /// 協議格式：
        /// UART:deinit\n
        /// UART:handle:0\n
        /// UART:init:[baud]:[parity]:[stop]\n
        /// </summary>
        /// <param name="baudRate">鮑率（bps）</param>
        /// <param name="parity">校驗位（0=None, 1=Odd, 2=Even）</param>
        /// <param name="stopBits">停止位（0=1 bit, 1=2 bits）</param>
        public async Task InitAsync(uint baudRate, int parity = 0, int stopBits = 0)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法初始化 UART");
                throw new InvalidOperationException("傳輸層未連接");
            }

            await _operationLock.WaitAsync();
            try
            {
                // 更新屬性
                BaudRate = baudRate;
                Parity = parity;
                StopBits = stopBits;

                // 組合初始化命令序列
                string deinitCommand = "UART:deinit\n";
                string handleCommand = "UART:handle:0\n";
                string initCommand = $"UART:init:{baudRate}:{parity}:{stopBits}\n";

                _logger.Debug("發送 UART 初始化序列：deinit -> handle:0 -> init");

                // 發送反初始化
                await _transport.SendCommandAsync(deinitCommand);
                await Task.Delay(10);

                // 清除 handle
                await _transport.SendCommandAsync(handleCommand);
                await Task.Delay(10);

                // 發送初始化
                await _transport.SendCommandAsync(initCommand);

                _logger.Information($"UART 初始化成功：鮑率={baudRate}, 校驗位={parity}, 停止位={stopBits}");
            }
            catch (Exception ex)
            {
                _logger.Error($"初始化 UART 時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 反初始化 UART
        /// 協議格式：UART:deinit\n
        /// </summary>
        public async Task DeinitAsync()
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法反初始化 UART");
                return;
            }

            await _operationLock.WaitAsync();
            try
            {
                string command = "UART:deinit\n";
                _logger.Debug("發送 UART 反初始化命令");

                await _transport.SendCommandAsync(command);

                _logger.Information("UART 反初始化成功");
            }
            catch (Exception ex)
            {
                _logger.Error($"反初始化 UART 時發生錯誤：{ex.Message}");
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 異步讀取暫存器
        /// 使用 UART:setb 格式發送讀取命令（M8xxx 指令格式：R[Addr]）
        /// 協議格式：UART:setb:[byte_count]\n[hex_string]\n
        /// </summary>
        public async Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法讀取暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                // 建立 M8xxx 讀取命令（格式：R[Addr]）
                string addressHex = address.ToString($"X{addressHexDigits}");
                string m8xxxCommand = $"R{addressHex}";

                _logger.Debug($"發送 UART 讀取命令：{m8xxxCommand}");

                // 使用 UART:setb 格式發送命令並讀取回應（完全異步）
                byte[]? responseData = await WriteByteStringAndReadAsync(m8xxxCommand, DefaultReadDelay);

                if (responseData == null || responseData.Length == 0)
                {
                    throw new InvalidOperationException("UART 讀取暫存器超時或無回應");
                }

                // 解析回應資料（假設回傳的是值的 bytes）
                uint value = BytesToUInt(responseData);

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
        /// 異步寫入暫存器
        /// 使用 UART:setb 格式發送寫入命令（M8xxx 指令格式：A0[Addr][Data]）
        /// 協議格式：UART:setb:[byte_count]\n[hex_string]\n
        /// </summary>
        public async Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法寫入暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                // 建立 M8xxx 寫入命令（格式：A0[Addr][Data]）
                string addressHex = address.ToString($"X{addressHexDigits}");
                string valueHex = value.ToString($"X{valueHexDigits}");
                string m8xxxCommand = $"A0{addressHex}{valueHex}";

                _logger.Debug($"發送 UART 寫入命令：{m8xxxCommand}");

                // 使用 UART:setb 格式發送命令（完全異步）
                await WriteByteStringAsync(m8xxxCommand);

                // 延遲以確保寫入完成
                await Task.Delay(DefaultWriteDelay, cancellationToken);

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
        /// 異步連接到硬體（由傳輸層管理）
        /// </summary>
        public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
            return await _transport.ConnectAsync(cancellationToken);
        }

        /// <summary>
        /// 異步斷開連接（由傳輸層管理）
        /// </summary>
        public async Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            await _transport.DisconnectAsync(cancellationToken);
        }

        /// <summary>
        /// 異步讀取多個暫存器（優化版：循序讀取到 buffer，減少鎖定開銷）
        /// </summary>
        public async Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法讀取多個暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            if (count <= 0)
            {
                return Array.Empty<uint>();
            }

            await _operationLock.WaitAsync(cancellationToken);
            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                _logger.Debug($"UART 批次讀取: 起始位址=0x{startAddress.ToString($"X{addressHexDigits}")}, 數量={count}");

                // 建立 buffer 儲存讀取的值
                uint[] buffer = new uint[count];

                // 循序讀取所有暫存器到 buffer
                for (int i = 0; i < count; i++)
                {
                    uint address = startAddress + (uint)i;
                    string addressHex = address.ToString($"X{addressHexDigits}");
                    string m8xxxCommand = $"R{addressHex}";

                    // 使用 UART:setb 格式發送命令並讀取回應
                    byte[]? responseData = await WriteByteStringAndReadAsync(m8xxxCommand, DefaultReadDelay);

                    if (responseData == null || responseData.Length == 0)
                    {
                        _logger.Warning($"UART 批次讀取失敗: 位址=0x{addressHex} 無回應");
                        throw new InvalidOperationException($"UART 讀取暫存器 0x{addressHex} 超時或無回應");
                    }

                    // 解析回應資料並存入 buffer
                    buffer[i] = BytesToUInt(responseData);
                    _logger.Debug($"  [批次讀取] 0x{addressHex} = 0x{buffer[i].ToString($"X{valueHexDigits}")}");
                }

                _logger.Debug($"UART 批次讀取完成: 成功讀取 {count} 個暫存器");
                return buffer;
            }
            catch (Exception ex)
            {
                _logger.Error($"UART 批次讀取暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 異步寫入多個暫存器（使用 Task.WhenAll 並行寫入）
        /// </summary>
        public async Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
        {
            var tasks = values.Select((value, i) =>
                WriteRegisterAsync(startAddress + (uint)i, value, cancellationToken));

            await Task.WhenAll(tasks);

            _logger.Debug($"UART 多位元組寫入：起始=0x{startAddress:X}, 數量={values.Length}");
        }

        /// <summary>
        /// 異步讀取位址範圍內的所有暫存器
        /// </summary>
        public async Task<Dictionary<uint, uint>> ReadRegisterRangeAsync(uint startAddress, uint endAddress, CancellationToken cancellationToken = default)
        {
            var result = new Dictionary<uint, uint>();
            var addresses = Enumerable.Range(0, (int)(endAddress - startAddress + 1))
                .Select(i => startAddress + (uint)i)
                .ToList();

            var tasks = addresses.Select(async address =>
            {
                var value = await ReadRegisterAsync(address, cancellationToken);
                return (address, value);
            });

            var results = await Task.WhenAll(tasks);

            foreach (var (address, value) in results)
            {
                result[address] = value;
            }

            int count = (int)(endAddress - startAddress + 1);
            _logger.Debug($"UART 範圍讀取：0x{startAddress:X}-0x{endAddress:X}，共 {count} 個暫存器");

            return result;
        }

        /// <summary>
        /// 寫入 Hex 字串（使用 UART:setb 格式）
        /// 協議格式：UART:setb:[byte_count]\n[hex_string]\n
        /// </summary>
        /// <param name="hexString">Hex 字串（如 "AABBCCDD"）</param>
        private async Task WriteByteStringAsync(string hexString)
        {
            try
            {
                // 移除空格並轉大寫
                hexString = hexString.Replace(" ", "").Replace("\n", "").Replace("\r", "").ToUpper();

                // 計算位元組數
                int byteCount = hexString.Length / 2;

                // 組合命令：UART:setb:[byte_count]\n[hex_string]\n
                string command = $"UART:setb:{byteCount}\n{hexString}\n";

                _logger.Debug($"發送 UART:setb 命令：byte_count={byteCount}, data={hexString}");

                // 發送命令
                await _transport.SendCommandAsync(command);
            }
            catch (Exception ex)
            {
                _logger.Error($"寫入 UART byte string 時發生錯誤：{ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 寫入 Hex 字串並讀取回應（查詢操作）
        /// 使用 UART:setb 格式發送命令，然後讀取資料佇列
        /// </summary>
        /// <param name="hexString">要發送的 Hex 字串</param>
        /// <param name="delayMs">延遲時間（毫秒）</param>
        /// <returns>接收到的資料 byte 陣列</returns>
        private async Task<byte[]?> WriteByteStringAndReadAsync(string hexString, int delayMs = 10)
        {
            try
            {
                // 發送命令
                await WriteByteStringAsync(hexString);

                // 延遲等待回應
                await Task.Delay(delayMs);

                // 從傳輸層接收資料
                // 注意：這裡假設傳輸層有資料佇列機制，實際實作需要根據傳輸層API調整
                using var cts = new CancellationTokenSource(delayMs + 1000);
                var dataTask = _transport.ReceiveDataAsync();
                var completedTask = await Task.WhenAny(dataTask, Task.Delay(-1, cts.Token));

                if (completedTask == dataTask)
                {
                    return await dataTask;
                }
                else
                {
                    _logger.Warning("UART 查詢操作超時");
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"UART 查詢操作時發生錯誤：{ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 將 byte 陣列轉換為 uint（小端序）
        /// </summary>
        private uint BytesToUInt(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return 0;

            uint value = 0;
            int count = Math.Min(bytes.Length, 4); // uint 最多 4 bytes

            for (int i = 0; i < count; i++)
            {
                value |= (uint)(bytes[i] << (i * 8));
            }

            return value;
        }

        /// <summary>
        /// 將 uint 轉換為 byte 陣列（小端序）
        /// </summary>
        private byte[] UIntToBytes(uint value, int byteCount)
        {
            byte[] bytes = new byte[byteCount];

            for (int i = 0; i < byteCount && i < 4; i++)
            {
                bytes[i] = (byte)((value >> (i * 8)) & 0xFF);
            }

            return bytes;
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
