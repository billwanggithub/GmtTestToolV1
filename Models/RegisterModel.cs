using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GmtTestTool.Helpers;

namespace GmtTestTool.Models;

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
/// TreeView 展開層級
/// </summary>
public enum ExpandLevel
{
    /// <summary>全部折疊</summary>
    Collapsed = 0,
    /// <summary>只展開到 Peripheral 層級</summary>
    Peripheral = 1,
    /// <summary>展開到 Register 層級</summary>
    Register = 2,
    /// <summary>展開到 Field 層級（全部展開）</summary>
    Field = 3
}

/// <summary>
/// 位元欄位資料模型
/// </summary>
public partial class FieldModel : ObservableObject
{
    private bool _value;
    /// <summary>布林值（用於單一位元）</summary>
    public bool Value
    {
        get => _value;
        set
        {
            if (SetProperty(ref _value, value))
            {
                // 同步更新 NumericValue - 針對 BitWidth=1 的欄位
                if (BitWidth == 1)
                {
                    uint newNumericValue = value ? 1u : 0u;
                    // 只在值真的不同時才更新，避免觸發不必要的事件
                    if (_numericValue != newNumericValue)
                    {
                        _numericValue = newNumericValue;
                        OnPropertyChanged(nameof(NumericValue));
                        OnPropertyChanged(nameof(FormattedValue));
                    }
                }
            }
        }
    }

    /// <summary>數值格式選擇</summary>
    [ObservableProperty]
    private NumericFormat _format = NumericFormat.Hex;

    /// <summary>欄位名稱</summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>標籤（用於識別和分類）</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>欄位描述</summary>
    public string? Description { get; set; }

    /// <summary>位元位移</summary>
    public int BitOffset { get; set; }

    /// <summary>位元寬度</summary>
    public int BitWidth { get; set; }

    /// <summary>
    /// 順序選項列表（用於 JSON 編輯，對應 ItemList）
    /// 支援混合型別：string、int、decimal
    /// </summary>
    public object[]? Options { get; set; }

    /// <summary>
    /// 非順序索引映射（用於 JSON 編輯，對應 ComboBoxList）
    /// </summary>
    public OptionMapItem[]? OptionsMap { get; set; }

    /// <summary>
    /// 動態計算公式（用於 JSON 編輯）
    /// </summary>
    public OptionsFormulaData? OptionsFormula { get; set; }

    /// <summary>
    /// Python 腳本生成選項（用於 JSON 編輯）
    /// </summary>
    public OptionsPythonData? OptionsPython { get; set; }

    /// <summary>標記 UI 是否正在編輯此欄位（避免背景更新沖掉輸入）</summary>
    [JsonIgnore]
    public bool IsEditing { get; set; }

    private uint _numericValue;
    /// <summary>欄位數值（用於多位元欄位）</summary>
    public uint NumericValue
    {
        get => _numericValue;
        set
        {
            if (SetProperty(ref _numericValue, value))
            {
                OnPropertyChanged(nameof(FormattedValue));

                // 同步更新 Value (bool) - 針對 BitWidth=1 的欄位
                if (BitWidth == 1)
                {
                    bool newValue = value != 0;
                    // 只在值真的不同時才更新，避免觸發不必要的事件
                    if (_value != newValue)
                    {
                        _value = newValue;
                        OnPropertyChanged(nameof(Value));
                    }
                }
            }
        }
    }

    /// <summary>格式化後的數值字串</summary>
    public string FormattedValue
    {
        get => ValueFormatter.Format(NumericValue, BitWidth, Format);
        set
        {
            if (ValueFormatter.TryParse(value, BitWidth, Format, out uint result))
            {
                NumericValue = result;
            }
        }
    }

    /// <summary>當格式改變時，更新顯示</summary>
    partial void OnFormatChanged(NumericFormat value)
    {
        OnPropertyChanged(nameof(FormattedValue));
    }

    /// <summary>
    /// 強制刷新數值通知（用於解決 UI 綁定不更新的問題）
    /// </summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(NumericValue));
        OnPropertyChanged(nameof(FormattedValue));
    }

    /// <summary>
    /// 順序選項列表（用於 ComboBox）
    /// </summary>
    [JsonIgnore]
    [ObservableProperty]
    private List<object?>? _itemList = null;

    /// <summary>
    /// 非順序索引映射列表（用於 ComboBox，優先級高於 ItemList）
    /// </summary>
    [JsonIgnore]
    [ObservableProperty]
    private List<ComboBoxDataModel>? _comboBoxList = null;
}

/// <summary>
/// 暫存器資料模型
/// </summary>
public partial class RegisterModel : ObservableObject
{
    /// <summary>當使用者改變值時觸發（不包含從硬體讀取的更新）</summary>
    public event EventHandler<uint>? ValueChangedByUser;

    private bool _isUpdatingFromHardware;
    private bool _isInternalUpdating;

    /// <summary>防止並行寫入同一暫存器（0=free, 1=locked）</summary>
    private int _isWriteInProgress = 0;

    /// <summary>檢查是否有寫入正在進行中（用於輪詢跳過判斷，避免覆蓋使用者變更）</summary>
    public bool IsWriteInProgress => Volatile.Read(ref _isWriteInProgress) != 0;

    /// <summary>主要訂閱者 ID（第一個訂閱的 RegisterItemViewModel，負責日誌記錄）</summary>
    private Guid? _primarySubscriberId = null;

    /// <summary>訂閱者計數（用於追蹤有多少 RegisterItemViewModel 訂閱此 RegisterModel）</summary>
    private int _subscriberCount = 0;

    /// <summary>訂閱鎖（確保訂閱操作的執行緒安全）</summary>
    private readonly object _subscriberLock = new object();

    /// <summary>暫存器當前值</summary>
    [ObservableProperty]
    private uint _value;

    /// <summary>數值格式選擇</summary>
    [ObservableProperty]
    private NumericFormat _format = NumericFormat.Hex;

    /// <summary>暫存器名稱</summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>值顏色（用於標記讀取後的驗證結果）</summary>
    [ObservableProperty]
    private string _valueColor = "Black";

    /// <summary>標籤（用於識別和分類）</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>顯示名稱</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>暫存器描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>位址位移（相對於 Peripheral 基址）</summary>
    public uint AddressOffset { get; set; }

    /// <summary>暫存器大小（位元數），應由外部初始化（從 chip.ValueSize 取得）</summary>
    public uint Size { get; set; } = 8;

    /// <summary>存取權限</summary>
    public string Access { get; set; } = "read-write";

    /// <summary>重置值</summary>
    public uint ResetValue { get; set; }

    /// <summary>Trim 遮罩（用於 CRC 計算時遮蔽出廠校準位元，null 表示不遮罩）</summary>
    public uint? TrimMask { get; set; }

    /// <summary>父級 Peripheral（反向引用，用於 CRC 更新）</summary>
    public PeripheralModel? ParentPeripheral { get; set; }

    /// <summary>格式化後的數值字串</summary>
    public string FormattedValue
    {
        get => ValueFormatter.Format(Value, (int)Size, Format);
        set
        {
            if (ValueFormatter.TryParse(value, (int)Size, Format, out uint result))
            {
                Value = result;
            }
        }
    }

    /// <summary>十六進位格式的值（保留向後相容）</summary>
    public string ValueHex
    {
        get => ValueFormatter.FormatHex(Value, (int)Size);
        set
        {
            if (ValueFormatter.TryParseHex(value, (int)Size, out uint result))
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
        OnPropertyChanged(nameof(FormattedValue));

        // 如果不是因為欄位更新而觸發的，才需要更新所有欄位
        if (!_isInternalUpdating)
        {
            UpdateFieldsFromValue();
        }

        // 通知父級 Peripheral 更新 CRC
        ParentPeripheral?.UpdateCrc();

        // 如果不是從硬體更新，則觸發使用者變更事件
        if (!_isUpdatingFromHardware)
        {
            ValueChangedByUser?.Invoke(this, value);
        }
    }

    /// <summary>
    /// 從硬體讀取更新暫存器值（不觸發 ValueChangedByUser 事件）
    /// </summary>
    public void SetValueFromHardware(uint value)
    {
        _isUpdatingFromHardware = true;
        try
        {
            Value = value;
        }
        finally
        {
            _isUpdatingFromHardware = false;
        }
    }

    /// <summary>
    /// 嘗試獲取寫入鎖（防止並行寫入同一暫存器）
    /// 使用 Interlocked 確保執行緒安全且不可重入。
    /// </summary>
    /// <param name="sourceId">保留供 API 相容（不再使用）</param>
    /// <returns>如果成功獲取鎖返回 true，否則返回 false</returns>
    public bool TryAcquireWriteLock(Guid sourceId)
    {
        return Interlocked.CompareExchange(ref _isWriteInProgress, 1, 0) == 0;
    }

    /// <summary>
    /// 釋放寫入鎖
    /// </summary>
    /// <param name="sourceId">保留供 API 相容（不再使用）</param>
    public void ReleaseWriteLock(Guid sourceId)
    {
        Interlocked.Exchange(ref _isWriteInProgress, 0);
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
        _isInternalUpdating = true;
        try
        {
            foreach (var field in Fields)
            {
                // 如果欄位正在 UI 編輯中，跳過背景同步更新，防止衝掉使用者輸入
                if (field.IsEditing) continue;

                uint mask = ((1u << field.BitWidth) - 1) << field.BitOffset;
                uint fieldValue = (Value & mask) >> field.BitOffset;

                // 只有在值真的不同時才更新，減少 UI 重繪
                if (field.NumericValue != fieldValue)
                {
                    field.NumericValue = fieldValue;
                    if (field.BitWidth == 1)
                    {
                        field.Value = fieldValue != 0;
                    }
                }
            }
        }
        finally
        {
            _isInternalUpdating = false;
        }
    }

    /// <summary>
    /// 從欄位值更新暫存器值
    /// </summary>
    public void UpdateValueFromField(FieldModel field)
    {
        if (_isUpdatingFromHardware || _isInternalUpdating) return;

        _isInternalUpdating = true;
        try
        {
            uint mask = ((1u << field.BitWidth) - 1) << field.BitOffset;
            uint fieldValue = field.NumericValue;

            // 原子化計算新值
            uint newValue = (Value & ~mask) | ((fieldValue << field.BitOffset) & mask);

            // 只有在值真的改變時才觸發 Setter
            if (Value != newValue)
            {
                Value = newValue;
            }
        }
        finally
        {
            _isInternalUpdating = false;
        }
    }

    /// <summary>
    /// 註冊訂閱者（由 RegisterItemViewModel 在訂閱事件時調用）
    /// </summary>
    /// <param name="subscriberId">訂閱者的唯一識別碼</param>
    /// <returns>如果此訂閱者是主要訂閱者（應該負責日誌記錄）返回 true</returns>
    public bool RegisterSubscriber(Guid subscriberId)
    {
        lock (_subscriberLock)
        {
            _subscriberCount++;

            // 如果這是第一個訂閱者，設為主要訂閱者
            if (_primarySubscriberId == null)
            {
                _primarySubscriberId = subscriberId;
                return true;
            }

            return subscriberId == _primarySubscriberId;
        }
    }

    /// <summary>
    /// 取消註冊訂閱者（由 RegisterItemViewModel 在取消訂閱事件時調用）
    /// </summary>
    /// <param name="subscriberId">訂閱者的唯一識別碼</param>
    public void UnregisterSubscriber(Guid subscriberId)
    {
        lock (_subscriberLock)
        {
            _subscriberCount--;

            // 如果主要訂閱者取消訂閱，清除主要訂閱者標記
            if (_primarySubscriberId == subscriberId)
            {
                _primarySubscriberId = null;
            }

            // 如果還有其他訂閱者，將第一個剩餘的設為主要訂閱者
            // （實際上我們無法追蹤其他訂閱者的 ID，所以下次有人檢查時會自動成為主要訂閱者）
        }
    }

    /// <summary>
    /// 檢查指定訂閱者是否為主要訂閱者（應該負責日誌記錄）
    /// </summary>
    /// <param name="subscriberId">訂閱者的唯一識別碼</param>
    /// <returns>如果是主要訂閱者返回 true</returns>
    public bool IsPrimarySubscriber(Guid subscriberId)
    {
        lock (_subscriberLock)
        {
            return _primarySubscriberId == subscriberId;
        }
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

    /// <summary>
    /// I2C 設備地址（8-bit 格式）
    /// 當 protocol 為 i2c 時，此值作為 I2C 設備地址
    /// 預設值為 0x90（寫入）/ 0x91（讀取）
    /// </summary>
    public byte? I2cDeviceAddress { get; set; }

    /// <summary>暫存器集合</summary>
    public List<RegisterModel> Registers { get; set; } = new();

    /// <summary>衍生自（用於繼承）</summary>
    public string? DerivedFrom { get; set; }

    /// <summary>是否暫時抑制 CRC 更新（用於大量資料更新時）</summary>
    [JsonIgnore]
    public bool IsSuppressingCrcUpdate { get; set; }

    /// <summary>主要訂閱者 ID（第一個訂閱的 RegisterItemViewModel，負責日誌記錄）</summary>
    [JsonIgnore]
    private Guid? _primarySubscriberId = null;

    /// <summary>訂閱者計數（用於追蹤有多少 RegisterItemViewModel 訂閱此 PeripheralModel）</summary>
    [JsonIgnore]
    private int _subscriberCount = 0;

    /// <summary>訂閱鎖（確保訂閱操作的執行緒安全）</summary>
    [JsonIgnore]
    private readonly object _subscriberLock = new object();

    /// <summary>CRC-16 值</summary>
    [ObservableProperty]
    private ushort _crc = 0;

    /// <summary>格式化的 CRC 十六進位字串</summary>
    public string CrcHex => $"CRC: 0x{Crc:X4}";

    /// <summary>
    /// 更新此 Peripheral 的 CRC 值（基於所有 Registers）
    /// </summary>
    public void UpdateCrc()
    {
        if (IsSuppressingCrcUpdate) return;

        Crc = Helpers.CrcHelper.CalculateCrc16(Registers);
        OnPropertyChanged(nameof(CrcHex));
    }

    /// <summary>
    /// 註冊訂閱者（由 RegisterItemViewModel 在訂閱事件時調用）
    /// </summary>
    /// <param name="subscriberId">訂閱者的唯一識別碼</param>
    /// <returns>如果此訂閱者是主要訂閱者（應該負責日誌記錄）返回 true</returns>
    public bool RegisterSubscriber(Guid subscriberId)
    {
        lock (_subscriberLock)
        {
            _subscriberCount++;

            // 如果這是第一個訂閱者，設為主要訂閱者
            if (_primarySubscriberId == null)
            {
                _primarySubscriberId = subscriberId;
                return true;
            }

            return subscriberId == _primarySubscriberId;
        }
    }

    /// <summary>
    /// 取消註冊訂閱者（由 RegisterItemViewModel 在取消訂閱事件時調用）
    /// </summary>
    /// <param name="subscriberId">訂閱者的唯一識別碼</param>
    public void UnregisterSubscriber(Guid subscriberId)
    {
        lock (_subscriberLock)
        {
            _subscriberCount--;

            // 如果主要訂閱者取消訂閱，清除主要訂閱者標記
            if (_primarySubscriberId == subscriberId)
            {
                _primarySubscriberId = null;
            }
        }
    }

    /// <summary>
    /// 檢查指定訂閱者是否為主要訂閱者（應該負責日誌記錄）
    /// </summary>
    /// <param name="subscriberId">訂閱者的唯一識別碼</param>
    /// <returns>如果是主要訂閱者返回 true</returns>
    public bool IsPrimarySubscriber(Guid subscriberId)
    {
        lock (_subscriberLock)
        {
            return _primarySubscriberId == subscriberId;
        }
    }
}

/// <summary>
/// ComboBox 資料模型（用於非順序索引映射）
/// </summary>
public partial class ComboBoxDataModel : ObservableObject
{
    /// <summary>
    /// 暫存器實際值（對應 Field.NumericValue）
    /// </summary>
    [ObservableProperty]
    private uint _index = 0;

    /// <summary>
    /// UI 顯示值（可為 string、int、decimal 等）
    /// </summary>
    [ObservableProperty]
    private object? _value = null;

    public ComboBoxDataModel(uint index, object? value = null)
    {
        Index = index;
        Value = value;
    }

    public ComboBoxDataModel()
    {
    }
}