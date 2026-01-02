using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services;

/// <summary>
/// 可測試的硬體服務
/// 支援命令記錄、錯誤注入、多位元組操作等測試功能
/// </summary>
public class TestableHardwareService : IHardwareInterface
{
    private readonly ILogger _logger;
    private readonly ErrorInjectionConfig _errorConfig;
    private readonly Dictionary<uint, uint> _registerMemory = new();
    private readonly SemaphoreSlim _operationLock = new SemaphoreSlim(1, 1);
    private bool _disposed;
    private bool _isConnected;

    /// <summary>協議類型（用於命令記錄）</summary>
    public string Protocol { get; set; } = "UART";

    /// <summary>I2C 設備地址（僅用於 I2C 協議）</summary>
    public string DeviceAddress { get; set; } = "0x00";

    /// <summary>位址寬度（位元數）</summary>
    public uint AddressSize { get; set; } = 8;

    /// <summary>數值寬度（位元數）</summary>
    public uint ValueSize { get; set; } = 8;

    /// <summary>是否已連線</summary>
    public bool IsConnected => _isConnected;

    /// <summary>命令日誌集合（Observable，可綁定 UI）</summary>
    public ObservableCollection<CommandLog> CommandLogs { get; } = new();

    /// <summary>讀取操作總次數</summary>
    public int TotalReads { get; private set; }

    /// <summary>寫入操作總次數</summary>
    public int TotalWrites { get; private set; }

    /// <summary>成功操作次數</summary>
    public int SuccessCount { get; private set; }

    /// <summary>失敗操作次數</summary>
    public int FailureCount { get; private set; }

    /// <summary>平均延遲時間（毫秒）</summary>
    public double AverageDelayMs { get; private set; }

    private readonly List<int> _delayHistory = new();

    /// <summary>
    /// 建構函式
    /// </summary>
    public TestableHardwareService(ILogger logger, ErrorInjectionConfig errorConfig)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _errorConfig = errorConfig ?? throw new ArgumentNullException(nameof(errorConfig));

        _logger.Debug("[TestableService] 初始化可測試硬體服務");
    }

    /// <summary>
    /// 異步連線到硬體（模擬）
    /// </summary>
    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(10, cancellationToken); // 模擬連線延遲
        _isConnected = true;
        _logger.Information("[TestableService] 模擬連線成功");
        return true;
    }

    /// <summary>
    /// 異步斷開連線（模擬）
    /// </summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(10, cancellationToken); // 模擬斷線延遲
        _isConnected = false;
        _logger.Information("[TestableService] 模擬斷開連線");
    }

    /// <summary>
    /// 異步讀取單一暫存器
    /// </summary>
    public async Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            TotalReads++;
            var stopwatch = Stopwatch.StartNew();

            // 模擬延遲
            var delay = _errorConfig.GetRandomDelay();
            if (delay > 0)
            {
                await Task.Delay(delay, cancellationToken);
            }

            // 錯誤注入：超時
            if (_errorConfig.ShouldInjectTimeout())
            {
                stopwatch.Stop();
                LogCommand("Read", $"R:{FormatAddress(address)}", "TIMEOUT", false, (int)stopwatch.ElapsedMilliseconds, "模擬超時錯誤");
                FailureCount++;
                throw new TimeoutException($"模擬讀取超時：位址 0x{FormatAddress(address)}");
            }

            // 錯誤注入：讀取錯誤
            if (_errorConfig.ShouldInjectReadError())
            {
                stopwatch.Stop();
                LogCommand("Read", $"R:{FormatAddress(address)}", "ERROR", false, (int)stopwatch.ElapsedMilliseconds, "模擬讀取錯誤");
                FailureCount++;
                throw new InvalidOperationException($"模擬讀取錯誤：位址 0x{FormatAddress(address)}");
            }

            // 正常讀取
            if (!_registerMemory.ContainsKey(address))
            {
                // 如果沒有記錄，產生隨機值
                _registerMemory[address] = (uint)Random.Shared.Next(0, 256);
            }

            uint value = _registerMemory[address];

            stopwatch.Stop();
            int duration = (int)stopwatch.ElapsedMilliseconds;
            _delayHistory.Add(duration);
            AverageDelayMs = _delayHistory.Average();

            string command = FormatReadCommand(address);
            string response = FormatReadResponse(address, value);

            LogCommand("Read", command, response, true, duration);
            SuccessCount++;

            _logger.Debug($"[TestableService] 讀取 0x{FormatAddress(address)} = 0x{FormatValue(value)}");

            return value;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>
    /// 異步寫入單一暫存器
    /// </summary>
    public async Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            TotalWrites++;
            var stopwatch = Stopwatch.StartNew();

            // 模擬延遲
            var delay = _errorConfig.GetRandomDelay();
            if (delay > 0)
            {
                await Task.Delay(delay, cancellationToken);
            }

            // 錯誤注入：超時
            if (_errorConfig.ShouldInjectTimeout())
            {
                stopwatch.Stop();
                LogCommand("Write", $"W:{FormatAddress(address)}:{FormatValue(value)}", "TIMEOUT", false, (int)stopwatch.ElapsedMilliseconds, "模擬超時錯誤");
                FailureCount++;
                throw new TimeoutException($"模擬寫入超時：位址 0x{FormatAddress(address)}");
            }

            // 錯誤注入：寫入錯誤
            if (_errorConfig.ShouldInjectWriteError())
            {
                stopwatch.Stop();
                LogCommand("Write", $"W:{FormatAddress(address)}:{FormatValue(value)}", "ERROR", false, (int)stopwatch.ElapsedMilliseconds, "模擬寫入錯誤");
                FailureCount++;
                throw new InvalidOperationException($"模擬寫入錯誤：位址 0x{FormatAddress(address)}");
            }

            // 正常寫入
            _registerMemory[address] = value;

            // 錯誤注入：驗證錯誤（實際寫入值與預期不同）
            if (_errorConfig.ShouldInjectVerifyError())
            {
                _registerMemory[address] = value ^ 0x01;  // 翻轉最低位元，模擬寫入失敗
            }

            stopwatch.Stop();
            int duration = (int)stopwatch.ElapsedMilliseconds;
            _delayHistory.Add(duration);
            AverageDelayMs = _delayHistory.Average();

            string command = FormatWriteCommand(address, value);
            string response = "OK";

            LogCommand("Write", command, response, true, duration);
            SuccessCount++;

            _logger.Debug($"[TestableService] 寫入 0x{FormatAddress(address)} = 0x{FormatValue(value)}");
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>
    /// 異步讀取多個暫存器
    /// </summary>
    public async Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var stopwatch = Stopwatch.StartNew();
            var values = new uint[count];

            for (int i = 0; i < count; i++)
            {
                uint address = startAddress + (uint)i;

                if (!_registerMemory.ContainsKey(address))
                {
                    _registerMemory[address] = (uint)Random.Shared.Next(0, 256);
                }

                values[i] = _registerMemory[address];
            }

            stopwatch.Stop();
            int duration = (int)stopwatch.ElapsedMilliseconds;
            _delayHistory.Add(duration);
            AverageDelayMs = _delayHistory.Average();

            string command = $"READ_MULTI:{FormatAddress(startAddress)}:{count}";
            string response = string.Join(",", values.Select(v => FormatValue(v)));

            LogCommand("ReadMulti", command, response, true, duration);
            TotalReads += count;
            SuccessCount++;

            _logger.Debug($"[TestableService] 多位元組讀取：起始=0x{FormatAddress(startAddress)}, 數量={count}");

            return values;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>
    /// 異步寫入多個暫存器
    /// </summary>
    public async Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var stopwatch = Stopwatch.StartNew();

            for (int i = 0; i < values.Length; i++)
            {
                uint address = startAddress + (uint)i;
                _registerMemory[address] = values[i];
            }

            stopwatch.Stop();
            int duration = (int)stopwatch.ElapsedMilliseconds;
            _delayHistory.Add(duration);
            AverageDelayMs = _delayHistory.Average();

            string command = $"WRITE_MULTI:{FormatAddress(startAddress)}:{string.Join(",", values.Select(v => FormatValue(v)))}";
            string response = "OK";

            LogCommand("WriteMulti", command, response, true, duration);
            TotalWrites += values.Length;
            SuccessCount++;

            _logger.Debug($"[TestableService] 多位元組寫入：起始=0x{FormatAddress(startAddress)}, 數量={values.Length}");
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
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new Dictionary<uint, uint>();

            for (uint address = startAddress; address <= endAddress; address++)
            {
                if (!_registerMemory.ContainsKey(address))
                {
                    _registerMemory[address] = (uint)Random.Shared.Next(0, 256);
                }

                result[address] = _registerMemory[address];
            }

            stopwatch.Stop();
            int duration = (int)stopwatch.ElapsedMilliseconds;
            _delayHistory.Add(duration);
            AverageDelayMs = _delayHistory.Average();

            int count = (int)(endAddress - startAddress + 1);
            string command = $"READ_RANGE:{FormatAddress(startAddress)}-{FormatAddress(endAddress)}";
            string response = $"{count} registers";

            LogCommand("ReadRange", command, response, true, duration);
            TotalReads += count;
            SuccessCount++;

            _logger.Debug($"[TestableService] 範圍讀取：0x{FormatAddress(startAddress)}-0x{FormatAddress(endAddress)}，共 {count} 個暫存器");

            return result;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>
    /// 格式化位址為十六進位字串
    /// </summary>
    private string FormatAddress(uint address)
    {
        int hexDigits = (int)Math.Ceiling(AddressSize / 4.0);
        return address.ToString($"X{hexDigits}");
    }

    /// <summary>
    /// 格式化數值為十六進位字串
    /// </summary>
    private string FormatValue(uint value)
    {
        int hexDigits = (int)Math.Ceiling(ValueSize / 4.0);
        return value.ToString($"X{hexDigits}");
    }

    /// <summary>
    /// 格式化讀取命令（根據協議）
    /// </summary>
    private string FormatReadCommand(uint address)
    {
        return Protocol.ToLower() switch
        {
            "i2c" => $"I2C_READ:{DeviceAddress}:{FormatAddress(address)}",
            "uart" => $"R:{FormatAddress(address)}",
            _ => $"R:{FormatAddress(address)}"
        };
    }

    /// <summary>
    /// 格式化寫入命令（根據協議）
    /// </summary>
    private string FormatWriteCommand(uint address, uint value)
    {
        return Protocol.ToLower() switch
        {
            "i2c" => $"I2C_WRITE:{DeviceAddress}:{FormatAddress(address)}:{FormatValue(value)}",
            "uart" => $"W:{FormatAddress(address)}:{FormatValue(value)}",
            _ => $"W:{FormatAddress(address)}:{FormatValue(value)}"
        };
    }

    /// <summary>
    /// 格式化讀取回應（根據協議）
    /// </summary>
    private string FormatReadResponse(uint address, uint value)
    {
        return Protocol.ToLower() switch
        {
            "i2c" => FormatValue(value),
            "uart" => $"{FormatAddress(address)}:{FormatValue(value)}",
            _ => $"{FormatAddress(address)}:{FormatValue(value)}"
        };
    }

    /// <summary>
    /// 記錄命令日誌
    /// </summary>
    private void LogCommand(string commandType, string command, string response, bool success, int durationMs, string? errorMessage = null)
    {
        var log = new CommandLog
        {
            Timestamp = DateTime.Now,
            CommandType = commandType,
            Protocol = Protocol,
            Command = command,
            Response = response,
            Success = success,
            DurationMs = durationMs,
            ErrorMessage = errorMessage
        };

        // 在 UI 執行緒上新增日誌
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            CommandLogs.Add(log);

            // 限制日誌數量，保留最新 1000 條
            if (CommandLogs.Count > 1000)
            {
                CommandLogs.RemoveAt(0);
            }
        });
    }

    /// <summary>
    /// 清除所有命令日誌
    /// </summary>
    public void ClearLogs()
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            CommandLogs.Clear();
        });

        _logger.Information("[TestableService] 已清除命令日誌");
    }

    /// <summary>
    /// 重置統計資訊
    /// </summary>
    public void ResetStatistics()
    {
        TotalReads = 0;
        TotalWrites = 0;
        SuccessCount = 0;
        FailureCount = 0;
        _delayHistory.Clear();
        AverageDelayMs = 0;

        _logger.Information("[TestableService] 已重置統計資訊");
    }

    /// <summary>
    /// 清除暫存器記憶體
    /// </summary>
    public void ClearMemory()
    {
        _registerMemory.Clear();
        _logger.Information("[TestableService] 已清除暫存器記憶體");
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _operationLock?.Dispose();
        _disposed = true;
    }
}
