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
    public class UartOverHidService : IUartProtocolService
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        private readonly UsbDeviceManager _usbDeviceManager;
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
        /// 預設讀取超時時間（毫秒）
        /// </summary>
        public int DefaultReadTimeout { get; set; } = 2000;

        /// <summary>
        /// 預設寫入超時時間（毫秒）
        /// </summary>
        public int DefaultWriteTimeout { get; set; } = 1000;

        /// <summary>
        /// 是否已連接
        /// </summary>
        public bool IsConnected => _transport.IsConnected;

        /// <summary>
        /// 數據接收事件
        /// </summary>
#pragma warning disable 0067
        public event EventHandler<byte[]>? DataReceived;
#pragma warning restore 0067

        /// <summary>
        /// 是否啟用自動讀取 (HID 模式下目前由 Transport 層監聽事件)
        /// </summary>
        public bool IsAutoReadEnabled { get; set; }

        public UartOverHidService(ITransportLayer transport, ILogger logger, UsbDeviceManager usbDeviceManager)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
        }

        private bool IsBootDevice()
        {
            return _usbDeviceManager.ConnectedDeviceName?.Equals("Boot", StringComparison.OrdinalIgnoreCase) == true;
        }

        /// <summary>
        /// 配置 UART 參數（不重新初始化）
        /// 協議格式：UART:config:[baud]:[parity]:[stop]\n
        /// </summary>
        public async Task ConfigureAsync(uint baud, int parity, int stops)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法配置 UART");
                throw new InvalidOperationException("傳輸層未連接");
            }

            if (IsBootDevice())
            {
                _logger.Warning("裝置處於 Boot 模式，略過 UART 配置命令");
                return;
            }

            if (!await _operationLock.WaitAsync(5000))
            {
                throw new TimeoutException("取得 UART 資源鎖定超時，硬體可能正在忙碌中。");
            }

            try
            {
                // 更新屬性
                BaudRate = baud;
                Parity = parity;
                StopBits = stops;

                // 組合命令：UART:config:[baud]:[parity]:[stop]\n
                string command = $"UART:config:{baud}:{parity}:{stops}\n";
                _logger.Debug($"發送 UART 配置命令：{command.TrimEnd()}");

                await _transport.SendCommandAsync(command);

                _logger.Information($"UART 配置成功：鮑率={baud}, 校驗位={parity}, 停止位={stops}");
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
        /// 初始化 UART
        /// 協議格式：UART:init:[baud]:[parity]:[stop]\n
        /// </summary>
        public async Task InitializeAsync(uint baud, int parity, int stops)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法初始化 UART");
                throw new InvalidOperationException("傳輸層未連接");
            }

            if (IsBootDevice())
            {
                _logger.Warning("裝置處於 Boot 模式，略過 UART 初始化命令");
                return;
            }

            if (!await _operationLock.WaitAsync(5000))
            {
                throw new TimeoutException("取得 UART 資源鎖定超時，硬體可能正在忙碌中。");
            }

            try
            {
                // 更新屬性
                BaudRate = baud;
                Parity = parity;
                StopBits = stops;

                // 組合初始化命令
                string initCommand = $"UART:init:{baud}:{parity}:{stops}\n";
                _logger.Debug($"發送 UART 初始化命令：{initCommand.TrimEnd()}");

                await _transport.SendCommandAsync(initCommand);

                _logger.Information($"UART 初始化成功：鮑率={baud}, 校驗位={parity}, 停止位={stops}");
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
        public async Task DeinitializeAsync()
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法反初始化 UART");
                return;
            }

            if (IsBootDevice())
            {
                return; // Boot 模式略過
            }

            if (!await _operationLock.WaitAsync(5000))
            {
                _logger.Warning("取得 UART 資源鎖定超時");
                return;
            }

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
        /// 選擇作用的 UART 端口 (0: UART1, 1: UART2)
        /// 協議格式：UART:select:[port]\n
        /// </summary>
        public async Task SelectPortAsync(int port)
        {
            if (!IsConnected) return;

            if (!await _operationLock.WaitAsync(5000)) return;

            try
            {
                string command = $"UART:select:{port}\n";
                await _transport.SendCommandAsync(command);
                _logger.Debug($"切換 UART 端口為: {port}");
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 發送二進制資料 (Hex String)
        /// 協議格式：UART:setb:[byte_count]\n[hex_string]\n
        /// </summary>
        public async Task SendBinaryDataAsync(string hexString)
        {
            if (!IsConnected) return;

            if (!await _operationLock.WaitAsync(5000)) return;

            try
            {
                await WriteByteStringAsync(hexString);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 發送原始文字資料
        /// 協議格式：UART:set:[byte_count]\n[data]\n
        /// </summary>
        public async Task SendRawDataAsync(string data)
        {
            if (!IsConnected) return;

            if (!await _operationLock.WaitAsync(5000)) return;

            try
            {
                int byteCount = Encoding.ASCII.GetByteCount(data);
                string command = $"UART:set:{byteCount}\n{data}\n";
                await _transport.SendCommandAsync(command);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 設定 IO 極性 (0: Normal, 1: Inverted)
        /// 協議格式：UART:polarity:[mode]\n
        /// </summary>
        public async Task SetPolarityAsync(int mode)
        {
            if (!IsConnected) return;

            if (!await _operationLock.WaitAsync(5000)) return;

            try
            {
                string command = $"UART:polarity:{mode}\n";
                await _transport.SendCommandAsync(command);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 控制 ISP 電源 (0: Off, 1: On)
        /// 協議格式：UART:isppwr:[state]\n
        /// </summary>
        public async Task SetIspPowerAsync(bool state)
        {
            if (!IsConnected) return;

            if (!await _operationLock.WaitAsync(5000)) return;

            try
            {
                int val = state ? 1 : 0;
                string command = $"UART:isppwr:{val}\n";
                await _transport.SendCommandAsync(command);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 啟動/關閉 Console 模式
        /// 協議格式：UART:console:[port]:[enable]\n
        /// </summary>
        public async Task SetConsoleModeAsync(int port, bool enable)
        {
            if (!IsConnected) return;

            if (!await _operationLock.WaitAsync(5000)) return;

            try
            {
                int val = enable ? 1 : 0;
                string command = $"UART:console:{port}:{val}\n";
                await _transport.SendCommandAsync(command);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 設定 CDC 輸出格式 (0: NONE, 1: BIN, 2: TEXT)
        /// 協議格式：UART:format:[mode]\n
        /// </summary>
        public async Task SetOutputFormatAsync(int mode)
        {
            if (!IsConnected) return;

            if (!await _operationLock.WaitAsync(5000)) return;

            try
            {
                string command = $"UART:format:{mode}\n";
                await _transport.SendCommandAsync(command);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        public Task SetDtrAsync(bool state)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        /// 配置 UART 參數（舊介面相容）
        /// </summary>
        [Obsolete("請改用 ConfigureAsync")]
        public async Task ConfigAsync(uint baudRate, int parity = 0, int stopBits = 0)
        {
            await ConfigureAsync(baudRate, parity, stopBits);
        }

        /// <summary>
        /// 初始化 UART（舊介面相容）
        /// </summary>
        [Obsolete("請改用 InitializeAsync")]
        public async Task InitAsync(uint baudRate, int parity = 0, int stopBits = 0)
        {
            await InitializeAsync(baudRate, parity, stopBits);
        }

        /// <summary>
        /// 反初始化 UART（舊介面相容）
        /// </summary>
        [Obsolete("請改用 DeinitializeAsync")]
        public async Task DeinitAsync()
        {
            await DeinitializeAsync();
        }

        /// <summary>
        /// 異步讀取單一暫存器
        /// 使用 UART:setb 格式發送讀取命令（M8xxx 指令格式：R[Addr]）
        /// 協議格式：UART:setb:[byte_count]\n[hex_string]\n
        /// </summary>
        public async Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
        {
            // 使用批次讀取，count = 1
            var results = await ReadMultipleRegistersAsync(address, 1, cancellationToken);
            return results[0];
        }

        /// <summary>
        /// 異步寫入單一暫存器
        /// 使用 UART:setb 格式發送寫入命令（M8xxx 指令格式：A0[Addr][Data]）
        /// 協議格式：UART:setb:[byte_count]\n[hex_string]\n
        /// </summary>
        public async Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
        {
            // 使用批次寫入，count = 1
            await WriteMultipleRegistersAsync(address, new[] { value }, cancellationToken);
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
        /// 異步讀取多個暫存器（使用批次命令：R[Addr][Count][Bytes]）
        /// 協議格式：UART:setb:[byte_count]\n[R[Addr][Count][Bytes]]\n
        /// 範例：R00040004 = 從 0x00 讀取 4 個位元組（4 個暫存器）
        /// </summary>
        public async Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法讀取多個暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            if (IsBootDevice())
            {
                _logger.Warning("裝置處於 Boot 模式，略過讀取操作");
                return Array.Empty<uint>();
            }

            if (count <= 0)
            {
                return Array.Empty<uint>();
            }

            if (!await _operationLock.WaitAsync(5000, cancellationToken))
            {
                throw new TimeoutException("取得 UART 資源鎖定超時，批次讀取操作已中止。");
            }

            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);
                int bytesPerRegister = (int)Math.Ceiling(ValueSize / 8.0);

                // 計算總共要讀取的位元組數
                int totalBytes = count * bytesPerRegister;

                string startAddrHex = startAddress.ToString($"X{addressHexDigits}");
                _logger.Debug($"UART 批次讀取: 起始位址=0x{startAddrHex}, 暫存器數量={count}, 總位元組數={totalBytes}");

                // 建立 M8xxx 批次讀取命令（格式：R[Addr][Count][Bytes]）
                // 範例：R00040004 = 從 0x00 讀取 0x04 個位元組
                string addressHex = startAddress.ToString($"X{addressHexDigits}");
                string countHex = count.ToString("X2");  // Count 佔 2 位十六進位（最多 255）
                string bytesHex = totalBytes.ToString("X4");  // Bytes 佔 4 位十六進位
                string m8xxxCommand = $"R{addressHex}{countHex}{bytesHex}";

                _logger.Debug($"發送 UART 批次讀取命令：{m8xxxCommand}");

                // 使用 UART:setb 格式發送命令並讀取回應
                byte[]? responseData = await WriteByteStringAndReadAsync(m8xxxCommand, DefaultReadDelay * count);

                if (responseData == null || responseData.Length == 0)
                {
                    _logger.Error($"UART 批次讀取失敗：位址=0x{addressHex}, 數量={count}, 無回應");
                    throw new InvalidOperationException($"UART 批次讀取暫存器超時或無回應");
                }

                // 檢查回應資料長度
                if (responseData.Length < totalBytes)
                {
                    _logger.Warning($"UART 批次讀取回應資料不足：預期 {totalBytes} bytes，實際 {responseData.Length} bytes");
                }

                // 解析批次讀取回應（將位元組陣列分割為多個暫存器值）
                uint[] results = ParseBatchReadResponse(responseData, count, bytesPerRegister, valueHexDigits);

                _logger.Information($"UART 批次讀取完成：起始位址=0x{addressHex}, 成功讀取 {results.Length} 個暫存器");

                // 記錄每個暫存器的值（調試模式）
                for (int i = 0; i < results.Length; i++)
                {
                    uint address = startAddress + (uint)i;
                    string addrHex = address.ToString($"X{addressHexDigits}");
                    string valHex = results[i].ToString($"X{valueHexDigits}");
                    _logger.Debug($"  [批次讀取] 0x{addrHex} = 0x{valHex}");
                }

                // 讀取後延遲
                await Task.Delay(DefaultReadDelay, cancellationToken);

                return results;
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
        /// 解析批次讀取回應資料
        /// </summary>
        /// <param name="responseData">回應的位元組陣列</param>
        /// <param name="registerCount">暫存器數量</param>
        /// <param name="bytesPerRegister">每個暫存器的位元組數</param>
        /// <param name="valueHexDigits">值的十六進位位數（用於日誌）</param>
        /// <returns>暫存器值陣列</returns>
        private uint[] ParseBatchReadResponse(byte[] responseData, int registerCount, int bytesPerRegister, int valueHexDigits)
        {
            uint[] results = new uint[registerCount];

            for (int i = 0; i < registerCount; i++)
            {
                int startIndex = i * bytesPerRegister;
                int length = Math.Min(bytesPerRegister, responseData.Length - startIndex);

                if (length <= 0)
                {
                    _logger.Warning($"批次讀取回應解析：暫存器 #{i} 資料不足，設為 0");
                    results[i] = 0;
                    continue;
                }

                // 提取該暫存器的位元組
                byte[] registerBytes = new byte[length];
                Array.Copy(responseData, startIndex, registerBytes, 0, length);

                // 轉換為 uint
                results[i] = BytesToUInt(registerBytes);

                string valHex = results[i].ToString($"X{valueHexDigits}");
                _logger.Debug($"  解析暫存器 #{i}: bytes={BitConverter.ToString(registerBytes)}, value=0x{valHex}");
            }

            return results;
        }

        /// <summary>
        /// 異步寫入多個暫存器（使用批次命令：A0[Addr][Data1][Data2]...）
        /// 協議格式：UART:setb:[byte_count]\n[A0[Addr][Data1][Data2]...]\n
        /// 範例：A000123456 = 從 0x00 寫入 0x12, 0x34, 0x56（3 個暫存器）
        /// </summary>
        public async Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法寫入多個暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            if (IsBootDevice())
            {
                _logger.Warning("裝置處於 Boot 模式，略過寫入操作");
                return;
            }

            if (values == null || values.Length == 0)
            {
                _logger.Warning("UART 批次寫入：值陣列為空，忽略操作");
                return;
            }

            if (!await _operationLock.WaitAsync(5000, cancellationToken))
            {
                throw new TimeoutException("取得 UART 資源鎖定超時，批次寫入操作已中止。");
            }

            try
            {
                // 計算顯示位數（十六進位字元數）
                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);

                string startAddrHex = startAddress.ToString($"X{addressHexDigits}");
                _logger.Debug($"UART 批次寫入: 起始位址=0x{startAddrHex}, 暫存器數量={values.Length}");

                // 建立 M8xxx 批次寫入命令（格式：A0[Addr][Data1][Data2]...）
                // 範例：A000123456 = 從 0x00 寫入 0x12, 0x34, 0x56
                StringBuilder commandBuilder = new StringBuilder();
                commandBuilder.Append("A0");  // 寫入命令前綴
                commandBuilder.Append(startAddress.ToString($"X{addressHexDigits}"));  // 起始位址

                // 附加所有暫存器值
                foreach (var value in values)
                {
                    commandBuilder.Append(value.ToString($"X{valueHexDigits}"));
                }

                string m8xxxCommand = commandBuilder.ToString();

                _logger.Debug($"發送 UART 批次寫入命令：{m8xxxCommand}");

                // 記錄每個暫存器的值（調試模式）
                for (int i = 0; i < values.Length; i++)
                {
                    uint address = startAddress + (uint)i;
                    string addrHex = address.ToString($"X{addressHexDigits}");
                    string valHex = values[i].ToString($"X{valueHexDigits}");
                    _logger.Debug($"  [批次寫入] 0x{addrHex} = 0x{valHex}");
                }

                // 使用 UART:setb 格式發送命令
                await WriteByteStringAsync(m8xxxCommand);

                // 寫入後延遲
                await Task.Delay(DefaultWriteDelay, cancellationToken);

                string finalAddrHex = startAddress.ToString($"X{addressHexDigits}");
                _logger.Information($"UART 批次寫入完成：起始位址=0x{finalAddrHex}, 成功寫入 {values.Length} 個暫存器");
            }
            catch (Exception ex)
            {
                _logger.Error($"UART 批次寫入暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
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
                using var cts = new CancellationTokenSource(delayMs + DefaultReadTimeout); // 使用設定的超時時間
                
                try 
                {
                    Task<byte[]> dataTask;
                    if (_transport is UsbHidTransport hidTransport)
                    {
                         // 如果是 HID 傳輸，明確使用 UART 資料接收方法
                         dataTask = hidTransport.ReceiveUartDataAsync(cts.Token);
                    }
                    else
                    {
                         // 其他傳輸方式（如 CDC）直接使用標準接收
                         dataTask = _transport.ReceiveDataAsync(cts.Token);
                    }

                    return await dataTask;
                }
                catch (OperationCanceledException)
                {
                    _logger.Warning("UART 查詢操作超時 (Cancelled)");
                    return null;
                }
                catch (TimeoutException ex)
                {
                    _logger.Warning($"UART 查詢操作超時 (Transport Timeout): {ex.Message}");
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

        /// <summary>
        /// 發送位元組陣列
        /// </summary>
        public async Task SendBytesAsync(byte[] data)
        {
            if (!IsConnected) return;
            if (!await _operationLock.WaitAsync(5000)) return;
            try
            {
                await _transport.SendDataAsync(data);
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 讀取目前快取的位元組 (HID 模式下通常直接從佇列讀取)
        /// </summary>
        public async Task<byte[]> ReadManualAsync()
        {
            try
            {
                return await _transport.ReceiveDataAsync();
            }
            catch
            {
                return Array.Empty<byte>();
            }
        }

        public void ClearBuffer()
        {
            // HID 模式下通常不需要手動清除，傳輸層會處理佇列
        }

        /// <summary>
        /// 讀取字串直到遇見終止符
        /// </summary>
        public async Task<string> ReceiveStringAsync(string terminator, TimeSpan timeout)
        {
            using var cts = new CancellationTokenSource(timeout);
            StringBuilder sb = new StringBuilder();
            while (!cts.IsCancellationRequested)
            {
                byte[] data = await _transport.ReceiveDataAsync(cts.Token);
                if (data != null && data.Length > 0)
                {
                    sb.Append(Encoding.UTF8.GetString(data));
                    if (sb.ToString().Contains(terminator)) return sb.ToString();
                }
            }
            throw new TimeoutException("等待回應超時");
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
