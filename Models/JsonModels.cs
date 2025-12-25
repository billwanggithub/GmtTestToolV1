namespace GmtTestTool.Models;

/// <summary>
/// 完整設備資料結構（JSON 根物件）
/// </summary>
public class DeviceData
{
    public List<DeviceInfo> Devices { get; set; } = new();
}

/// <summary>
/// 設備資訊
/// </summary>
public class DeviceInfo
{
    public string Name { get; set; } = string.Empty;
    public List<ChipData> Chips { get; set; } = new();
}

/// <summary>
/// 晶片資料
/// </summary>
public class ChipData
{
    public string Name { get; set; } = string.Empty;
    public string Protocol { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string HardwareVersion { get; set; } = string.Empty;
    public string RegisterVersion { get; set; } = "0";
    public string Description { get; set; } = string.Empty;
    public List<PeripheralData> Peripherals { get; set; } = new();
}

/// <summary>
/// 周邊模組資料
/// </summary>
public class PeripheralData
{
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public uint BaseAddress { get; set; }
    public List<RegisterData> Registers { get; set; } = new();
}

/// <summary>
/// 暫存器資料
/// </summary>
public class RegisterData
{
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public uint AddressOffset { get; set; }
    public uint Size { get; set; }
    public string Access { get; set; } = "read-write";
    public uint ResetValue { get; set; }
    public List<FieldData> Fields { get; set; } = new();
}

/// <summary>
/// 欄位資料
/// </summary>
public class FieldData
{
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int BitOffset { get; set; }
    public int BitWidth { get; set; }
}
