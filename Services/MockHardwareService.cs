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
            throw new InvalidOperationException("尚未連線到硬體");

        // 如果暫存器已有值，返回該值
        if (_registerValues.TryGetValue(address, out uint value))
        {
            return value;
        }

        // 否則返回隨機值（模擬硬體讀取）
        uint randomValue = (uint)_random.Next(0, int.MaxValue);
        _registerValues[address] = randomValue;
        return randomValue;
    }

    /// <summary>
    /// 寫入暫存器（模擬）
    /// </summary>
    public void WriteRegister(uint address, uint value)
    {
        if (!_isConnected)
            throw new InvalidOperationException("尚未連線到硬體");

        // 儲存寫入的值
        _registerValues[address] = value;
    }

    /// <summary>
    /// 連線（模擬）
    /// </summary>
    public bool Connect()
    {
        _isConnected = true;
        return true;
    }

    /// <summary>
    /// 斷線（模擬）
    /// </summary>
    public void Disconnect()
    {
        _isConnected = false;
        _registerValues.Clear();
    }
}
