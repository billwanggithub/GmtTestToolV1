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
    /// - 寫入（Binary）: I2C:setb:dd:addr:count:delay\n[Binary Data]
    /// - 寫入（String）: I2C:sets:dd:addr:count:delay\nHEXSTRING\n
    /// - 讀取: I2C:get?:dd:addr:count:delay\n
    /// - 狀態檢查: I2C:ready?:rw:dd\n
    /// </summary>
    public class I2cProtocolService : IHardwareInterface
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
        /// I2C 設備地址（7位元）
        /// </summary>
        public byte DeviceAddress { get; set; } = 0x50;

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
        /// </summary>
        public int DefaultReadDelay { get; set; } = 100;

        /// <summary>
        /// 預設寫入延遲時間（毫秒）
        /// </summary>
        public int DefaultWriteDelay { get; set; } = 100;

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
        public async Task SetClockAsync(uint clock)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法設定時鐘");
                throw new InvalidOperationException("傳輸層未連接");
            }

            await _operationLock.WaitAsync();
            try
            {
                string command = $"I2C:init:{clock}\n";
                _logger.Debug($"發送 I2C 初始化命令：{command.TrimEnd()}");

                await _transport.SendCommandAsync(command);

                _logger.Information($"I2C 時鐘設定為 {clock} Hz");
            }
            catch (Exception ex)
            {
                _logger.Error($"設定 I2C 時鐘時發生錯誤：{ex.Message}");
                throw;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 檢查 I2C 裝置是否準備好進行讀寫操作
        /// 協議格式：I2C:ready?:rw:dd\n
        /// </summary>
        /// <param name="isRead">true=讀取, false=寫入</param>
        /// <returns>準備狀態字串（如 "READY" 或 "NAK"）</returns>
        public async Task<string?> IsDeviceReadyAsync(bool isRead = true)
        {
            if (!IsConnected)
            {
                _logger.Warning("傳輸層未連接，無法檢查裝置狀態");
                return null;
            }

            await _operationLock.WaitAsync();
            try
            {
                int rw = isRead ? 1 : 0;
                string deviceAddrHex = DeviceAddress.ToString("X2");
                string command = $"I2C:ready?:{rw}:{deviceAddrHex}\n";

                _logger.Debug($"發送 I2C 狀態檢查命令：{command.TrimEnd()}");

                await _transport.SendCommandAsync(command);

                // 等待回應
                var responseTask = _transport.ReceiveResponseAsync();
                using var cts = new CancellationTokenSource(2000);
                var completedTask = await Task.WhenAny(responseTask, Task.Delay(-1, cts.Token));

                if (completedTask == responseTask)
                {
                    string response = await responseTask;
                    _logger.Debug($"裝置狀態回應：{response}");
                    return response.Trim();
                }
                else
                {
                    _logger.Warning("檢查裝置狀態超時");
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"檢查裝置狀態時發生錯誤：{ex.Message}");
                return null;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        /// <summary>
        /// 異步讀取暫存器
        /// 協議格式：I2C:get?:dd:addr:count:delay\n
        /// 回應格式：byte[] + ACK/NAK 狀態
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
                // 計算位址格式
                bool addr16b = AddressSize > 8;
                int addressHexDigits = addr16b ? 4 : 2;

                // 計算要讀取的位元組數（根據 ValueSize）
                int byteCount = (int)Math.Ceiling(ValueSize / 8.0);

                // 設備位址
                string deviceAddrHex = DeviceAddress.ToString("X2");

                // 暫存器位址（8-bit: XX, 16-bit: XXXX）
                string regAddrHex = address.ToString($"X{addressHexDigits}");

                // 組合命令：I2C:get?:dd:addr:count:delay\n
                string command = $"I2C:get?:{deviceAddrHex}:{regAddrHex}:{byteCount}:{DefaultReadDelay}\n";

                _logger.Debug($"發送 I2C 讀取命令：{command.TrimEnd()}");

                // 發送命令並讀取回應（完全異步）
                var (data, status) = await ReadI2cDataAsync(command, byteCount);

                // 檢查狀態
                if (status != "ACK" || data == null || data.Length == 0)
                {
                    string errorMsg = $"I2C 讀取失敗：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 狀態={status}";
                    _logger.Error(errorMsg);
                    throw new InvalidOperationException(errorMsg);
                }

                // 將 byte 陣列轉換為 uint（小端序或大端序根據需求）
                uint value = BytesToUInt(data);

                int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);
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
        /// 異步寫入暫存器
        /// 協議格式：I2C:setb:dd:addr:count:delay\n[Binary Data]
        /// 回應格式：ACK/NAK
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
                // 計算位址格式
                bool addr16b = AddressSize > 8;
                int addressHexDigits = addr16b ? 4 : 2;

                // 計算要寫入的位元組數（根據 ValueSize）
                int byteCount = (int)Math.Ceiling(ValueSize / 8.0);

                // 設備位址
                string deviceAddrHex = DeviceAddress.ToString("X2");

                // 暫存器位址（8-bit: XX, 16-bit: XXXX）
                string regAddrHex = address.ToString($"X{addressHexDigits}");

                // 將 uint 轉換為 byte 陣列
                byte[] dataBytes = UIntToBytes(value, byteCount);

                // 組合命令：I2C:setb:dd:addr:count:delay\n
                string command = $"I2C:setb:{deviceAddrHex}:{regAddrHex}:{byteCount}:{DefaultWriteDelay}\n";

                _logger.Debug($"發送 I2C 寫入命令：{command.TrimEnd()}");

                // 發送命令並寫入資料（完全異步）
                string? status = await WriteI2cDataAsync(command, dataBytes);

                // 檢查狀態
                if (status != "ACK")
                {
                    int valueHexDigits = (int)Math.Ceiling(ValueSize / 4.0);
                    string valueHex = value.ToString($"X{valueHexDigits}");
                    string errorMsg = $"I2C 寫入失敗：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 值=0x{valueHex}, 狀態={status}";
                    _logger.Error(errorMsg);
                    throw new InvalidOperationException(errorMsg);
                }

                int valueDigits = (int)Math.Ceiling(ValueSize / 4.0);
                string valueStr = value.ToString($"X{valueDigits}");
                _logger.Debug($"I2C 寫入成功：設備=0x{deviceAddrHex}, 位址=0x{regAddrHex}, 值=0x{valueStr}");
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
        /// 異步讀取多個暫存器（自動分批，避免超過 USB HID 限制）
        /// </summary>
        public async Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default)
        {
            if (count <= 0)
                return Array.Empty<uint>();

            // 計算每次可讀取的暫存器數量（根據 ValueSize）
            int bytesPerRegister = (int)Math.Ceiling(ValueSize / 8.0);
            int registersPerBatch = Math.Max(1, MaxBytesPerRead / bytesPerRegister);

            _logger.Debug($"I2C 批次讀取：設備=0x{DeviceAddress:X2}, 起始=0x{startAddress:X}, 數量={count}, 每批={registersPerBatch}");

            // 如果數量小於批次大小，直接並行讀取
            if (count <= registersPerBatch)
            {
                var tasks = Enumerable.Range(0, count)
                    .Select(i => ReadRegisterAsync(startAddress + (uint)i, cancellationToken));

                return await Task.WhenAll(tasks);
            }

            // 分批讀取
            var allValues = new List<uint>();
            for (int offset = 0; offset < count; offset += registersPerBatch)
            {
                int batchSize = Math.Min(registersPerBatch, count - offset);
                uint batchStartAddress = startAddress + (uint)offset;

                _logger.Debug($"讀取批次 {offset / registersPerBatch + 1}：位址 0x{batchStartAddress:X}，數量 {batchSize}");

                var batchTasks = Enumerable.Range(0, batchSize)
                    .Select(i => ReadRegisterAsync(batchStartAddress + (uint)i, cancellationToken));

                var batchValues = await Task.WhenAll(batchTasks);
                allValues.AddRange(batchValues);
            }

            _logger.Information($"I2C 批次讀取完成：設備=0x{DeviceAddress:X2}, 起始=0x{startAddress:X}, 總數={count}");
            return allValues.ToArray();
        }

        /// <summary>
        /// 異步寫入多個暫存器（自動分批，避免超過 USB HID 限制）
        /// </summary>
        public async Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
        {
            if (values == null || values.Length == 0)
                return;

            int count = values.Length;

            // 計算每次可寫入的暫存器數量（根據 ValueSize）
            int bytesPerRegister = (int)Math.Ceiling(ValueSize / 8.0);
            int registersPerBatch = Math.Max(1, MaxBytesPerRead / bytesPerRegister);

            _logger.Debug($"I2C 批次寫入：設備=0x{DeviceAddress:X2}, 起始=0x{startAddress:X}, 數量={count}, 每批={registersPerBatch}");

            // 如果數量小於批次大小，直接並行寫入
            if (count <= registersPerBatch)
            {
                var tasks = values.Select((value, i) =>
                    WriteRegisterAsync(startAddress + (uint)i, value, cancellationToken));

                await Task.WhenAll(tasks);
                return;
            }

            // 分批寫入
            for (int offset = 0; offset < count; offset += registersPerBatch)
            {
                int batchSize = Math.Min(registersPerBatch, count - offset);
                uint batchStartAddress = startAddress + (uint)offset;

                _logger.Debug($"寫入批次 {offset / registersPerBatch + 1}：位址 0x{batchStartAddress:X}，數量 {batchSize}");

                var batchTasks = Enumerable.Range(0, batchSize)
                    .Select(i => WriteRegisterAsync(batchStartAddress + (uint)i, values[offset + i], cancellationToken));

                await Task.WhenAll(batchTasks);
            }

            _logger.Information($"I2C 批次寫入完成：設備=0x{DeviceAddress:X2}, 起始=0x{startAddress:X}, 總數={count}");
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
        /// 協議格式：I2C:get?:dd:addr:count:delay\n
        /// 回應格式：byte[] + ACK/NAK 狀態
        /// </summary>
        private async Task<(byte[]?, string?)> ReadI2cDataAsync(string command, int expectedByteCount)
        {
            try
            {
                // 發送讀取命令
                await _transport.SendCommandAsync(command);

                // 等待資料回應（使用較長的超時時間）
                using var cts = new CancellationTokenSource(DefaultReadDelay + 2000);

                // 接收資料（假設 transport 實作會返回 byte 陣列）
                var dataTask = _transport.ReceiveDataAsync();
                var completedTask = await Task.WhenAny(dataTask, Task.Delay(-1, cts.Token));

                if (completedTask != dataTask)
                {
                    _logger.Warning("讀取 I2C 資料超時");
                    return (null, "TIMEOUT");
                }

                byte[] receivedData = await dataTask;

                // 接收狀態（ACK/NAK）
                var statusTask = _transport.ReceiveResponseAsync();
                var statusCompleted = await Task.WhenAny(statusTask, Task.Delay(1000));

                string? status = "ACK"; // 預設為 ACK
                if (statusCompleted == statusTask)
                {
                    status = (await statusTask).Trim();
                }

                return (receivedData, status);
            }
            catch (Exception ex)
            {
                _logger.Error($"讀取 I2C 資料時發生錯誤：{ex.Message}");
                return (null, "ERROR");
            }
        }

        /// <summary>
        /// 寫入 I2C 資料（發送寫入命令和資料）
        /// 協議格式：I2C:setb:dd:addr:count:delay\n[Binary Data]
        /// 回應格式：ACK/NAK
        /// </summary>
        private async Task<string?> WriteI2cDataAsync(string command, byte[] data)
        {
            try
            {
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
                var responseTask = _transport.ReceiveResponseAsync();
                var completedTask = await Task.WhenAny(responseTask, Task.Delay(-1, cts.Token));

                if (completedTask == responseTask)
                {
                    string response = await responseTask;
                    return response.Trim();
                }
                else
                {
                    _logger.Warning("等待 I2C 寫入確認超時");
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
