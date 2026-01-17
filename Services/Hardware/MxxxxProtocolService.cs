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

        private async Task SendMxxxxCommandAsync(string subCommand, CancellationToken cancellationToken = default, bool silent = false)
        {
            string command = $"M8XXX:{subCommand}\n";
            await _transport.SendCommandAsync(command, cancellationToken, silent);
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

        public async Task<string> ExitProgrammingModeAsync(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                await SendMxxxxCommandAsync("pgmexit", cancellationToken: cancellationToken);
                _logger.Information("退出 PGM 模式");
                return "Command Sent";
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

        public async Task WriteByteAsync(byte address, byte data, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string cmd = $"write:{address:X2}:{data:X2}";
                await SendMxxxxCommandAsync(cmd, cancellationToken: cancellationToken);
                _logger.Debug($"M8XXX 寫入暫存器: 0x{address:X2} = 0x{data:X2}");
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

        public async Task<byte> ReadByteAsync(byte address, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string cmd = $"read:{address:X2}";
                await SendMxxxxCommandAsync(cmd, cancellationToken: cancellationToken);
                _logger.Debug($"M8XXX 讀取暫存器指令已發送: 0x{address:X2}");
                return 0;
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

        public async Task BlindWriteAsync(byte data, CancellationToken cancellationToken = default, bool silent = false)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string cmd = $"bwrite:{data:X2}";
                await SendMxxxxCommandAsync(cmd, cancellationToken, silent);
                
                if (!silent)
                {
                    _logger.Debug($"M8XXX 盲寫: 0x{data:X2}");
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

        public async Task SetWatchdogTimerAsync(int timeout, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                string cmd = $"wdt:set:{timeout:X2}";
                await SendMxxxxCommandAsync(cmd, cancellationToken: cancellationToken);
                _logger.Information($"設定 WDT: {timeout}");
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

        // IHardwareInterface 實作
        public Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
        {
            return Task.FromResult((uint)0); // M8XXX 指令集主要透過 UART 回傳
        }

        public async Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
        {
            await WriteByteAsync((byte)address, (byte)value, cancellationToken);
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

        public void Dispose()
        {
            if (_disposed) return;
            _lock.Dispose();
            _disposed = true;
        }
    }
}
