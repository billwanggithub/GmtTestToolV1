namespace GmtTestTool.Services;

/// <summary>
/// 模擬 I2C 硬體服務
/// 用於測試和展示 I2C 功能，不實際連線到真實硬體
/// </summary>
public class MockI2cService : IHardwareInterface
{
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _semaphore = new(1, 1); // 互斥鎖，避免並發讀寫競爭
    private readonly Dictionary<uint, uint> _registerValues = new();
    private readonly Random _random = new();
    private bool _isConnected;

    /// <summary>I2C 設備地址</summary>
    public string DeviceAddress { get; set; } = "0x00";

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
                    _logger.Warning($"[MockI2C] 模擬驗證失敗: 讀取 [設備:{DeviceAddress}] 0x{address.ToString(addressFormat)} = 0x{corruptedValue.ToString(valueFormat)} (應為 0x{storedValue.ToString(valueFormat)})");
                    return corruptedValue;
                }

                _logger.Debug($"[MockI2C] 讀取 [設備:{DeviceAddress}] 暫存器 0x{address.ToString(addressFormat)} = 0x{storedValue.ToString(valueFormat)} (快取值)");
                return storedValue;
            }

            // 否則返回 8-bit 隨機值（模擬硬體讀取）
            uint randomValue = (uint)_random.Next(0, 256);
            _registerValues[address] = randomValue;
            _logger.Debug($"[MockI2C] 讀取 [設備:{DeviceAddress}] 暫存器 0x{address.ToString(addressFormat)} = 0x{randomValue.ToString(valueFormat)} (新隨機值)");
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
            _logger.Error("[MockI2C] 嘗試寫入暫存器但尚未連線到硬體");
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
            _logger.Debug($"[MockI2C] 寫入 [設備:{DeviceAddress}] 暫存器 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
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

    /// <summary>
    /// 讀取多個暫存器（模擬）
    /// </summary>
    public uint[] ReadMultipleRegisters(uint startAddress, int count)
    {
        if (!_isConnected)
        {
            _logger.Error("[MockI2C] 嘗試讀取多個暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        _semaphore.Wait();
        try
        {
            var values = new uint[count];
            string addressFormat = GetHexFormat(AddressSize);

            for (int i = 0; i < count; i++)
            {
                uint address = startAddress + (uint)i;

                if (!_registerValues.ContainsKey(address))
                {
                    _registerValues[address] = (uint)_random.Next(0, 256);
                }

                values[i] = _registerValues[address];
            }

            _logger.Debug($"[MockI2C] 多位元組讀取：[設備:{DeviceAddress}] 起始=0x{startAddress.ToString(addressFormat)}, 數量={count}");
            return values;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 寫入多個暫存器（模擬）
    /// </summary>
    public void WriteMultipleRegisters(uint startAddress, uint[] values)
    {
        if (!_isConnected)
        {
            _logger.Error("[MockI2C] 嘗試寫入多個暫存器但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        _semaphore.Wait();
        try
        {
            string addressFormat = GetHexFormat(AddressSize);

            for (int i = 0; i < values.Length; i++)
            {
                uint address = startAddress + (uint)i;
                _registerValues[address] = values[i];
            }

            _logger.Debug($"[MockI2C] 多位元組寫入：[設備:{DeviceAddress}] 起始=0x{startAddress.ToString(addressFormat)}, 數量={values.Length}");
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// 讀取位址範圍內的所有暫存器（模擬）
    /// </summary>
    public Dictionary<uint, uint> ReadRegisterRange(uint startAddress, uint endAddress)
    {
        if (!_isConnected)
        {
            _logger.Error("[MockI2C] 嘗試讀取暫存器範圍但尚未連線到硬體");
            throw new InvalidOperationException("尚未連線到硬體");
        }

        _semaphore.Wait();
        try
        {
            var result = new Dictionary<uint, uint>();
            string addressFormat = GetHexFormat(AddressSize);

            for (uint address = startAddress; address <= endAddress; address++)
            {
                if (!_registerValues.ContainsKey(address))
                {
                    _registerValues[address] = (uint)_random.Next(0, 256);
                }

                result[address] = _registerValues[address];
            }

            int count = (int)(endAddress - startAddress + 1);
            _logger.Debug($"[MockI2C] 範圍讀取：[設備:{DeviceAddress}] 0x{startAddress.ToString(addressFormat)}-0x{endAddress.ToString(addressFormat)}，共 {count} 個暫存器");

            return result;
        }
        finally
        {
            _semaphore.Release();
        }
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
