using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// HID 報告解析器
    /// 解析從裝置接收的 HID 報告，並根據命令類型提取資料
    ///
    /// 報告格式（HidSharp 包含 Report ID）：
    /// 標準格式（UseReportHeader = true）：
    ///   buffer[0]: Report ID (0x00) - HidSharp 自動添加
    ///   buffer[1]: 資料格式/命令
    ///              - 0xA0: FG data (Foreground data)
    ///              - 0xA1: Command (命令回應 - ASCII 字串)
    ///              - 0xA2: Flash data
    ///              - 0xA3: UART data
    ///              - 0xB0: I2C data
    ///              - 0xAA: Measurement data
    ///   buffer[2]: 資料位元組計數
    ///   buffer[3]: 資料類型/檢查碼
    ///   buffer[4...]: 實際資料
    ///
    /// 簡單格式（UseReportHeader = false）：
    ///   buffer[0...]: 直接為原始資料（命令回應或數據）
    /// </summary>
    public class HidReportParser : IDisposable
    {
        /// <summary>
        /// 是否使用 HID 報告標頭格式 (預設: true)
        /// true: 從 buffer[1] 開始解析標頭
        /// false: 直接將整個 buffer 視為數據
        /// </summary>
        public bool UseReportHeader { get; set; } = true;

        // 事件驅動：信號量用於通知數據到達
        private readonly SemaphoreSlim _commandDataAvailable = new SemaphoreSlim(0);
        private readonly SemaphoreSlim _i2cDataAvailable = new SemaphoreSlim(0);
        private readonly SemaphoreSlim _uartDataAvailable = new SemaphoreSlim(0);
        private readonly SemaphoreSlim _flashDataAvailable = new SemaphoreSlim(0);
        private bool _disposed = false;
        /// <summary>
        /// 前景資料佇列
        /// </summary>
        public ConcurrentQueue<byte> FgQueue { get; } = new ConcurrentQueue<byte>();

        /// <summary>
        /// 命令回應佇列（ASCII 字串）
        /// </summary>
        public ConcurrentQueue<string> CommandQueue { get; } = new ConcurrentQueue<string>();

        /// <summary>
        /// 命令回應原始資料佇列（位元組陣列）
        /// </summary>
        public ConcurrentQueue<byte[]> CommandDataQueue { get; } = new ConcurrentQueue<byte[]>();

        /// <summary>
        /// Flash 資料佇列
        /// </summary>
        public ConcurrentQueue<byte> FlashQueue { get; } = new ConcurrentQueue<byte>();

        /// <summary>
        /// UART 資料佇列（位元組陣列）
        /// </summary>
        public ConcurrentQueue<byte[]> UartDataQueue { get; } = new ConcurrentQueue<byte[]>();

        /// <summary>
        /// I2C 資料佇列（位元組陣列）
        /// </summary>
        public ConcurrentQueue<byte[]> I2cDataQueue { get; } = new ConcurrentQueue<byte[]>();

        /// <summary>
        /// 命令資料接收事件
        /// </summary>
        public event EventHandler<string>? CommandDataReceived;

        /// <summary>
        /// 命令原始報告接收事件 (byte[])
        /// </summary>
        public event EventHandler<byte[]>? CommandReportReceived;

        /// <summary>
        /// I2C 資料接收事件
        /// </summary>
        public event EventHandler<byte[]>? I2cDataReceived;

        /// <summary>
        /// UART 資料接收事件
        /// </summary>
        public event EventHandler<byte[]>? UartDataReceived;

        /// <summary>
        /// 測量資料接收事件 (period, width, busVoltage, shuntVoltage, time_ms)
        /// </summary>
        public event EventHandler<(uint Period, uint Width, ushort BusVoltage, short ShuntVoltage, uint TimeMs)>? MeasurementDataReceived;

        /// <summary>
        /// 除錯緩衝區接收事件（用於記錄原始緩衝區內容）
        /// </summary>
        public event EventHandler<string>? DebugBufferReceived;

        private const int MaxCommandQueueSize = 100;
        private const int MaxUartQueueSize = 1000;
        private const int MaxI2cQueueSize = 100;

        /// <summary>
        /// 解析 HID 報告資料（基於命令類型）
        /// 注意：HidSharp 在 buffer[0] 包含 Report ID (0x00)，實際 HID 報告從 buffer[1] 開始
        /// </summary>
        /// <param name="buffer">原始 HID 報告緩衝區（包含 Report ID）</param>
        public void ParseHidReport(byte[] buffer)
        {
            if (buffer == null || buffer.Length < 1)
                return;

            // 除錯：記錄緩衝區前幾個位元組
            string debugHex = string.Join(" ", buffer.Take(16).Select(b => b.ToString("X2")));
            DebugBufferReceived?.Invoke(this, $"Buffer[0-15]: {debugHex}");

            if (!UseReportHeader)
            {
                // 簡單格式：直接將整個 buffer 視為命令回應數據
                // 移除結尾的 null 字符並加入命令佇列
                string commandData = Encoding.ASCII.GetString(buffer).TrimEnd('\0', '\r', '\n');

                if (!string.IsNullOrWhiteSpace(commandData))
                {
                    // 管理佇列大小
                    while (CommandQueue.Count >= MaxCommandQueueSize)
                    {
                        CommandQueue.TryDequeue(out _);
                    }

                    CommandQueue.Enqueue(commandData);
                    
                    // 同時放入 Flash 佇列，方便 Bootloader 等待 ACK (位元組格式)
                    byte[] rawData = new byte[buffer.Length];
                    Array.Copy(buffer, rawData, buffer.Length);
                    
                    while (FlashQueue.Count >= MaxCommandQueueSize * 64) // 適度限制 FlashQueue 大小
                    {
                        FlashQueue.TryDequeue(out _);
                    }
                    foreach (byte b in rawData) FlashQueue.Enqueue(b);
                    
                    if (!_disposed)
                    {
                        _flashDataAvailable.Release();
                        _commandDataAvailable.Release();
                    }

                    DebugBufferReceived?.Invoke(this, $"[CommandQueue] (Simple mode) Enqueued: '{commandData}', Count: {CommandQueue.Count}");

                    // 觸發事件
                    CommandDataReceived?.Invoke(this, commandData);
                }
                return;
            }

            // 標準格式：使用報告頭
            if (buffer.Length < 4)
                return;

            // HidSharp 在第一個位元組包含 Report ID (0x00)
            // 實際 HID 報告格式從 buffer[1] 開始
            byte command = buffer[1];      // 資料格式/命令
            int byteCount = buffer[2];     // 位元組計數
            byte dataType = buffer[3];     // 資料類型/檢查碼

            switch (command)
            {
                case 0xA0: // FG data (Foreground data)
                    ParseFgData(buffer, byteCount);
                    break;

                case 0xA1: // Command (命令回應)
                    ParseCommandData(buffer, byteCount, dataType);
                    break;

                case 0xA2: // Flash data
                    ParseFlashData(buffer, byteCount);
                    break;

                case 0xA3: // UART data
                    ParseUartData(buffer, byteCount);
                    break;

                case 0xB0: // I2C data
                    ParseI2cData(buffer, byteCount);
                    break;

                case 0xAA: // Measurement data
                    ParseMeasurementData(buffer, byteCount);
                    break;

                default:
                    DebugBufferReceived?.Invoke(this, $"[Parser] Unknown command: 0x{command:X2}");
                    break;
            }
        }

        /// <summary>
        /// 解析前景資料
        /// </summary>
        private void ParseFgData(byte[] buffer, int byteCount)
        {
            int dataOffset = 3; // 跳過 Report ID, command, byteCount
            for (int i = 0; i < byteCount && (i + dataOffset) < buffer.Length; i++)
            {
                FgQueue.Enqueue(buffer[i + dataOffset]);
                DebugBufferReceived?.Invoke(this, $"[FgQueue] Enqueued byte: 0x{buffer[i + dataOffset]:X2}, Count: {FgQueue.Count}");
            }
        }

        /// <summary>
        /// 解析命令回應資料
        /// </summary>
        private void ParseCommandData(byte[] buffer, int byteCount, byte dataType)
        {
            if (dataType != 0x00)
            {
                // 目前僅處理 dataType == 0x00
                return;
            }

            int dataOffset = 4; // 跳過 Report ID, command, byteCount, dataType
            if (dataOffset + byteCount > buffer.Length)
                return;

            // 提取資料並轉換為 UTF-8 字串
            byte[] rxBuffer = new byte[byteCount];
            Array.Copy(buffer, dataOffset, rxBuffer, 0, byteCount);

            // 將字串加入佇列
            string commandData = Encoding.UTF8.GetString(rxBuffer).TrimEnd('\0', '\r', '\n');

            // 無論是否為純 Hex 字串，總是先觸發原始資料接收事件，讓 HID 測試工具能看到所有資料
            CommandReportReceived?.Invoke(this, rxBuffer);

            // 管理佇列大小
            while (CommandQueue.Count >= MaxCommandQueueSize)
            {
                bool dequeueResult = CommandQueue.TryDequeue(out string? dequeuedData);
                DebugBufferReceived?.Invoke(this, $"[CommandQueue] TryDequeue (limit exceeded): {dequeueResult}, Count after: {CommandQueue.Count}");
            }

            while (CommandDataQueue.Count >= MaxCommandQueueSize)
            {
                CommandDataQueue.TryDequeue(out _);
            }

            CommandQueue.Enqueue(commandData);
            CommandDataQueue.Enqueue(rxBuffer);
            DebugBufferReceived?.Invoke(this, $"[CommandQueue] Enqueued: '{commandData}', Count: {CommandQueue.Count}");

            // 釋放信號量，通知有新的命令數據到達（事件驅動）
            if (!_disposed) _commandDataAvailable.Release();

            // 觸發事件
            CommandDataReceived?.Invoke(this, commandData);
        }

        /// <summary>
        /// 解析 Flash 資料
        /// </summary>
        private void ParseFlashData(byte[] buffer, int byteCount)
        {
            int dataOffset = 3; // 跳過 Report ID, command, byteCount
            for (int i = 0; i < byteCount && (i + dataOffset) < buffer.Length; i++)
            {
                FlashQueue.Enqueue(buffer[i + dataOffset]);
                DebugBufferReceived?.Invoke(this, $"[FlashQueue] Enqueued byte: 0x{buffer[i + dataOffset]:X2}, Count: {FlashQueue.Count}");
            }
            
            if (!_disposed) _flashDataAvailable.Release();
        }

        /// <summary>
        /// 等待 Flash 數據到達（事件驅動，無輪詢）
        /// </summary>
        /// <param name="cancellationToken">取消標記</param>
        /// <returns>Flash 數據位元組陣列，如果佇列為空則等待直到有數據到達</returns>
        public async Task<byte[]> WaitForFlashDataAsync(CancellationToken cancellationToken = default)
        {
            while (true)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(HidReportParser));

                // 因為 FlashQueue 是 byte 佇列，我們需要決定一次讀多少
                // 這裡假設一次返回所有可用的數據
                if (!FlashQueue.IsEmpty)
                {
                    int count = FlashQueue.Count;
                    byte[] data = new byte[count];
                    for (int i = 0; i < count; i++)
                    {
                        if (FlashQueue.TryDequeue(out byte b))
                        {
                            data[i] = b;
                        }
                        else
                        {
                            // Should not happen if IsEmpty checked, but safety check
                            // Resize array if we got less than expected
                            Array.Resize(ref data, i);
                            break;
                        }
                    }
                    return data;
                }

                try
                {
                    // 等待信號量（事件驅動，無 CPU 輪詢）
                    await _flashDataAvailable.WaitAsync(cancellationToken);
                }
                catch (ObjectDisposedException)
                {
                    throw new OperationCanceledException("Parser was disposed while waiting.");
                }
            }
        }

        /// <summary>
        /// 解析 UART 資料
        /// </summary>
        private void ParseUartData(byte[] buffer, int byteCount)
        {
            int dataOffset = 4; // 跳過 Report ID, command, byteCount, dataType
            if (dataOffset + byteCount > buffer.Length)
                return;

            // 提取資料
            byte[] rxBuffer = new byte[byteCount];
            Array.Copy(buffer, dataOffset, rxBuffer, 0, byteCount);

            // 管理佇列大小
            while (UartDataQueue.Count >= MaxUartQueueSize)
            {
                bool dequeueResult = UartDataQueue.TryDequeue(out _);
                DebugBufferReceived?.Invoke(this, $"[UartDataQueue] TryDequeue (limit exceeded): {dequeueResult}, Count after: {UartDataQueue.Count}");
            }

            // 複製陣列以防止意外修改
            byte[] clonedBuffer = new byte[rxBuffer.Length];
            Array.Copy(rxBuffer, clonedBuffer, rxBuffer.Length);

            UartDataQueue.Enqueue(clonedBuffer);
            string uartDataHex = string.Join(" ", clonedBuffer.Select(b => b.ToString("X2")));
            DebugBufferReceived?.Invoke(this, $"[UartDataQueue] Enqueued {clonedBuffer.Length} bytes: {uartDataHex}, Count: {UartDataQueue.Count}");

            // 釋放信號量，通知有新的 UART 數據到達（事件驅動）
            if (!_disposed) _uartDataAvailable.Release();

            // 觸發事件
            UartDataReceived?.Invoke(this, clonedBuffer);
        }

        /// <summary>
        /// 解析 I2C 資料
        /// </summary>
        private void ParseI2cData(byte[] buffer, int byteCount)
        {
            int dataOffset = 4; // 跳過 Report ID, command, byteCount, dataType
            if (dataOffset + byteCount > buffer.Length)
                return;

            // 提取資料
            byte[] rxBuffer = new byte[byteCount];
            Array.Copy(buffer, dataOffset, rxBuffer, 0, byteCount);

            // 管理佇列大小
            while (I2cDataQueue.Count >= MaxI2cQueueSize)
            {
                bool dequeueResult = I2cDataQueue.TryDequeue(out _);
                DebugBufferReceived?.Invoke(this, $"[I2cDataQueue] TryDequeue (limit exceeded): {dequeueResult}, Count after: {I2cDataQueue.Count}");
            }

            // 複製陣列以防止意外修改
            byte[] clonedBuffer = new byte[rxBuffer.Length];
            Array.Copy(rxBuffer, clonedBuffer, rxBuffer.Length);

            I2cDataQueue.Enqueue(clonedBuffer);
            string i2cDataHex = string.Join(" ", clonedBuffer.Select(b => b.ToString("X2")));
            DebugBufferReceived?.Invoke(this, $"[I2cDataQueue] Enqueued {clonedBuffer.Length} bytes: {i2cDataHex}, Count: {I2cDataQueue.Count}");

            // 釋放信號量，通知有新的 I2C 數據到達（事件驅動）
            if (!_disposed) _i2cDataAvailable.Release();

            // 觸發事件
            I2cDataReceived?.Invoke(this, clonedBuffer);
        }

        /// <summary>
        /// 解析測量資料 (0xAA)
        /// 每個資料塊為 16 bytes: period(4) + width(4) + busVoltage(2) + shuntVoltage(2) + timeMs(4)
        /// </summary>
        private void ParseMeasurementData(byte[] buffer, int byteCount)
        {
            const int blockSize = 16;
            int dataOffset = 4; // skip Report ID (HidSharp), command, byteCount, dataType
            int blocks = byteCount / blockSize;

            for (int i = 0; i < blocks; i++)
            {
                int offset = i * blockSize + dataOffset;
                if (offset + blockSize > buffer.Length) break;

                uint period = BitConverter.ToUInt32(buffer, offset);
                uint width = BitConverter.ToUInt32(buffer, offset + 4);

                // Swap LSB/MSB for voltage (bytes 8-9)
                byte vLsb = buffer[offset + 8];
                byte vMsb = buffer[offset + 9];
                buffer[offset + 8] = vMsb;
                buffer[offset + 9] = vLsb;
                ushort busVoltage = BitConverter.ToUInt16(buffer, offset + 8);

                // Swap LSB/MSB for current (bytes 10-11)
                byte cLsb = buffer[offset + 10];
                byte cMsb = buffer[offset + 11];
                buffer[offset + 10] = cMsb;
                buffer[offset + 11] = cLsb;
                short shuntVoltage = BitConverter.ToInt16(buffer, offset + 10);

                uint timeMs = BitConverter.ToUInt32(buffer, offset + 12);

                MeasurementDataReceived?.Invoke(this, (period, width, busVoltage, shuntVoltage, timeMs));
            }

            DebugBufferReceived?.Invoke(this, $"[Parser] Measurement data (0xAA): {blocks} block(s) parsed");
        }

        /// <summary>
        /// 清除所有佇列
        /// </summary>
        public void ClearAllQueues()
        {
            while (FgQueue.TryDequeue(out _)) { }
            while (CommandQueue.TryDequeue(out _)) { }
            while (CommandDataQueue.TryDequeue(out _)) { }
            while (FlashQueue.TryDequeue(out _)) { }
            while (UartDataQueue.TryDequeue(out _)) { }
            while (I2cDataQueue.TryDequeue(out _)) { }

            DebugBufferReceived?.Invoke(this, "[Parser] All queues cleared");
        }

        /// <summary>
        /// 清除 UART 資料佇列
        /// </summary>
        public void ClearUartQueue()
        {
            int count = 0;
            while (UartDataQueue.TryDequeue(out _)) { count++; }
            if (count > 0)
            {
                DebugBufferReceived?.Invoke(this, $"[Parser] UART queue cleared ({count} items removed)");
            }
        }

        /// <summary>
        /// 等待命令數據到達（事件驅動，無輪詢）
        /// </summary>
        /// <param name="cancellationToken">取消標記</param>
        /// <returns>命令字串，如果佇列為空則等待直到有數據到達</returns>
        public async Task<string> WaitForCommandAsync(CancellationToken cancellationToken = default)
        {
            while (true)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(HidReportParser));

                // 先檢查佇列中是否已有數據
                if (CommandQueue.TryDequeue(out string? command))
                {
                    return command;
                }

                try
                {
                    // 等待信號量（事件驅動，無 CPU 輪詢）
                    await _commandDataAvailable.WaitAsync(cancellationToken);
                }
                catch (ObjectDisposedException)
                {
                    throw new OperationCanceledException("Parser was disposed while waiting.");
                }
            }
        }

        /// <summary>
        /// 等待命令回應原始資料到達（事件驅動，無輪詢）
        /// </summary>
        /// <param name="cancellationToken">取消標記</param>
        /// <returns>命令回應位元組陣列</returns>
        public async Task<byte[]> WaitForCommandReportAsync(CancellationToken cancellationToken = default)
        {
            while (true)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(HidReportParser));

                // 先檢查佇列中是否已有數據
                if (CommandDataQueue.TryDequeue(out byte[]? data))
                {
                    return data;
                }

                try
                {
                    // 等待信號量
                    await _commandDataAvailable.WaitAsync(cancellationToken);
                }
                catch (ObjectDisposedException)
                {
                    throw new OperationCanceledException("Parser was disposed while waiting.");
                }
            }
        }

        /// <summary>
        /// 等待 I2C 數據到達（事件驅動，無輪詢）
        /// </summary>
        /// <param name="cancellationToken">取消標記</param>
        /// <returns>I2C 數據位元組陣列，如果佇列為空則等待直到有數據到達</returns>
        public async Task<byte[]> WaitForI2cDataAsync(CancellationToken cancellationToken = default)
        {
            while (true)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(HidReportParser));

                // 先檢查佇列中是否已有數據
                if (I2cDataQueue.TryDequeue(out byte[]? data))
                {
                    return data;
                }

                try
                {
                    // 等待信號量（事件驅動，無 CPU 輪詢）
                    await _i2cDataAvailable.WaitAsync(cancellationToken);
                }
                catch (ObjectDisposedException)
                {
                    throw new OperationCanceledException("Parser was disposed while waiting.");
                }
            }
        }

        /// <summary>
        /// 等待 UART 數據到達（事件驅動，無輪詢）
        /// </summary>
        /// <param name="cancellationToken">取消標記</param>
        /// <returns>UART 數據位元組陣列，如果佇列為空則等待直到有數據到達</returns>
        public async Task<byte[]> WaitForUartDataAsync(CancellationToken cancellationToken = default)
        {
            while (true)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(HidReportParser));

                // 先檢查佇列中是否已有數據
                if (UartDataQueue.TryDequeue(out byte[]? data))
                {
                    return data;
                }

                try
                {
                    // 等待信號量（事件驅動，無 CPU 輪詢）
                    await _uartDataAvailable.WaitAsync(cancellationToken);
                }
                catch (ObjectDisposedException)
                {
                    throw new OperationCanceledException("Parser was disposed while waiting.");
                }
            }
        }

        /// <summary>
        /// 釋放資源
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _commandDataAvailable?.Dispose();
            _i2cDataAvailable?.Dispose();
            _uartDataAvailable?.Dispose();
            _flashDataAvailable?.Dispose();
            _disposed = true;
        }
    }
}
