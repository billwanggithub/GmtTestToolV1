using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services;

/// <summary>
/// 模擬硬體服務（完全異步）
/// 用於測試和展示功能，不實際連線到真實硬體
/// </summary>
public class MockHardwareService : IHardwareInterface
{
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _semaphore = new(1, 1); // 互斥鎖，避免並發讀寫競爭
    private readonly Dictionary<uint, uint> _registerValues = new();
    private readonly Random _random = new();
    private bool _isConnected;

    /// <summary>模擬驗證失敗的機率 (0-100)</summary>
    public int VerificationFailureRate { get; set; } = 30;

    /// <summary>模擬 I/O 延遲時間（毫秒）</summary>
    public int SimulatedDelayMs { get; set; } = 5;

    /// <summary>位址寬度（位元數）</summary>
    public uint AddressSize { get; set; } = 8;

    /// <summary>數值寬度（位元數）</summary>
    public uint ValueSize { get; set; } = 8;

    public bool IsConnected => _isConnected;

    /// <summary>
    /// 建構函式（透過 DI 注入 Logger）
    /// </summary>
    public MockHardwareService(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 異步讀取暫存器（模擬）
    /// </summary>
    public async Task<uint> ReadRegisterAsync(uint address, CancellationToken cancellationToken = default)
    {
        if (!_isConnected)
        {
            _logger.Error("嘗試讀取暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 模擬 I/O 延遲
        await Task.Delay(SimulatedDelayMs, cancellationToken);

        // 使用信號量保護對 _registerValues 的訪問，避免與寫入操作競爭
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            // 取得顯示格式
            string addressFormat = GetHexFormat(AddressSize);
            string valueFormat = GetHexFormat(ValueSize);

            // 如果暫存器已有值
            if (_registerValues.TryGetValue(address, out uint storedValue))
            {
                // 模擬驗證失敗：有一定機率返回不同的值
                int randomChance = _random.Next(0, 100);
                if (randomChance < VerificationFailureRate)
                {
                    // 返回一個不同的 8-bit 隨機值來模擬驗證失敗
                    uint corruptedValue = (uint)_random.Next(0, 256);
                    _logger.Warning($"[Mock] 模擬驗證失敗: 讀取 0x{address.ToString(addressFormat)} = 0x{corruptedValue.ToString(valueFormat)} (應為 0x{storedValue.ToString(valueFormat)})");
                    return corruptedValue;
                }

                _logger.Debug($"[Mock] 讀取暫存器 0x{address.ToString(addressFormat)} = 0x{storedValue.ToString(valueFormat)} (快取值)");
                return storedValue;
            }

            // 否則返回 8-bit 隨機值（模擬硬體讀取）
            uint randomValue = (uint)_random.Next(0, 256);
            _registerValues[address] = randomValue;
            _logger.Debug($"[Mock] 讀取暫存器 0x{address.ToString(addressFormat)} = 0x{randomValue.ToString(valueFormat)} (新隨機值)");
            return randomValue;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 異步寫入暫存器（模擬）
    /// </summary>
    public async Task WriteRegisterAsync(uint address, uint value, CancellationToken cancellationToken = default)
    {
        if (!_isConnected)
        {
            _logger.Error("嘗試寫入暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 模擬 I/O 延遲
        await Task.Delay(SimulatedDelayMs, cancellationToken);

        // 使用信號量保護對 _registerValues 的訪問，避免與讀取操作競爭
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            // 取得顯示格式
            string addressFormat = GetHexFormat(AddressSize);
            string valueFormat = GetHexFormat(ValueSize);

            // 儲存寫入的值
            _registerValues[address] = value;
            _logger.Debug($"[Mock] 寫入暫存器 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 異步連線（模擬）
    /// </summary>
    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(10, cancellationToken); // 模擬連線延遲
        _isConnected = true;
        _logger.Notice("[Mock] 模擬硬體已連線");
        return true;
    }

    /// <summary>
    /// 異步斷線（模擬）
    /// </summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(10, cancellationToken); // 模擬斷線延遲
        _isConnected = false;
        int count = _registerValues.Count;
        _registerValues.Clear();
        _logger.Information($"[Mock] 模擬硬體已斷線，清除 {count} 個快取暫存器值");
    }

    /// <summary>
    /// 異步讀取多個暫存器（模擬，使用 Task.WhenAll 並行讀取）
    /// </summary>
    public async Task<uint[]> ReadMultipleRegistersAsync(uint startAddress, int count, CancellationToken cancellationToken = default)
    {
        if (!_isConnected)
        {
            _logger.Error("嘗試讀取多個暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 使用並行讀取（模擬真實的並行 I/O）
        var tasks = Enumerable.Range(0, count)
            .Select(i => ReadRegisterAsync(startAddress + (uint)i, cancellationToken));

        var values = await Task.WhenAll(tasks);

        string addressFormat = GetHexFormat(AddressSize);
        _logger.Debug($"[Mock] 多位元組讀取：起始=0x{startAddress.ToString(addressFormat)}, 數量={count}");
        return values;
    }

    /// <summary>
    /// 異步寫入多個暫存器（模擬，使用 Task.WhenAll 並行寫入）
    /// </summary>
    public async Task WriteMultipleRegistersAsync(uint startAddress, uint[] values, CancellationToken cancellationToken = default)
    {
        if (!_isConnected)
        {
            _logger.Error("嘗試寫入多個暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 使用並行寫入（模擬真實的並行 I/O）
        var tasks = values.Select((value, i) =>
            WriteRegisterAsync(startAddress + (uint)i, value, cancellationToken));

        await Task.WhenAll(tasks);

        string addressFormat = GetHexFormat(AddressSize);
        _logger.Debug($"[Mock] 多位元組寫入：起始=0x{startAddress.ToString(addressFormat)}, 數量={values.Length}");
    }

    /// <summary>
    /// 異步讀取位址範圍內的所有暫存器（模擬，使用 Task.WhenAll 並行讀取）
    /// </summary>
    public async Task<Dictionary<uint, uint>> ReadRegisterRangeAsync(uint startAddress, uint endAddress, CancellationToken cancellationToken = default)
    {
        if (!_isConnected)
        {
            _logger.Error("嘗試讀取暫存器範圍但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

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
        string addressFormat = GetHexFormat(AddressSize);
        _logger.Debug($"[Mock] 範圍讀取：0x{startAddress.ToString(addressFormat)}-0x{endAddress.ToString(addressFormat)}，共 {count} 個暫存器");

        return result;
    }

    /// <summary>
    /// 根據位元大小計算十六進位顯示格式
    /// </summary>
    private string GetHexFormat(uint sizeInBits)
    {
        int hexDigits = (int)((sizeInBits + 3) / 4);
        return $"X{hexDigits}";
    }

    /// <summary>
    /// 釋放資源（包含 SemaphoreSlim）
    /// </summary>
    public void Dispose()
    {
        DisconnectAsync().GetAwaiter().GetResult();
        _semaphore?.Dispose();
    }
}
