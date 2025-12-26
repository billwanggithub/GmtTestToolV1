namespace GmtTestTool.Services;

/// <summary>
/// 模擬硬體服務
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
    /// 讀取暫存器（模擬）
    /// </summary>
    public uint ReadRegister(uint address)
    {
        if (!_isConnected)
        {
            _logger.Error("嘗試讀取暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 使用信號量保護對 _registerValues 的訪問，避免與寫入操作競爭
        _semaphore.Wait();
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
    /// 寫入暫存器（模擬）
    /// </summary>
    public void WriteRegister(uint address, uint value)
    {
        if (!_isConnected)
        {
            _logger.Error("嘗試寫入暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 使用信號量保護對 _registerValues 的訪問，避免與讀取操作競爭
        _semaphore.Wait();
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
    /// 連線（模擬）
    /// </summary>
    public bool Connect()
    {
        _isConnected = true;
        _logger.Notice("[Mock] 模擬硬體已連線");
        return true;
    }

    /// <summary>
    /// 斷線（模擬）
    /// </summary>
    public void Disconnect()
    {
        _isConnected = false;
        int count = _registerValues.Count;
        _registerValues.Clear();
        _logger.Information($"[Mock] 模擬硬體已斷線，清除 {count} 個快取暫存器值");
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
        Disconnect();
        _semaphore?.Dispose();
    }
}
