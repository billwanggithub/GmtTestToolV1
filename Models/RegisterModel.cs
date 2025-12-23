using CommunityToolkit.Mvvm.ComponentModel;

namespace WpfApp1.Models;

/// <summary>
/// 位元欄位資料模型
/// </summary>
public partial class FieldModel : ObservableObject
{
    /// <summary>布林值（用於單一位元）</summary>
    [ObservableProperty]
    private bool _value;

    /// <summary>欄位名稱</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>欄位描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>位元位移</summary>
    public int BitOffset { get; set; }

    /// <summary>位元寬度</summary>
    public int BitWidth { get; set; }

    /// <summary>欄位數值（用於多位元欄位）</summary>
    public uint NumericValue { get; set; }

    /// <summary>存取權限</summary>
    public string Access { get; set; } = "read-write";

    /// <summary>是否為唯讀</summary>
    public bool IsReadOnly => Access == "read-only";
}

/// <summary>
/// 暫存器資料模型
/// </summary>
public partial class RegisterModel : ObservableObject
{
    /// <summary>暫存器當前值</summary>
    [ObservableProperty]
    private uint _value;

    /// <summary>暫存器名稱</summary>
    public string Name { get; set; } = string.Empty;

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

    /// <summary>十六進位格式的值</summary>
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

    /// <summary>
    /// 當 Value 改變時觸發
    /// </summary>
    partial void OnValueChanged(uint value)
    {
        OnPropertyChanged(nameof(ValueHex));
        UpdateFieldsFromValue();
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
