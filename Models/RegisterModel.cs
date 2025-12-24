using CommunityToolkit.Mvvm.ComponentModel;
using WpfApp1.Services;

namespace WpfApp1.Models;

/// <summary>
/// 數值顯示格式
/// </summary>
public enum NumericFormat
{
    Binary,
    Hex,
    Decimal
}

/// <summary>
/// 位元欄位資料模型
/// </summary>
public partial class FieldModel : ObservableObject
{
    /// <summary>布林值（用於單一位元）</summary>
    [ObservableProperty]
    private bool _value;

    /// <summary>數值格式選擇</summary>
    [ObservableProperty]
    private NumericFormat _format = NumericFormat.Hex;

    /// <summary>欄位名稱</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>標籤（用於識別和分類）</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>欄位描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>位元位移</summary>
    public int BitOffset { get; set; }

    /// <summary>位元寬度</summary>
    public int BitWidth { get; set; }

    private uint _numericValue;
    /// <summary>欄位數值（用於多位元欄位）</summary>
    public uint NumericValue
    {
        get => _numericValue;
        set
        {
            uint oldValue = _numericValue;
            if (SetProperty(ref _numericValue, value))
            {
                OnPropertyChanged(nameof(FormattedValue));

                // 記錄欄位數值變更
                if (oldValue != value)
                {
                    Logger.Information($"欄位 [{Name}] 數值變更: {FormattedValue} (位元範圍: [{BitOffset}:{BitOffset + BitWidth - 1}])");
                }
            }
        }
    }

    /// <summary>格式化後的數值字串</summary>
    public string FormattedValue
    {
        get
        {
            uint maxValue = (1u << BitWidth) - 1;
            uint maskedValue = NumericValue & maxValue;

            return Format switch
            {
                NumericFormat.Binary => Convert.ToString(maskedValue, 2).PadLeft(BitWidth, '0'),
                NumericFormat.Hex => $"0x{maskedValue:X}",
                NumericFormat.Decimal => maskedValue.ToString(),
                _ => maskedValue.ToString()
            };
        }
        set
        {
            try
            {
                uint parsedValue = Format switch
                {
                    NumericFormat.Binary => Convert.ToUInt32(value.Replace("0b", ""), 2),
                    NumericFormat.Hex => Convert.ToUInt32(value.Replace("0x", "").Replace("0X", ""), 16),
                    NumericFormat.Decimal => uint.Parse(value),
                    _ => 0
                };

                uint maxValue = (1u << BitWidth) - 1;
                NumericValue = parsedValue & maxValue; // 限制在位元寬度範圍內
            }
            catch
            {
                // 解析失敗時不更新
            }
        }
    }

    /// <summary>當格式改變時，更新顯示</summary>
    partial void OnFormatChanged(NumericFormat value)
    {
        OnPropertyChanged(nameof(FormattedValue));
    }

    /// <summary>當布林值改變時觸發（單一位元欄位）</summary>
    partial void OnValueChanged(bool value)
    {
        Logger.Information($"欄位 [{Name}] 值變更: {(value ? "1" : "0")} ({(value ? "啟用" : "停用")})");
    }
}

/// <summary>
/// 暫存器資料模型
/// </summary>
public partial class RegisterModel : ObservableObject
{
    /// <summary>暫存器當前值</summary>
    [ObservableProperty]
    private uint _value;

    /// <summary>數值格式選擇</summary>
    [ObservableProperty]
    private NumericFormat _format = NumericFormat.Hex;

    /// <summary>暫存器名稱</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>標籤（用於識別和分類）</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>顯示名稱</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>暫存器描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>位址位移（相對於 Peripheral 基址）</summary>
    public uint AddressOffset { get; set; }

    /// <summary>暫存器大小（位元數）</summary>
    public uint Size { get; set; } = 32;

    /// <summary>存取權限</summary>
    public string Access { get; set; } = "read-write";

    /// <summary>重置值</summary>
    public uint ResetValue { get; set; }

    /// <summary>格式化後的數值字串</summary>
    public string FormattedValue
    {
        get
        {
            return Format switch
            {
                NumericFormat.Binary => Convert.ToString(Value, 2).PadLeft(32, '0'),
                NumericFormat.Hex => $"0x{Value:X8}",
                NumericFormat.Decimal => Value.ToString(),
                _ => $"0x{Value:X8}"
            };
        }
        set
        {
            try
            {
                uint parsedValue = Format switch
                {
                    NumericFormat.Binary => Convert.ToUInt32(value.Replace("0b", ""), 2),
                    NumericFormat.Hex => Convert.ToUInt32(value.Replace("0x", "").Replace("0X", ""), 16),
                    NumericFormat.Decimal => uint.Parse(value),
                    _ => 0
                };

                Value = parsedValue;
            }
            catch
            {
                // 解析失敗時不更新
            }
        }
    }

    /// <summary>十六進位格式的值（保留向後相容）</summary>
    public string ValueHex
    {
        get => $"0x{Value:X8}";
        set
        {
            if (uint.TryParse(value.Replace("0x", "").Replace("0X", ""),
                System.Globalization.NumberStyles.HexNumber, null, out uint result))
            {
                Value = result;
            }
        }
    }

    /// <summary>位元欄位集合</summary>
    public List<FieldModel> Fields { get; set; } = new();

    /// <summary>是否為唯讀</summary>
    public bool IsReadOnly => Access == "read-only";

    // 用於追蹤暫存器值的舊值
    private uint _previousValue;

    /// <summary>
    /// 當 Value 即將改變時觸發（用於記錄舊值）
    /// </summary>
    partial void OnValueChanging(uint value)
    {
        _previousValue = Value;
    }

    /// <summary>
    /// 當 Value 改變時觸發
    /// </summary>
    partial void OnValueChanged(uint value)
    {
        OnPropertyChanged(nameof(ValueHex));
        OnPropertyChanged(nameof(FormattedValue));
        UpdateFieldsFromValue();

        // 記錄暫存器值變更
        if (_previousValue != value)
        {
            Logger.Information($"暫存器 [{Name}] 值變更: 0x{_previousValue:X8} → 0x{value:X8} (位址: 0x{AddressOffset:X8})");
        }
    }

    /// <summary>
    /// 當格式改變時，更新顯示
    /// </summary>
    partial void OnFormatChanged(NumericFormat value)
    {
        OnPropertyChanged(nameof(FormattedValue));
    }

    /// <summary>
    /// 從暫存器值更新所有欄位
    /// </summary>
    private void UpdateFieldsFromValue()
    {
        foreach (var field in Fields)
        {
            uint mask = ((1u << field.BitWidth) - 1) << field.BitOffset;
            uint fieldValue = (Value & mask) >> field.BitOffset;

            if (field.BitWidth == 1)
            {
                field.Value = fieldValue != 0;
            }
            field.NumericValue = fieldValue;
        }
    }

    /// <summary>
    /// 從欄位值更新暫存器值
    /// </summary>
    public void UpdateValueFromField(FieldModel field)
    {
        uint mask = ((1u << field.BitWidth) - 1) << field.BitOffset;
        uint fieldValue = field.BitWidth == 1 ? (field.Value ? 1u : 0u) : field.NumericValue;

        // 清除舊值並設定新值
        Value = (Value & ~mask) | ((fieldValue << field.BitOffset) & mask);
    }
}

/// <summary>
/// 周邊模組資料模型
/// </summary>
public partial class PeripheralModel : ObservableObject
{
    /// <summary>周邊名稱</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>標籤（用於識別和分類）</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>周邊描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>群組名稱</summary>
    public string GroupName { get; set; } = string.Empty;

    /// <summary>基底位址</summary>
    public uint BaseAddress { get; set; }

    /// <summary>暫存器集合</summary>
    public List<RegisterModel> Registers { get; set; } = new();

    /// <summary>衍生自（用於繼承）</summary>
    public string? DerivedFrom { get; set; }
}
