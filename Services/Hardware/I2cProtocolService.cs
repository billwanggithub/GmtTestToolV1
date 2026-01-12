using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// I2C 協議服務（I2C over HID）
    /// 實現 I2C over HID 協議並透過 ITransportLayer 進行通訊
    ///
    /// 協議格式：
    /// - 初始化時鐘: I2C:init:{clock}\n
    /// - 寫入（Binary）: I2C:setb:dd:addr:count:timeout\n[Binary Data]
    /// - 寫入（String）: I2C:sets:dd:addr:count:timeout\nHEXSTRING\n
    /// - 讀取: I2C:get?:dd:addr:count:timeout\n
    /// - 狀態檢查: I2C:ready?:rw:dd\n
    /// </summary>
    public class I2cProtocolService : II2cService
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
        private bool _disposed;

        /// <summary>
        /// 單次讀取的最大位元組數（避免超過 USB HID 64 bytes 限制）
        /// 保留一些空間給 header 和 status
        /// </summary>
        private const int MaxBytesPerRead = 32;

        /// <summary>
        /// I2C 設備地址（8位元，包含讀寫位元）
        /// 例如：7位元地址 0x50 → 8位元寫入地址 0xA0 (0x50 << 1)
        /// </summary>
        public byte DeviceAddress { get; set; } = 0xA0;

        /// <summary>
        /// 位址寬度（位元數）：8 或 16
        /// </summary>
        public uint AddressSize { get; set; } = 8;

        /// <summary>
        /// 數值寬度（位元數）
        /// </summary>
        public uint ValueSize { get; set; } = 8;

        /// <summary>
        /// 預設讀取延遲時間（毫秒）
        /// 兩次讀取操作之間的間隔延遲
        /// </summary>
        public int DefaultReadDelay { get; set; } = 100;

        /// <summary>
        /// 預設讀取超時時間（毫秒）
        /// I2C 讀取命令中的超時參數（發送給 MCU）
        /// </summary>
        public int DefaultReadTimeout { get; set; } = 100;

        /// <summary>
        /// 預設寫入延遲時間（毫秒）
        /// 寫入完成後的延遲間隔
        /// </summary>
        public int DefaultWriteDelay { get; set; } = 100;

        /// <summary>
        /// 預設寫入超時時間（毫秒）
        /// I2C 寫入操作等待 ACK 的超時時間
        /// </summary>
        public int DefaultWriteTimeout { get; set; } = 1000;

        /// <summary>
        /// EEPROM 頁大小（bytes，用於頁寫入分割，預設 16）
        /// 多數 24Cxx EEPROM 使用 16 bytes 頁大小
        /// </summary>
        public int BytesPerPage { get; set; } = 16;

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
        /// 設定 I2C 時鐘頻率
        /// 協議格式：I2C:init:{clock}\n
        /// </summary>
        /// <param name="clock">時鐘頻率（Hz）</param>
        public async Task<bool> SetClockAsync(uint clock)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法設定時鐘");
                return false;
            }

            if (!await _operationLock.WaitAsync(5000))
            {
                _logger.Warning("取得 I2C 資源鎖定超時，硬體可能正在忙碌中。");
                return false;
            }

            try
            {
                string command = $"I2C:init:{clock}\n";
                _logger.Debug($"發送 I2C 初始化命令：{command.TrimEnd()}");

                await _transport.SendCommandAsync(command);
                _logger.Information($"I2C 時鐘設定為 {clock} Hz");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error($"設定 I2C 時鐘時發生錯誤：{ex.Message}");
                return false;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 檢查 I2C 裝置是否準備好（透過嘗試讀取 1 byte 達成）
        /// 協議格式：I2C:get?:dd:00:1\n
        /// </summary>
        /// <param name="isRead">此參數在目前實作中被忽略，統一使用讀取探測</param>
        /// <returns>準備狀態字串（"ACK" 或 "NACK"）</returns>
        public async Task<string?> IsDeviceReadyAsync(bool isRead = true)
        {
            if (!IsConnected) return null;

            if (!await _operationLock.WaitAsync(2000)) return null;

            try
            {
                // 使用 8-bit Hex 位址 (由 DeviceAddress 屬性提供)
                string deviceAddrHex = DeviceAddress.ToString("X2"); 
                // 使用 get? 讀取位址 0x00 的 1 byte 作為探測
                string command = $"I2C:get?:{deviceAddrHex}:00:1\n";

                _logger.Debug($"發送 I2C 探測指令：{command.TrimEnd()}");

                await _transport.SendCommandAsync(command);

                // 1. 等待狀態回應 (0xA1)
                using var cts = new CancellationTokenSource(500);
                string response = await _transport.ReceiveResponseAsync(cts.Token);
                string status = response.Trim();

                // 2. 如果成功，必須清理掉隨之而來的 0xB0 資料包
                if (status == "ACK")
                {
                    try
                    {
                        using var dataCts = new CancellationTokenSource(200);
                        await _transport.ReceiveDataAsync(dataCts.Token);
                    }
                    catch { /* 忽略清理時的超時 */ }
                }

                return status;
            }
            catch (Exception ex)
            {
                _logger.Error($"探測 I2C 裝置時發生錯誤：{ex.Message}");
                return "NACK";
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 異步讀取單一暫存器
        /// 協議格式：I2C:get?:dd:addr:count:delay\n
        /// 回應格式：byte[] + ACK/NAK 狀態
        /// </summary>
        public async Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
        {
            // 使用批次讀取，count = 1
            var results = await ReadMultipleRegistersAsync(address, 1, cancellationToken);
            return results[0];
        }

        /// <summary>
        /// 異步寫入單一暫存器
        /// 協議格式：I2C:setb:dd:addr:count:timeout\n[Binary Data]
        /// 回應格式：ACK/NAK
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
        /// 異步讀取多個暫存器（使用真正的批次讀取，單次命令讀取多個暫存器）
        /// 協議格式：I2C:get?:dd:addr:count:timeout\n（count 為總字節數）
        /// 自動分批以避免超過 USB HID 64 bytes 限制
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

            if (!await _operationLock.WaitAsync(5000, cancellationToken))
            {
                throw new TimeoutException("取得 I2C 資源鎖定超時，批次讀取操作已中止。");
            }

            try
            {
                // 計算相關參數
                bool addr16b = AddressSize > 8;
                int addressHexDigits = addr16b ? 4 : 2;
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);
                int bytesPerRegister = (int)Math.Ceiling(ValueSize / 8.0);
                int totalBytes = count * bytesPerRegister;

                // 檢查是否超過單次讀取限制
                int maxRegistersPerRead = MaxBytesPerRead / bytesPerRegister;

                if (count <= maxRegistersPerRead)
                {
                    // 單次讀取所有暫存器
                    var result = await ReadBatchDirectly(startAddress, count, totalBytes, addressHexDigits, valueHexDigits, bytesPerRegister);

                    // 讀取後延遲
                    await Task.Delay(DefaultReadDelay, cancellationToken);

                    return result;
                }
                else
                {
                    // 分批讀取
                    _logger.Debug($"I2C 批次讀取需分批：總數={count}, 每批最多={maxRegistersPerRead}");

                    var allValues = new List<uint>();
                    for (int offset = 0; offset < count; offset += maxRegistersPerRead)
                    {
                        int batchCount = Math.Min(maxRegistersPerRead, count - offset);
                        uint batchStartAddress = startAddress + (uint)offset;
                        int batchTotalBytes = batchCount * bytesPerRegister;

                        string batchAddrHex = batchStartAddress.ToString($"X{addressHexDigits}");
                        _logger.Debug($"讀取批次：位址 0x{batchAddrHex}，數量 {batchCount}");

                        var batchValues = await ReadBatchDirectly(
                            batchStartAddress, batchCount, batchTotalBytes,
                            addressHexDigits, valueHexDigits, bytesPerRegister);

                        allValues.AddRange(batchValues);

                        // 每批讀取之間添加延遲
                        await Task.Delay(DefaultReadDelay, cancellationToken);
                    }

                    string finalAddrHex = startAddress.ToString($"X{addressHexDigits}");
                    _logger.Information($"I2C 批次讀取完成：設備=0x{DeviceAddress:X2}, 起始=0x{finalAddrHex}, 總數={count}");
                    return allValues.ToArray();
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"I2C 批次讀取暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 直接執行批次讀取（不分批）
        /// </summary>
        private async Task<uint[]> ReadBatchDirectly(
            uint startAddress, int count, int totalBytes,
            int addressHexDigits, int valueHexDigits, int bytesPerRegister)
        {
            // 設備位址
            string deviceAddrHex = DeviceAddress.ToString("X2");

            // 暫存器位址（8-bit: XX, 16-bit: XXXX）
            string regAddrHex = startAddress.ToString($"X{addressHexDigits}");

            // 組合命令：I2C:get?:dd:addr:count:timeout\n（count 為總字節數，timeout 為讀取超時）
            string command = $"I2C:get?:{deviceAddrHex}:{regAddrHex}:{totalBytes}:{DefaultReadTimeout}\n";

            _logger.Debug($"發送 I2C 批次讀取命令：{command.TrimEnd()} (暫存器數={count})");

            // 發送命令並讀取回應
            var (data, status) = await ReadI2cDataAsync(command, totalBytes);

            // 檢查狀態
            if (status != "ACK" || data == null || data.Length == 0)
            {
                string errorMsg = $"I2C 批次讀取失敗：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 數量={count}, 狀態={status}";
                _logger.Error(errorMsg);
                throw new InvalidOperationException(errorMsg);
            }

            // 檢查回應資料長度
            if (data.Length < totalBytes)
            {
                _logger.Warning($"I2C 批次讀取回應資料不足：預期 {totalBytes} bytes，實際 {data.Length} bytes");
            }

            // 將位元組陣列分割為多個暫存器值
            uint[] results = new uint[count];
            for (int i = 0; i < count; i++)
            {
                int startIndex = i * bytesPerRegister;
                int length = Math.Min(bytesPerRegister, data.Length - startIndex);

                if (length <= 0)
                {
                    _logger.Warning($"I2C 批次讀取：暫存器 #{i} 資料不足，設為 0");
                    results[i] = 0;
                    continue;
                }

                // 提取該暫存器的位元組
                byte[] registerBytes = new byte[length];
                Array.Copy(data, startIndex, registerBytes, 0, length);

                // 轉換為 uint
                results[i] = BytesToUInt(registerBytes);

                uint address = startAddress + (uint)i;
                string addrHex = address.ToString($"X{addressHexDigits}");
                string valHex = results[i].ToString($"X{valueHexDigits}");
                _logger.Debug($"  [批次讀取] 0x{addrHex} = 0x{valHex}");
            }

            _logger.Debug($"I2C 批次讀取成功：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 讀取 {results.Length} 個暫存器");
            return results;
        }

        /// <summary>
        /// 異步寫入多個暫存器（使用真正的批次寫入，單次命令寫入多個暫存器）
        /// 協議格式：I2C:setb:dd:addr:count:timeout\n[Binary Data]（count 為總字節數）
        /// 自動分批以避免超過 USB HID 64 bytes 限制，並遵守 EEPROM 頁邊界
        /// </summary>
        public async Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法寫入多個暫存器");
                throw new InvalidOperationException("傳輸層未連接");
            }

            if (values == null || values.Length == 0)
            {
                _logger.Warning("I2C 批次寫入：值陣列為空，忽略操作");
                return;
            }

            int count = values.Length;

            if (!await _operationLock.WaitAsync(5000, cancellationToken))
            {
                throw new TimeoutException("取得 I2C 資源鎖定超時，批次寫入操作已中止。");
            }

            try
            {
                // 計算相關參數
                bool addr16b = AddressSize > 8;
                int addressHexDigits = addr16b ? 4 : 2;
                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);
                int bytesPerRegister = (int)Math.Ceiling(ValueSize / 8.0);

                // 頁對齊分割邏輯（EEPROM 頁寫入限制）
                int registersPerPage = BytesPerPage / bytesPerRegister;
                int maxRegistersPerWrite = Math.Min(MaxBytesPerRead / bytesPerRegister, registersPerPage);

                _logger.Debug($"I2C 批次寫入：總數={count}, BytesPerPage={BytesPerPage}, 每頁暫存器數={registersPerPage}");

                int valueOffset = 0;
                uint currentAddress = startAddress;

                while (valueOffset < count)
                {
                    // 計算當前位址在頁中的偏移量（以暫存器為單位）
                    uint pageStartAddress = (currentAddress / (uint)registersPerPage) * (uint)registersPerPage;
                    int offsetInPage = (int)(currentAddress - pageStartAddress);

                    // 計算本頁剩餘空間（以暫存器為單位）
                    int remainingInPage = registersPerPage - offsetInPage;

                    // 計算本次寫入的暫存器數量（取三者最小值）
                    int batchCount = Math.Min(
                        Math.Min(remainingInPage, count - valueOffset),
                        maxRegistersPerWrite
                    );

                    // 提取本批次的值
                    uint[] batchValues = new uint[batchCount];
                    Array.Copy(values, valueOffset, batchValues, 0, batchCount);

                    int batchTotalBytes = batchCount * bytesPerRegister;

                    string batchAddrHex = currentAddress.ToString($"X{addressHexDigits}");
                    _logger.Debug($"寫入批次：位址 0x{batchAddrHex}，數量 {batchCount}，頁內偏移 {offsetInPage}");

                    // 執行寫入
                    await WriteBatchDirectly(
                        currentAddress, batchValues, batchTotalBytes,
                        addressHexDigits, valueHexDigits, bytesPerRegister);

                    // 寫入後延遲
                    await Task.Delay(DefaultWriteDelay, cancellationToken);

                    // 更新位址和偏移量
                    valueOffset += batchCount;
                    currentAddress += (uint)batchCount;
                }

                string finalAddrHex = startAddress.ToString($"X{addressHexDigits}");
                _logger.Information($"I2C 批次寫入完成：設備=0x{DeviceAddress:X2}, 起始=0x{finalAddrHex}, 總數={count}");
            }
            catch (Exception ex)
            {
                _logger.Error($"I2C 批次寫入暫存器時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 直接執行批次寫入（不分批）
        /// </summary>
        private async Task WriteBatchDirectly(
            uint startAddress, uint[] values, int totalBytes,
            int addressHexDigits, int valueHexDigits, int bytesPerRegister)
        {
            int count = values.Length;

            // 設備位址
            string deviceAddrHex = DeviceAddress.ToString("X2");

            // 暫存器位址（8-bit: XX, 16-bit: XXXX）
            string regAddrHex = startAddress.ToString($"X{addressHexDigits}");

            // 將所有暫存器值組合為單一字節陣列
            byte[] allBytes = new byte[totalBytes];
            for (int i = 0; i < count; i++)
            {
                byte[] valueBytes = UIntToBytes(values[i], bytesPerRegister);
                Array.Copy(valueBytes, 0, allBytes, i * bytesPerRegister, bytesPerRegister);

                uint address = startAddress + (uint)i;
                string addrHex = address.ToString($"X{addressHexDigits}");
                string valHex = values[i].ToString($"X{valueHexDigits}");
                _logger.Debug($"  [批次寫入] 0x{addrHex} = 0x{valHex}");
            }

            // 組合命令：I2C:setb:dd:addr:count:timeout\n（count 為總字節數，timeout 為寫入超時）
            string command = $"I2C:setb:{deviceAddrHex}:{regAddrHex}:{totalBytes}:{DefaultWriteTimeout}\n";

            _logger.Debug($"發送 I2C 批次寫入命令：{command.TrimEnd()} (暫存器數={count})");

            // 發送命令並寫入資料
            string? status = await WriteI2cDataAsync(command, allBytes);

            // 檢查狀態
            if (status != "ACK")
            {
                string errorMsg = $"I2C 批次寫入失敗：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 數量={count}, 狀態={status}";
                _logger.Error(errorMsg);
                throw new InvalidOperationException(errorMsg);
            }

            _logger.Debug($"I2C 批次寫入成功：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 寫入 {count} 個暫存器");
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
            _logger.Debug($"I2C 範圍讀取：設備=0x{DeviceAddress:X2}, 0x{startAddress:X}-0x{endAddress:X}，共 {count} 個暫存器");

            return result;
        }

        /// <summary>
        /// 讀取 I2C 資料（發送讀取命令並接收資料）
        /// 協議格式：I2C:get?:dd:addr:count:timeout\n
        /// 回應格式：byte[] + ACK/NAK 狀態
        /// </summary>
        private async Task<(byte[]?, string?)> ReadI2cDataAsync(string command, int expectedByteCount)
        {
            try
            {
                // 清空 CommandQueue 中可能遺留的舊回應（避免讀取到上次的 "FFF" 等雜訊）
                var usbTransport = _transport as UsbHidTransport;
                if (usbTransport?.CurrentDevice != null)
                {
                    int clearedCount = 0;
                    while (usbTransport.CurrentDevice.ReportParser.CommandQueue.TryDequeue(out string? oldResponse))
                    {
                        clearedCount++;
                        _logger.Debug($"清除舊的 CommandQueue 回應：{oldResponse}");
                    }
                    if (clearedCount > 0)
                    {
                        _logger.Debug($"已清除 {clearedCount} 個舊回應");
                    }
                }

                // 發送讀取命令
                await _transport.SendCommandAsync(command);

                // 等待資料回應（使用較長的超時時間）
                using var cts = new CancellationTokenSource(DefaultReadTimeout + 2000);

                try
                {
                    // 接收資料（直接傳遞 token，避免 UnobservedTaskException）
                    byte[] receivedData = await _transport.ReceiveDataAsync(cts.Token);

                    // 接收狀態（ACK/NAK）
                    // 使用短超時等待狀態
                    using var statusCts = new CancellationTokenSource(1000);
                    string status = "ACK";
                    try
                    {
                        string response = await _transport.ReceiveResponseAsync(statusCts.Token);
                        status = response.Trim();
                    }
                    catch (OperationCanceledException)
                    {
                        // 狀態回應超時，但資料已收到，假設為 ACK 或忽略
                        _logger.Warning("等待 I2C 讀取狀態回應超時，假設為 ACK");
                    }
                    catch (TimeoutException)
                    {
                        _logger.Warning("等待 I2C 讀取狀態回應 (Transport) 超時");
                    }

                    return (receivedData, status);
                }
                catch (OperationCanceledException)
                {
                    _logger.Warning("讀取 I2C 資料超時 (Cancelled)");
                    return (null, "TIMEOUT");
                }
                catch (TimeoutException ex)
                {
                    _logger.Warning($"讀取 I2C 資料超時 (Transport Timeout): {ex.Message}");
                    return (null, "TIMEOUT");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"讀取 I2C 資料時發生錯誤：{ex.Message}");
                return (null, "ERROR");
            }
        }

        /// <summary>
        /// 寫入 I2C 資料（發送寫入命令和資料）
        /// 協議格式：I2C:setb:dd:addr:count:timeout\n[Binary Data]
        /// 回應格式：ACK/NAK
        /// </summary>
        private async Task<string?> WriteI2cDataAsync(string command, byte[] data)
        {
            try
            {
                // 清空 CommandQueue 中可能遺留的舊回應（避免讀取到上次的 "FFF" 等雜訊）
                var usbTransport = _transport as UsbHidTransport;
                if (usbTransport?.CurrentDevice != null)
                {
                    int clearedCount = 0;
                    while (usbTransport.CurrentDevice.ReportParser.CommandQueue.TryDequeue(out string? oldResponse))
                    {
                        clearedCount++;
                        _logger.Debug($"清除舊的 CommandQueue 回應：{oldResponse}");
                    }
                    if (clearedCount > 0)
                    {
                        _logger.Debug($"已清除 {clearedCount} 個舊回應");
                    }
                }

                // 組合命令和資料
                // 注意：根據協議，命令字串後面直接跟著 binary 資料
                byte[] commandBytes = Encoding.ASCII.GetBytes(command);
                byte[] fullPacket = new byte[commandBytes.Length + data.Length];
                Array.Copy(commandBytes, 0, fullPacket, 0, commandBytes.Length);
                Array.Copy(data, 0, fullPacket, commandBytes.Length, data.Length);

                // 發送完整封包
                await _transport.SendDataAsync(fullPacket);

                // 等待確認回應
                using var cts = new CancellationTokenSource(DefaultWriteDelay + 2000);

                try
                {
                    // 接收回應（直接傳遞 token，避免 UnobservedTaskException）
                    string response = await _transport.ReceiveResponseAsync(cts.Token);
                    return response.Trim();
                }
                catch (OperationCanceledException)
                {
                    _logger.Warning("等待 I2C 寫入確認超時 (Cancelled)");
                    return "TIMEOUT";
                }
                catch (TimeoutException ex)
                {
                    _logger.Warning($"等待 I2C 寫入確認超時 (Transport Timeout): {ex.Message}");
                    return "TIMEOUT";
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"寫入 I2C 資料時發生錯誤：{ex.Message}");
                return "ERROR";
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
        /// 高階非同步讀取位元組方法
        /// </summary>
        public async Task<byte[]> ReadBytesAsync(byte addr, uint reg, int length)
        {
            byte oldAddr = DeviceAddress;
            try
            {
                DeviceAddress = addr;
                return await ReadBinaryAsync(reg, length);
            }
            finally
            {
                DeviceAddress = oldAddr;
            }
        }

        /// <summary>
        /// 高階非同步寫入位元組方法
        /// </summary>
        public async Task<bool> WriteBytesAsync(byte addr, uint reg, byte[] data)
        {
            byte oldAddr = DeviceAddress;
            try
            {
                DeviceAddress = addr;
                return await WriteBinaryAsync(reg, data);
            }
            finally
            {
                DeviceAddress = oldAddr;
            }
        }

        /// <summary>
        /// 二進位寫入操作 (Write Register - Binary)
        /// </summary>
        public async Task<bool> WriteBinaryAsync(uint addr, byte[] data, int timeoutMs = 10)
        {
            try
            {
                await WriteBatchDirectly(addr, data.Select(b => (uint)b).ToArray(), data.Length, (int)(AddressSize / 4), 2, 1);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 二進位讀取操作 (Read Register)
        /// </summary>
        public async Task<byte[]> ReadBinaryAsync(uint addr, int count, int timeoutMs = 10)
        {
            var results = await ReadMultipleRegistersAsync(addr, count);
            return results.Select(v => (byte)v).ToArray();
        }

        /// <summary>
        /// 十六進位字串寫入操作 (Write Register - Hex String)
        /// </summary>
        public async Task<bool> WriteHexStringAsync(uint addr, string hexData, int timeoutMs = 10)
        {
            // 目前暫時透過二進位方式實作
            byte[] data = new byte[hexData.Length / 2];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = Convert.ToByte(hexData.Substring(i * 2, 2), 16);
            }
            return await WriteBinaryAsync(addr, data, timeoutMs);
        }

        /// <summary>
        /// 掃描 I2C 匯流排上的所有 7-bit 設備位址 (0x00-0x7F)
        /// </summary>
        public async Task<List<byte>> ScanBusAsync(IProgress<int>? progress = null, CancellationToken ct = default)
        {
            var detected = new List<byte>();
            for (int i = 0; i < 128; i++)
            {
                if (ct.IsCancellationRequested) break;

                byte addr = (byte)i;
                // 設定目前位址以供探測
                byte oldAddr = DeviceAddress;
                DeviceAddress = (byte)(addr << 1); // 轉為 8-bit 位址格式

                var status = await IsDeviceReadyAsync(true);
                if (status == "ACK")
                {
                    detected.Add(addr);
                }

                DeviceAddress = oldAddr;
                progress?.Report((i + 1) * 100 / 128);
            }
            return detected;
        }

        /// <summary>
        /// 偵測特定 I2C 設備是否在線 (Ping)
        /// 使用與掃描器一致的技術：嘗試讀取位址 0x00 的 1 位元組
        /// 協議格式：I2C:get?:dd:00:1\n
        /// </summary>
        /// <param name="address8Bit">8-bit 設備位址</param>
        /// <returns>true 代表設備響應 ACK，false 代表 NACK 或超時</returns>
        public async Task<bool> PingDeviceAsync(byte address8Bit)
        {
            if (!IsConnected) return false;

            if (!await _operationLock.WaitAsync(2000)) return false;

            try
            {
                // 使用 8-bit Hex 位址
                string deviceAddrHex = address8Bit.ToString("X2");
                // 使用 get? 讀取位址 0x00 的 1 byte 作為探測 (與 IsDeviceReadyAsync 一致)
                string command = $"I2C:get?:{deviceAddrHex}:00:1\n";

                _logger.Debug($"發送 I2C Ping (Read Probe) 指令：{command.TrimEnd()}");

                await _transport.SendCommandAsync(command);

                // 1. 等待狀態回應 (0xA1)
                using var cts = new CancellationTokenSource(1000);
                string response = await _transport.ReceiveResponseAsync(cts.Token);
                string status = response.Trim();

                bool isAck = status == "ACK";

                // 2. 如果成功，MCU 會發送 0xB0 資料包，必須將其從接收隊列中清理掉
                if (isAck)
                {
                    try
                    {
                        using var dataCts = new CancellationTokenSource(200);
                        await _transport.ReceiveDataAsync(dataCts.Token);
                    }
                    catch { /* 忽略清理時的超時 */ }
                }

                _logger.Debug($"I2C Ping 設備 0x{deviceAddrHex} 結果：{status}");
                return isAck;
            }
            catch (Exception ex)
            {
                _logger.Error($"Ping I2C 裝置時發生錯誤：{ex.Message}");
                return false;
            }
            finally
            {
                _operationLock.Release();
            }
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
