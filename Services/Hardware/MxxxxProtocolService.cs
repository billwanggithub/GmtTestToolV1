using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Services.Infrastructure;

namespace GmtTestTool.Services
{
    /// <summary>
    /// Mxxxx 專屬協議服務實作
    /// </summary>
    public class MxxxxProtocolService : IMxxxxProtocolService
    {
        private readonly ITransportLayer _transport;
        private readonly ILogger _logger;
        private readonly IPwmService _pwmService;
        private readonly SemaphoreSlim _lock;
        private bool _disposed;

        public uint AddressSize { get; set; } = 8;
        public uint ValueSize { get; set; } = 8;
        public bool IsConnected => _transport.IsConnected;
        public bool HideRegisterDetails { get; set; }

        public MxxxxProtocolService(ITransportLayer transport, ILogger logger, IPwmService pwmService, UartChannelLock uartChannelLock)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _pwmService = pwmService ?? throw new ArgumentNullException(nameof(pwmService));
            _lock = (uartChannelLock ?? throw new ArgumentNullException(nameof(uartChannelLock))).Lock;
        }

        /// <summary>
        /// 取得 MCU Timer 0 的當前頻率
        /// </summary>
        public decimal GetPwmTimer0Frequency()
        {
            // 搜尋名為 "MCU Timer 0" 的 PWM 實例，若找不到則回傳預設值
            var pwm = _pwmService.Pwms.FirstOrDefault(p => p.Name == "MCU Timer 0");
            return pwm?.Frequency ?? 1000;
        }

        public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
        {
            return await _transport.ConnectAsync(cancellationToken);
        }

        public async Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            await _transport.DisconnectAsync(cancellationToken);
        }

        private async Task SendMxxxxCommandAsync(string subCommand, bool silent = false, CancellationToken cancellationToken = default)
        {
            string command = $"M8XXX:{subCommand}\n";
            await _transport.SendCommandAsync(command, silent, cancellationToken);
        }

        private async Task<string> SendMxxxxCommandAndReceiveResponseAsync(string subCommand, CancellationToken cancellationToken = default)
        {
            await SendMxxxxCommandAsync(subCommand, cancellationToken: cancellationToken);
            return await _transport.ReceiveResponseAsync(cancellationToken);
        }

        public async Task<bool> EnterProgrammingModeAsync(
            int mode, uint baud, int high, int low, int retry,
            int to, uint freq, int duty, int dur, int exit,
            CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                // Stop any active hardware capture before sending programming pattern
                try
                {
                    await _transport.SendCommandAsync("CAP:stop:0\n", silent: true, cancellationToken);
                }
                catch { /* best-effort */ }

                string modeStr = mode switch
                {
                    0 => "legacy",
                    1 => "modern",
                    2 => "cascade",
                    _ => "modern"
                };

                string cmd = $"pgm:{mode}:{baud}:{high}:{low}:{retry}:{to}:{freq}:{duty}:{dur}:{exit}";
                string response = await SendMxxxxCommandAndReceiveResponseAsync(cmd, cancellationToken);
                
                bool success = response.Trim().Equals("ACK", StringComparison.OrdinalIgnoreCase);
                _logger.Information($"MXXXX PGM Entry Pattern: {modeStr.ToUpper()} ({mode}) (Cmd: {cmd}), Response: {response} ({(success ? "Success" : "Failure")})");
                return success;
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task ExitModeAndInitPwmAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                // 取得當前 Timer 0 頻率
                decimal freq = GetPwmTimer0Frequency();
                
                // 組合複合指令
                // 1. UART:setb:1 - 設定 UART 為 Byte 模式
                // 2. A5 - 退出 PGM 命令 (0xA5)
                // 3. PWM:init:0:0:0:{freq} - 初始化 PWM 0 為 0% duty
                string command = $"UART:setb:1\nA5\nPWM:init:0:0:0:{freq}\n";
                
                await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);
                _logger.Information($"發送退出 PGM 並初始化 PWM 指令: Freq={freq}Hz");
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 使用 UART A1 命令批次寫入暫存器（PGM 模式專用）
        /// 格式: UART:setb:{3+N}\nA1{addr:X2}{len:X2}{data[0]:X2}...{data[N-1]:X2}\n
        /// </summary>
        public async Task WriteRegistersViaA1Async(byte address, byte[] data, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                // A1 命令: A1[Addr][Length][Data0][Data1]...
                int byteCount = 3 + data.Length; // A1 + addr + len + data bytes
                string hex = string.Join("", data.Select(b => b.ToString("X2")));
                string command = $"UART:setb:{byteCount}\nA1{address:X2}{data.Length:X2}{hex}\n";
                await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                await Task.Delay(10, cancellationToken);
                if (!HideRegisterDetails)
                    _logger.Debug($"[A1 Write] Addr=0x{address:X2}, Len={data.Length}");
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 讀取多個暫存器 (使用 A3 命令)
        /// 格式: A3[Addr][Length]
        /// </summary>
        public async Task<byte[]?> ReadMultipleBytesAsync(byte address, int length, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                return await ReadMultipleBytesAsyncCore(address, length, cancellationToken);
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 原子化 WDT 重置 + 暫存器讀取操作
        /// 在同一個鎖定範圍內執行 A4 + 清除緩衝區 + A3，
        /// 防止 AutoWrite/AutoVerify 在中間交錯導致回應混亂
        /// </summary>
        public async Task<byte[]?> ResetWdtAndReadRegistersAsync(byte address, int length, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                // A4 WDT reset (Core 版本，不重複獲取鎖)
                await SendRawUartByteAsyncCore(0xA4, cancellationToken, silent: true);
                await Task.Delay(10, cancellationToken);
                // A3 read (Core 版本，內含清除緩衝區 + 發送 + 接收)
                return await ReadMultipleBytesAsyncCore(address, length, cancellationToken);
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 原子化 WDT 重置操作（不含暫存器讀取）
        /// 在同一個鎖定範圍內執行 A4 + 等待 + 清除緩衝區，
        /// 確保 A4 的回應被消費後才釋放鎖
        /// </summary>
        public async Task ResetWdtAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendRawUartByteAsyncCore(0xA4, cancellationToken, silent: true);
                await Task.Delay(10, cancellationToken);
                if (_transport is UsbHidTransport hidTransport)
                {
                    hidTransport.ClearUartRxBuffer();
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<byte[]> GetConfigAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendMxxxxCommandAsync("get?:config", cancellationToken: cancellationToken);
                
                // 根據文件，此指令會回傳 HID Report 0xA1 (二進位結構)
                // 使用專門接收原始位元組的方法
                return await _transport.ReceiveCommandReportAsync(cancellationToken);
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<bool> SaveConfigAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string response = await SendMxxxxCommandAndReceiveResponseAsync("set:config", cancellationToken: cancellationToken);
                bool success = response.Trim().Equals("ACK", StringComparison.OrdinalIgnoreCase);
                _logger.Information($"儲存配置至 Flash: {(success ? "成功" : "失敗")}");
                return success;
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task CreateTaskAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendMxxxxCommandAsync("task:create", cancellationToken: cancellationToken);
                _logger.Information("建立 M8XXX 任務");
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task DeleteTaskAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendMxxxxCommandAsync("task:delete", cancellationToken: cancellationToken);
                _logger.Information("刪除 M8XXX 任務");
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task InitializeTaskAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendMxxxxCommandAsync("init:task", cancellationToken: cancellationToken);
                _logger.Information("初始化任務組件");
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task InitializeGpioAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendMxxxxCommandAsync("init:gpio", cancellationToken: cancellationToken);
                _logger.Information("初始化 GPIOs");
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 重新載入記憶體資料（A6 命令高階包裝）
        /// 提供日誌記錄和錯誤處理
        /// </summary>
        public async Task ReloadMemoryDataAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                _logger.Information("準備重新載入記憶體資料 (A6 命令)");

                // 直接發送 A6 命令（使用 UART:setb 格式）
                string command = "UART:setb:1\nA6\n";
                await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                // 重載可能需要較長時間
                await Task.Delay(50, cancellationToken);

                _logger.Information("記憶體資料重新載入命令已發送");
            }
            catch (Exception ex)
            {
                _logger.Error($"重新載入記憶體資料失敗: {ex.Message}");
                throw;
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 寫入 eFuse（A7/A8 命令高階包裝）
        /// 提供安全檢查、確認機制和詳細日誌
        /// ⚠️ 警告：eFuse 寫入不可逆！
        /// </summary>
        /// <param name="address">eFuse 起始位址</param>
        /// <param name="length">要寫入的位元組數（1 = 使用 A7，> 1 = 使用 A8）</param>
        /// <param name="confirmed">是否已確認此危險操作（必須為 true 才能執行）</param>
        /// <param name="cancellationToken">取消標記</param>
        public async Task ProgramEfuseAsync(uint address, byte length = 1, bool confirmed = false, CancellationToken cancellationToken = default)
        {
            // 安全檢查：必須明確確認
            if (!confirmed)
            {
                _logger.Error("eFuse 寫入操作被拒絕：未確認（必須設定 confirmed = true）");
                throw new InvalidOperationException("eFuse 寫入操作需要明確確認。此操作不可逆！");
            }

            await _lock.WaitAsync(cancellationToken);
            try
            {
                if (length == 0)
                {
                    _logger.Warning("eFuse 寫入：長度為 0，忽略操作");
                    return;
                }

                // NOTE: VCC 電壓檢查已由呼叫端 (ExecuteBurnAsync) 負責，此處不再重複檢查

                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                string addressHex = address.ToString($"X{addressHexDigits}");

                if (length == 1)
                {
                    // 使用 A7 命令（單個 eFuse）
                    if (!HideRegisterDetails)
                        _logger.Warning($"⚠️ 準備寫入單個 eFuse (A7)：位址=0x{addressHex}");
                    _logger.Warning("⚠️ 此操作不可逆！eFuse 一旦寫入無法恢復");

                    string command = $"UART:setb:{1 + addressHexDigits / 2}\nA7{addressHex}\n";
                    await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                    await Task.Delay(100, cancellationToken);
                    if (!HideRegisterDetails)
                        _logger.Information($"eFuse 寫入命令已發送 (A7)：位址=0x{addressHex}");
                }
                else
                {
                    // 使用 A8 命令（多個 eFuse）
                    if (!HideRegisterDetails)
                        _logger.Warning($"⚠️ 準備批次寫入 eFuse (A8)：起始位址=0x{addressHex}, 長度={length}");
                    _logger.Warning("⚠️ 此操作不可逆！eFuse 一旦寫入無法恢復");

                    string command = $"UART:setb:{1 + addressHexDigits / 2 + 1}\nA8{addressHex}{length:X2}\n";
                    await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                    int delay = Math.Max(100, length * 20);
                    await Task.Delay(delay, cancellationToken);
                    if (!HideRegisterDetails)
                        _logger.Information($"eFuse 批次寫入命令已發送 (A8)：起始位址=0x{addressHex}, 長度={length}");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"eFuse 寫入失敗: {ex.Message}");
                throw;
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 執行握手操作（A9 命令高階包裝）
        /// 提供完整的握手驗證和日誌記錄
        /// </summary>
        /// <param name="data">要發送的握手資料位元組</param>
        /// <param name="expectedResponse">預期的回應位元組（null = 不驗證）</param>
        /// <param name="cancellationToken">取消標記</param>
        /// <returns>裝置回應的位元組</returns>
        public async Task<byte> PerformHandshakeAsync(byte data, byte? expectedResponse = null, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                if (!HideRegisterDetails)
                    _logger.Information($"執行握手操作 (A9)：發送=0x{data:X2}");

                // 發送 A9 命令
                string command = $"UART:setb:2\nA9{data:X2}\n";
                await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                // 等待回應
                await Task.Delay(10, cancellationToken);

                // 接收回應（需要實作適當的接收邏輯）
                // 注意：此處假設 Transport 層提供 ReceiveDataAsync 方法
                byte[] responseData;
                using (var cts = new CancellationTokenSource(2000))
                {
                    try
                    {
                        if (_transport is UsbHidTransport hidTransport)
                        {
                            responseData = await hidTransport.ReceiveUartDataAsync(cts.Token);
                        }
                        else
                        {
                            responseData = await _transport.ReceiveDataAsync(cts.Token);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        _logger.Error("握手操作超時：未收到回應");
                        throw new TimeoutException("握手操作超時：未收到裝置回應");
                    }
                }

                if (responseData == null || responseData.Length == 0)
                {
                    _logger.Error("握手操作失敗：無回應資料");
                    throw new InvalidOperationException("握手操作失敗：裝置未回應");
                }

                byte response = responseData[0];

                // 驗證回應
                if (expectedResponse.HasValue && response != expectedResponse.Value)
                {
                    if (!HideRegisterDetails)
                        _logger.Warning($"握手回應不符預期：發送=0x{data:X2}, 預期=0x{expectedResponse:X2}, 實際=0x{response:X2}");
                }
                else
                {
                    if (!HideRegisterDetails)
                        _logger.Information($"握手成功：發送=0x{data:X2}, 接收=0x{response:X2}");
                }

                return response;
            }
            catch (Exception ex)
            {
                _logger.Error($"握手操作失敗: {ex.Message}");
                throw;
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 設置 Watchdog Timer 值 (寫入 0x84 暫存器)
        /// </summary>
        /// <param name="timerValue">定時器值 (單位: 125ms)</param>
        /// <param name="cancellationToken">取消令牌</param>
        public async Task SetWatchdogTimerAsync(byte timerValue, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                int totalMs = timerValue * 125;
                _logger.Information($"[SetWDT] 設置 Watchdog Timer: {timerValue} × 125ms = {totalMs}ms");

                // 使用 A0 命令寫入單個暫存器: A0[Addr][Data]
                // UART:setb:3 表示發送 3 字節: A0 84 {value}
                string command = $"UART:setb:3\nA084{timerValue:X2}\n";
                await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                // 等待寫入完成
                await Task.Delay(10, cancellationToken);

                // 發送 A4 命令重置 WDT 確認設置成功（使用 Core 版本避免死鎖）
                await SendRawUartByteAsyncCore(0xA4, cancellationToken, silent: false);

                _logger.Information("[SetWDT] Watchdog Timer 設置完成並已重置");
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 設置 Auto Reload Off 位元 (寫入 0x86 暫存器)
        /// </summary>
        /// <param name="value">0x01 = 關閉自動重載, 0x00 = 恢復自動重載</param>
        /// <param name="cancellationToken">取消令牌</param>
        public async Task SetAutoReloadOffAsync(byte value, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                // 使用 A0 命令寫入暫存器: A0[Addr][Data]
                // UART:setb:3 表示發送 3 字節: A0 86 {value}
                string command = $"UART:setb:3\nA086{value:X2}\n";
                await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                await Task.Delay(10, cancellationToken);
                if (!HideRegisterDetails)
                    _logger.Information($"[AutoReload] Set register 0x86 = 0x{value:X2}");
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 設置 eFuse Write Enable 位元 (寫入 0x85 暫存器)
        /// </summary>
        /// <param name="value">0x01 = 啟用寫入, 0x00 = 禁用寫入</param>
        /// <param name="cancellationToken">取消令牌</param>
        public async Task SetWriteEnableAsync(byte value, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                // 使用 A0 命令寫入暫存器: A0[Addr][Data]
                // UART:setb:3 表示發送 3 字節: A0 85 {value}
                string command = $"UART:setb:3\nA085{value:X2}\n";
                await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                await Task.Delay(10, cancellationToken);
                if (!HideRegisterDetails)
                    _logger.Information($"[WriteEnable] Set register 0x85 = 0x{value:X2}");
            }
            finally
            {
                _lock.Release();
            }
        }

        // IHardwareInterface 實作
        public Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
        {
            return Task.FromResult((uint)0); // M8XXX 指令集主要透過 UART 回傳
        }

        public Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
        {
            // Deprecated: Use A0 command via UART instead
            return Task.CompletedTask;
        }

        public Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new uint[count]);
        }

        public Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<Dictionary<uint, uint>> ReadRegisterRangeAsync(uint startAddress, uint endAddress, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new Dictionary<uint, uint>());
        }

        /// <summary>
        /// 清除 UART 接收緩衝區
        /// </summary>
        public void ClearUartRxBuffer()
        {
            if (_transport is UsbHidTransport hidTransport)
            {
                hidTransport.ClearUartRxBuffer();
                _logger.Debug("[MxxxxProtocol] UART RX buffer cleared");
            }
        }

        /// <summary>
        /// 發送原始 UART 命令位元組（透過 UART:setb 格式）- Core 版本（無鎖）
        /// 用於在已獲取鎖的上下文中調用
        /// </summary>
        private async Task SendRawUartByteAsyncCore(byte data, CancellationToken cancellationToken, bool silent)
        {
            string command = $"UART:setb:1\n{data:X2}\n";
            await _transport.SendCommandAsync(command, silent, cancellationToken);

            if (!silent && !HideRegisterDetails)
            {
                _logger.Debug($"發送原始 UART 位元組: 0x{data:X2}");
            }
        }

        /// <summary>
        /// 讀取多個暫存器 Core 版本（無鎖）
        /// 用於在已獲取鎖的上下文中調用（如 ResetWdtAndReadRegistersAsync）
        /// </summary>
        private async Task<byte[]?> ReadMultipleBytesAsyncCore(byte address, int length, CancellationToken cancellationToken)
        {
            // 清除 UART RX 緩衝區中的殘留資料（例如 A4 WDT 回應的 1 byte）
            if (_transport is UsbHidTransport hidTransportForClear)
            {
                hidTransportForClear.ClearUartRxBuffer();
            }

            // A3 命令: 讀取多個暫存器
            // UART:setb:3 表示發送 3 字節: A3 [Addr] [Length]
            string command = $"UART:setb:3\nA3{address:X2}{length:X2}\n";
            await _transport.SendCommandAsync(command, silent: false, cancellationToken: cancellationToken);

            if (!HideRegisterDetails)
                _logger.Debug($"[A3 Read] Sent command to read {length} registers from 0x{address:X2}");

            // 等待 UART 回應
            await Task.Delay(20, cancellationToken);

            // 接收 UART 資料
            byte[] responseData;
            using (var cts = new CancellationTokenSource(1000))
            {
                try
                {
                    if (_transport is UsbHidTransport hidTransport)
                    {
                        responseData = await hidTransport.ReceiveUartDataAsync(cts.Token);
                    }
                    else
                    {
                        responseData = await _transport.ReceiveDataAsync(cts.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    if (!HideRegisterDetails)
                        _logger.Warning($"[A3 Read] Timeout waiting for response (Addr=0x{address:X2}, Len={length})");
                    return null;
                }
            }

            if (responseData == null || responseData.Length < length)
            {
                _logger.Warning($"[A3 Read] Insufficient data received: expected {length}, got {responseData?.Length ?? 0}");
                return null;
            }

            if (!HideRegisterDetails)
                _logger.Debug($"[A3 Read] Successfully read {responseData.Length} bytes from 0x{address:X2}");
            return responseData;
        }

        /// <summary>
        /// 發送原始 UART 命令位元組（透過 UART:setb 格式）
        /// 用於直接發送 A0-A9 命令
        /// </summary>
        public async Task SendRawUartByteAsync(byte data, CancellationToken cancellationToken = default, bool silent = false)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendRawUartByteAsyncCore(data, cancellationToken, silent);
            }
            finally
            {
                _lock.Release();
            }
        }

        #region Chip Identification

        // Chip ID lookup tables (from V0 StaticProperty.cs)
        private static readonly string?[] ChipMap = { null, "M8420", "M8322", "M8421", "M8323", "M8160", "M8123", "M8314" };
        private static readonly string[] VersionMap = { "A", "B", "C", "D", "E", "F", "G", "H" };

        /// <summary>
        /// 讀取晶片 ID（從暫存器 0x80 讀取 2 bytes）並解碼為晶片名稱
        /// </summary>
        public async Task<string?> ReadChipIdentificationAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                var bytes = await ReadMultipleBytesAsyncCore(0x80, 2, cancellationToken);
                if (bytes == null || bytes.Length < 2)
                {
                    _logger.Warning("[ChipID] 無法讀取晶片 ID：回應不足 2 bytes");
                    return null;
                }

                _logger.Debug($"[ChipID] Raw bytes: 0x{bytes[0]:X2} 0x{bytes[1]:X2}");
                return DecodeChipId(bytes[0], bytes[1]);
            }
            catch (Exception ex)
            {
                _logger.Error($"[ChipID] 讀取晶片 ID 失敗: {ex.Message}");
                return null;
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// 讀取 eFuse 燒錄狀態（從暫存器 0x8E 讀取 1 byte）
        /// Bit layout: [7:6]=VCC電壓, [5]=Bank1狀態, [4]=Bank0狀態, [3:0]=reserved
        /// </summary>
        public async Task<EfuseBurnStatus?> ReadEfuseBurnStatusAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                var bytes = await ReadMultipleBytesAsyncCore(0x8E, 1, cancellationToken);
                if (bytes == null || bytes.Length < 1)
                {
                    _logger.Warning("[EfuseStatus] 無法讀取 eFuse 燒錄狀態：回應不足 1 byte");
                    return null;
                }

                byte raw = bytes[0];
                bool bank0 = (raw & 0x10) != 0; // bit4
                bool bank1 = (raw & 0x20) != 0; // bit5
                byte vcc = (byte)((raw >> 6) & 0x03); // bits [7:6]

                _logger.Debug($"[EfuseStatus] Raw: 0x{raw:X2}, Bank0={bank0}, Bank1={bank1}, VCC={vcc}");
                return new EfuseBurnStatus(raw, bank0, bank1, vcc);
            }
            catch (Exception ex)
            {
                _logger.Error($"[EfuseStatus] 讀取 eFuse 燒錄狀態失敗: {ex.Message}");
                return null;
            }
            finally
            {
                _lock.Release();
            }
        }

        private static string? DecodeChipId(byte idByte, byte versionByte)
        {
            if (idByte == 0 || idByte >= ChipMap.Length) return null;
            string? chipBase = ChipMap[idByte];
            if (chipBase == null) return null;

            string ver0 = VersionMap[(versionByte >> 5) & 0x07];
            string ver1 = VersionMap[(versionByte >> 2) & 0x07];
            return $"{chipBase}{ver0}{ver1}";
        }

        #endregion

        public void Dispose()
        {
            if (_disposed) return;
            // _lock is owned by UartChannelLock singleton — do not dispose here
            _disposed = true;
        }
    }
}
