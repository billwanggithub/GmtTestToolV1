namespace WpfApp1.Services;

/// <summary>
/// 模擬硬體服務
/// 用於測試和展示功能，不實際連線到真實硬體
/// </summary>
public class MockHardwareService : IHardwareInterface
{
    private readonly Dictionary<uint, uint> _registerValues = new();
    private readonly Random _random = new();
    private bool _isConnected;

    public bool IsConnected => _isConnected;

    /// <summary>
    /// 讀取暫存器（模擬）
    /// </summary>
    public uint ReadRegister(uint address)
    {
        if (!_isConnected)
        {
            Logger.Error("嘗試讀取暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 如果暫存器已有值，返回該值
        if (_registerValues.TryGetValue(address, out uint value))
        {
            Logger.Debug($"[Mock] 讀取暫存器 0x{address:X8} = 0x{value:X8} (快取值)");
            return value;
        }

        // 否則返回隨機值（模擬硬體讀取）
        uint randomValue = (uint)_random.Next(0, int.MaxValue);
        _registerValues[address] = randomValue;
        Logger.Debug($"[Mock] 讀取暫存器 0x{address:X8} = 0x{randomValue:X8} (新隨機值)");
        return randomValue;
    }

    /// <summary>
    /// 寫入暫存器（模擬）
    /// </summary>
    public void WriteRegister(uint address, uint value)
    {
        if (!_isConnected)
        {
            Logger.Error("嘗試寫入暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        // 儲存寫入的值
        _registerValues[address] = value;
        Logger.Debug($"[Mock] 寫入暫存器 0x{address:X8} = 0x{value:X8}");
    }

    /// <summary>
    /// 連線（模擬）
    /// </summary>
    public bool Connect()
    {
        _isConnected = true;
        Logger.Notice("[Mock] 模擬硬體已連線");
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
        Logger.Information($"[Mock] 模擬硬體已斷線，清除 {count} 個快取暫存器值");
    }
}
