namespace GmtTestTool.Services;

/// <summary>
/// 模擬 I2C 硬體服務
/// 用於測試和展示 I2C 功能，不實際連線到真實硬體
/// </summary>
public class MockI2cService : IHardwareInterface
{
    private readonly ILogger _logger;
    private readonly Dictionary<uint, uint> _registerValues = new();
    private readonly Random _random = new();
    private bool _isConnected;

    /// <summary>I2C 設備地址</summary>
    public string DeviceAddress { get; set; } = "0x00";

    /// <summary>模擬驗證失敗的機率 (0-100)</summary>
    public int VerificationFailureRate { get; set; } = 30;

    public bool IsConnected => _isConnected;

    /// <summary>
    /// 建構函式（透過 DI 注入 Logger）
    /// </summary>
    public MockI2cService(ILogger logger)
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
            _logger.Error("[MockI2C] 嘗試讀取暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 如果暫存器已有值
        if (_registerValues.TryGetValue(address, out uint storedValue))
        {
            // 模擬驗證失敗：有一定機率返回不同的值
            int randomChance = _random.Next(0, 100);
            if (randomChance < VerificationFailureRate)
            {
                // 返回一個不同的 8-bit 隨機值來模擬驗證失敗
                uint corruptedValue = (uint)_random.Next(0, 256);
                _logger.Warning($"[MockI2C] 模擬驗證失敗: 讀取 [設備:{DeviceAddress}] 0x{address:X8} = 0x{corruptedValue:X2} (應為 0x{storedValue:X2})");
                return corruptedValue;
            }

            _logger.Debug($"[MockI2C] 讀取 [設備:{DeviceAddress}] 暫存器 0x{address:X8} = 0x{storedValue:X2} (快取值)");
            return storedValue;
        }

        // 否則返回 8-bit 隨機值（模擬硬體讀取）
        uint randomValue = (uint)_random.Next(0, 256);
        _registerValues[address] = randomValue;
        _logger.Debug($"[MockI2C] 讀取 [設備:{DeviceAddress}] 暫存器 0x{address:X8} = 0x{randomValue:X2} (新隨機值)");
        return randomValue;
    }

    /// <summary>
    /// 寫入暫存器（模擬）
    /// </summary>
    public void WriteRegister(uint address, uint value)
    {
        if (!_isConnected)
        {
            _logger.Error("[MockI2C] 嘗試寫入暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 儲存寫入的值
        _registerValues[address] = value;
        _logger.Debug($"[MockI2C] 寫入 [設備:{DeviceAddress}] 暫存器 0x{address:X8} = 0x{value:X8}");
    }

    /// <summary>
    /// 連線（模擬）
    /// </summary>
    public bool Connect()
    {
        _isConnected = true;
        _logger.Notice($"[MockI2C] 模擬 I2C 硬體已連線（設備地址: {DeviceAddress}）");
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
        _logger.Information($"[MockI2C] 模擬 I2C 硬體已斷線，清除 {count} 個快取暫存器值");
    }
}
