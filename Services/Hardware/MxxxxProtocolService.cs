using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
        private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);
        private bool _disposed;

        public uint AddressSize { get; set; } = 8;
        public uint ValueSize { get; set; } = 8;
        public bool IsConnected => _transport.IsConnected;

        public MxxxxProtocolService(ITransportLayer transport, ILogger logger, IPwmService pwmService)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _pwmService = pwmService ?? throw new ArgumentNullException(nameof(pwmService));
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

        public async Task WriteMultipleBytesAsync(byte address, byte[] data, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string hex = string.Join("", data.Select(b => b.ToString("X2")));
                string cmd = $"awrite:{address:X2}:{data.Length:X2}:{hex}";
                await SendMxxxxCommandAsync(cmd, cancellationToken: cancellationToken);
                _logger.Debug($"M8XXX 批次寫入: Addr=0x{address:X2}, Len={data.Length}");
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<byte[]> ReadMultipleBytesAsync(byte address, int length, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string cmd = $"aread:{address:X2}:{length:X2}";
                await SendMxxxxCommandAsync(cmd, cancellationToken: cancellationToken);
                _logger.Debug($"M8XXX 批次讀取指令已發送: Addr=0x{address:X2}, Len={length}");
                return new byte[length];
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

                int addressHexDigits = (int)Math.Ceiling(AddressSize / 4.0);
                string addressHex = address.ToString($"X{addressHexDigits}");

                if (length == 1)
                {
                    // 使用 A7 命令（單個 eFuse）
                    _logger.Warning($"⚠️ 準備寫入單個 eFuse (A7)：位址=0x{addressHex}");
                    _logger.Warning("⚠️ 此操作不可逆！eFuse 一旦寫入無法恢復");

                    string command = $"UART:setb:{1 + addressHexDigits / 2}\nA7{addressHex}\n";
                    await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                    await Task.Delay(100, cancellationToken);
                    _logger.Information($"eFuse 寫入命令已發送 (A7)：位址=0x{addressHex}");
                }
                else
                {
                    // 使用 A8 命令（多個 eFuse）
                    _logger.Warning($"⚠️ 準備批次寫入 eFuse (A8)：起始位址=0x{addressHex}, 長度={length}");
                    _logger.Warning("⚠️ 此操作不可逆！eFuse 一旦寫入無法恢復");

                    string command = $"UART:setb:{1 + addressHexDigits / 2 + 1}\nA8{addressHex}{length:X2}\n";
                    await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

                    int delay = Math.Max(100, length * 20);
                    await Task.Delay(delay, cancellationToken);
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
                    _logger.Warning($"握手回應不符預期：發送=0x{data:X2}, 預期=0x{expectedResponse:X2}, 實際=0x{response:X2}");
                }
                else
                {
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
        /// 發送原始 UART 命令位元組（透過 UART:setb 格式）
        /// 用於直接發送 A0-A9 命令
        /// </summary>
        public async Task SendRawUartByteAsync(byte data, CancellationToken cancellationToken = default, bool silent = false)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string command = $"UART:setb:1\n{data:X2}\n";
                await _transport.SendCommandAsync(command, silent, cancellationToken);

                if (!silent)
                {
                    _logger.Debug($"發送原始 UART 位元組: 0x{data:X2}");
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _lock.Dispose();
            _disposed = true;
        }
    }
}
