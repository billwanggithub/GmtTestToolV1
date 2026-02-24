using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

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
    public string Tag { get; set; } = string.Empty;
    public string Protocol { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool Is8BitAddress { get; set; } = false;
    public string HardwareVersion { get; set; } = string.Empty;
    public int RegisterVersion { get; set; } = -1;
    public bool IsUartPolarityLatched { get; set; } = false;
    public string Description { get; set; } = string.Empty;
    public int ChainId { get; set; } = 0;

    /// <summary>
    /// 位址寬度（位元數），預設 8 位元
    /// </summary>
    public uint AddressSize { get; set; } = 8;

    /// <summary>
    /// 數值寬度（位元數），預設 8 位元
    /// </summary>
    public uint ValueSize { get; set; } = 8;

    /// <summary>
    /// USB Vendor ID（用於 USB HID，例如：0x0483）
    /// </summary>
    public string? VendorId { get; set; }

    /// <summary>
    /// USB Product ID（用於 USB HID，例如：0x5750）
    /// </summary>
    public string? ProductId { get; set; }

    /// <summary>
    /// 認證命令（用於 USB HID，例如：*IDN?\n）
    /// </summary>
    public string? AuthCommand { get; set; }

    /// <summary>
    /// 預期認證回應（用於 USB HID，例如：HID_GMT）
    /// </summary>
    public string? AuthResponse { get; set; }

    public PgmOptions? PgmOptions { get; set; }

    /// <summary>
    /// Trim 遮罩定義（用於 CRC 計算時遮蔽出廠校準位元）
    /// </summary>
    public List<TrimMaskData>? TrimMasks { get; set; }

    public List<PeripheralData> Peripherals { get; set; } = new();
}

/// <summary>
/// Programming 模式枚舉
/// </summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum PgmPattern
{
    /// <summary>
    /// 舊版模式 (mode=0)
    /// </summary>
    [JsonProperty("legacy")]
    Legacy = 0,

    /// <summary>
    /// 現代模式 (mode=1)
    /// </summary>
    [JsonProperty("modern")]
    Modern = 1,

    /// <summary>
    /// 串接模式 (mode=2)
    /// </summary>
    [JsonProperty("cascade")]
    Cascade = 2
}

/// <summary>
/// Programming 選項
/// </summary>
public class PgmOptions
{
    public PgmPattern Pattern { get; set; } = PgmPattern.Legacy;

    public bool Cascadable { get; set; } = false;
}

/// <summary>
/// Trim 遮罩資料（定義 CRC 計算時需遮蔽的出廠校準位元）
/// </summary>
public class TrimMaskData
{
    /// <summary>
    /// 暫存器位址偏移（十六進位字串，例如 "0x00"）
    /// </summary>
    public string AddressOffset { get; set; } = "0x00";

    /// <summary>
    /// 遮罩值（十六進位字串，例如 "0x3F"）
    /// </summary>
    public string Mask { get; set; } = "0x00";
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

    /// <summary>
    /// I2C 設備地址（8-bit 格式）
    /// 當 protocol 為 i2c 時，此值作為 I2C 設備地址
    /// 若未定義，預設為 0x90（寫入）/ 0x91（讀取）
    /// </summary>
    public byte? I2cDeviceAddress { get; set; }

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
    public string? Description { get; set; }
    public int BitOffset { get; set; }
    public int BitWidth { get; set; }

    /// <summary>
    /// 順序選項列表（對應 ItemList）
    /// 支援混合型別：string、int、decimal
    /// </summary>
    public object[]? Options { get; set; }

    /// <summary>
    /// 非順序索引映射（對應 ComboBoxList）
    /// </summary>
    public OptionMapItem[]? OptionsMap { get; set; }

    /// <summary>
    /// 動態計算公式（對應 Enumerable.Range）
    /// </summary>
    public OptionsFormulaData? OptionsFormula { get; set; }

    /// <summary>
    /// Python 腳本生成選項（支援 List 或 Map）
    /// </summary>
    public OptionsPythonData? OptionsPython { get; set; }
}

/// <summary>
/// 選項映射項目 (用於非順序的 Index-Value 對應)
/// </summary>
public class OptionMapItem
{
    /// <summary>
    /// 暫存器實際值（對應 Field.Value）
    /// </summary>
    public uint Index { get; set; }

    /// <summary>
    /// UI 顯示值（可為 string、int、decimal）
    /// </summary>
    public object? Value { get; set; }
}

/// <summary>
/// Python 選項資料
/// </summary>
public class OptionsPythonData
{
    /// <summary>
    /// 腳本檔案名稱 (位於 scripts/formulas/)
    /// </summary>
    public string ScriptName { get; set; } = string.Empty;
}

/// <summary>
/// 選項公式資料（用於動態生成大量選項）
/// </summary>
public class OptionsFormulaData
{
    /// <summary>
    /// C# 表達式字串（優先使用，若設定則忽略其他屬性）
    /// 範例: "Enumerable.Range(0, 256).Select(i => (object?)$\"{(i < 128 ? i : i - 256)}°C\").ToList()"
    /// </summary>
    public string? Expression { get; set; }

    /// <summary>
    /// 起始索引（通常為 0）
    /// </summary>
    public int Start { get; set; } = 0;

    /// <summary>
    /// 選項數量
    /// </summary>
    public int Count { get; set; }

    /// <summary>
    /// 每步增量
    /// </summary>
    public decimal Step { get; set; }

    /// <summary>
    /// 基準偏移值（可選，預設 0）
    /// </summary>
    public decimal Offset { get; set; } = 0;

    /// <summary>
    /// C# 格式字串（如 "F3" 表示保留 3 位小數）
    /// </summary>
    public string Format { get; set; } = "F3";
}
