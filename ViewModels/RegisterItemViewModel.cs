using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels;

/// <summary>
/// TreeView 項目的 ViewModel
/// 支援三層結構：Peripheral → Register → Field
/// 實作 IDisposable 以確保能從長生命週期的 Model 中解除訂閱，避免記憶體洩漏
/// </summary>
public partial class RegisterItemViewModel : ObservableObject, IDisposable
{
    private ILogger? _logger;
    private bool _disposedValue;

    // 用於追蹤訂閱狀態，避免重複訂閱或解鎖
    private bool _isSubscribed;

    // 此 RegisterItemViewModel 的唯一識別碼（用於訂閱者追蹤）
    private readonly Guid _subscriberId = Guid.NewGuid();

    // 標記此 RegisterItemViewModel 是否為主要訂閱者（負責日誌記錄）
    private bool _isPrimarySubscriber;

    /// <summary>
    /// 隱私檢查回呼：回傳 true 時隱藏暫存器位址和數值（MXXXX User Mode 用）
    /// </summary>
    internal Func<bool>? ShouldHideRegisterDetails { get; set; }

    /// <summary>X 座標 (用於 Canvas 佈局)</summary>
    [ObservableProperty]
    private double _x;

    /// <summary>Y 座標 (用於 Canvas 佈局)</summary>
    [ObservableProperty]
    private double _y;

    /// <summary>寬度</summary>
    [ObservableProperty]
    private double _width = double.NaN;

    /// <summary>高度</summary>
    [ObservableProperty]
    private double _height = double.NaN;

    /// <summary>圖片路徑</summary>
    [ObservableProperty]
    private string? _imagePath;

    /// <summary>是否展開</summary>
    [ObservableProperty]
    private bool _isExpanded;

    /// <summary>是否選中</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>是否展開該 Peripheral 下的所有 Field（僅對 Peripheral 類型有效）</summary>
    [ObservableProperty]
    private bool _isFieldsExpanded = false;

    /// <summary>是否顯示此項目（用於過濾和顯示/隱藏控制）</summary>
    [ObservableProperty]
    private bool _isVisible = true;

    /// <summary>值是否已變更（用於標記紅色顯示）</summary>
    [ObservableProperty]
    private bool _isValueChanged = false;

    /// <summary>之前的值（用於日誌比較）</summary>
    private uint _previousValue;

    /// <summary>參考值（用於顏色標記，通常是初始值或存檔值）</summary>
    private uint _referenceValue;

    // CRC 前次值 (用於 Peripheral)
    private ushort _previousCrc;

    /// <summary>
    /// 項目類型（Peripheral、Register、Field 或 Image）
    /// </summary>
    public enum ItemType
    {
        Peripheral,
        Register,
        Field,
        Image,
        Plot
    }

    /// <summary>節點類型</summary>
    public ItemType Type { get; set; }

    /// <summary>顯示名稱</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>描述</summary>
    public string? Description { get; set; } = null;

    /// <summary>當前值（十六進位字串）</summary>
    private string _valueHex = string.Empty;
    /// <summary>當前值（十六進位字串）</summary>
    public string ValueHex
    {
        get => _valueHex;
        set
        {
            if (SetProperty(ref _valueHex, value))
            {
                if (Type == ItemType.Register && Register != null)
                {
                    Register.ValueHex = value;
                }
            }
        }
    }

    /// <summary>位址或位移（十六進位字串）</summary>
    public string AddressInfo { get; set; } = string.Empty;

    /// <summary>位元範圍字串 (例如: "[07:00]")</summary>
    public string BitRangeString
    {
        get
        {
            if (Register?.Fields.Count > 0)
            {
                var field = Register.Fields.First();
                int stop = field.BitOffset + field.BitWidth - 1;
                int start = field.BitOffset;
                return $"[{stop:D2}:{start:D2}]";
            }
            return "[07:00]"; // 預設值
        }
    }

    /// <summary>欄位名稱含位元標記 (例如: "VCOM[7:0]")</summary>
    public string FieldNameWithBits
    {
        get
        {
            if (Register?.Fields.Count > 0)
            {
                var field = Register.Fields.First();
                int stop = field.BitOffset + field.BitWidth - 1;
                int start = field.BitOffset;
                return $"{Register.Name}[{stop}:{start}]";
            }
            return Register?.Name ?? DisplayName;
        }
    }

    /// <summary>十進位值</summary>
    public string DecimalValue
    {
        get
        {
            if (Register != null)
            {
                return Register.Value.ToString("D3");
            }
            return "0";
        }
    }

    /// <summary>子項目集合</summary>
    public ObservableCollection<RegisterItemViewModel> Children { get; set; } = new();

    /// <summary>父項目</summary>
    public RegisterItemViewModel? Parent { get; set; }

    /// <summary>關聯的 Peripheral 模型</summary>
    public PeripheralModel? Peripheral { get; set; }

    /// <summary>關聯的 Register 模型</summary>
    public RegisterModel? Register { get; set; }

    /// <summary>關聯的 Field 模型</summary>
    public FieldModel? Field { get; set; }

    /// <summary>是否為唯讀</summary>
    public bool IsReadOnly
    {
        get
        {
            return Type switch
            {
                ItemType.Register => Register?.IsReadOnly ?? true,
                ItemType.Field => Register?.IsReadOnly ?? true,  // Field 從所屬 Register 繼承唯讀屬性
                _ => true
            };
        }
    }

    /// <summary>讀取暫存器的委派（由 RegisterViewViewModel 提供）</summary>
    public Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? ReadRegisterAction { get; set; }

    /// <summary>寫入暫存器的委派（由 RegisterViewViewModel 提供）</summary>
    public Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? WriteRegisterAction { get; set; }

    /// <summary>
    /// 使用者變更數值時的回調（用於自動寫入）
    /// 由 RegisterViewViewModel 提供，確保生命週期與 ViewModel 一致
    /// </summary>
    public Action<PeripheralModel, RegisterModel>? OnValueChangedByUserAction { get; set; }

    /// <summary>
    /// 讀取暫存器命令（僅用於 Register 類型）
    /// </summary>
    [RelayCommand]
    private async Task ReadRegister(System.Threading.CancellationToken token)
    {
        if (Type != ItemType.Register || ReadRegisterAction == null)
            return;

        await ReadRegisterAction(this, token);
    }

    /// <summary>
    /// 寫入暫存器命令（僅用於 Register 類型）
    /// </summary>
    [RelayCommand]
    private async Task WriteRegister(System.Threading.CancellationToken token)
    {
        if (Type != ItemType.Register || WriteRegisterAction == null)
            return;

        await WriteRegisterAction(this, token);
    }

    /// <summary>
    /// 重置暫存器值為預設值
    /// </summary>
    [RelayCommand]
    private void ResetValue()
    {
        if (Register != null)
        {
            Register.Value = Register.ResetValue;
        }
    }

    /// <summary>
    /// 儲存當前值作為參考值（用於後續比較）
    /// </summary>
    public void SaveCurrentValueAsReference()
    {
        if (Register != null)
        {
            _previousValue = Register.Value;
            _referenceValue = Register.Value;
            IsValueChanged = false;
            Register.ValueColor = "Black";
        }
    }

    /// <summary>
    /// 比較當前值與參考值，如果不同則標記為已變更
    /// </summary>
    public void CheckValueChange()
    {
        if (Register != null)
        {
            IsValueChanged = (Register.Value != _referenceValue);
            Register.ValueColor = IsValueChanged ? "Red" : "Black";
        }
    }

    /// <summary>
    /// 根據位元數取得十六進位格式字串
    /// </summary>
    /// <param name="sizeInBits">位元數（8, 16, 32...）</param>
    /// <returns>格式字串（"X2", "X4", "X8"...）</returns>
    private static string GetHexFormat(uint sizeInBits)
    {
        // 計算需要的十六進位位數：每 4 位元 = 1 個十六進位字元
        int hexDigits = (int)((sizeInBits + 3) / 4); // 向上取整
        return $"X{hexDigits}";
    }

    // =========================================================================
    // Factory Methods & Event Subscription Logic
    // =========================================================================

    /// <summary>
    /// 從 Peripheral 建立 ViewModel
    /// </summary>
    public static RegisterItemViewModel FromPeripheral(PeripheralModel peripheral, uint addressSize, ILogger logger,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? readRegisterAction = null,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? writeRegisterAction = null,
        Action<PeripheralModel, RegisterModel>? onValueChangedByUserAction = null)
    {
        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Peripheral,
            DisplayName = peripheral.Name,
            Description = peripheral.Description,
            AddressInfo = $"0x{peripheral.BaseAddress.ToString(GetHexFormat(addressSize))}",
            Peripheral = peripheral,
            _logger = logger
        };

        // 建立 Register 子項目並設置反向引用
        foreach (var register in peripheral.Registers)
        {
            // 設置反向引用
            register.ParentPeripheral = peripheral;
            var registerViewModel = FromRegister(register, peripheral.BaseAddress, addressSize, logger, readRegisterAction, writeRegisterAction, onValueChangedByUserAction);
            registerViewModel.Parent = viewModel;
            viewModel.Children.Add(registerViewModel);
        }

        // 初始化 CRC 值
        peripheral.UpdateCrc();
        viewModel._previousCrc = peripheral.Crc;

        // 訂閱事件
        viewModel.SubscribeToPeripheralEvents();

        return viewModel;
    }

    private void SubscribeToPeripheralEvents()
    {
        if (_isSubscribed || Peripheral == null) return;
        Peripheral.PropertyChanged += OnPeripheralPropertyChanged;

        // 向 PeripheralModel 註冊此訂閱者，並記錄是否為主要訂閱者
        _isPrimarySubscriber = Peripheral.RegisterSubscriber(_subscriberId);

        _isSubscribed = true;
    }

    private void UnsubscribeFromPeripheralEvents()
    {
        if (!_isSubscribed || Peripheral == null) return;
        Peripheral.PropertyChanged -= OnPeripheralPropertyChanged;

        // 向 PeripheralModel 取消註冊此訂閱者
        Peripheral.UnregisterSubscriber(_subscriberId);

        _isSubscribed = false;
        _isPrimarySubscriber = false;
    }

    private void OnPeripheralPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PeripheralModel.Crc) && Peripheral != null && _logger != null && _isPrimarySubscriber)
        {
            // 記錄 CRC 變更資訊 (過濾 Backdoor 周邊) - 僅主要訂閱者記錄，避免重複日誌
            bool isBackdoor = Peripheral.Tag.Contains("backdoor", StringComparison.OrdinalIgnoreCase);
            if (!isBackdoor)
            {
                if (ShouldHideRegisterDetails?.Invoke() == true)
                    _logger.Information("CRC 變更");
                else
                    _logger.Information($"[{Peripheral.Name}] CRC 變更: 0x{_previousCrc:X4} → 0x{Peripheral.Crc:X4}");
            }
            _previousCrc = Peripheral.Crc;
        }
    }

    /// <summary>
    /// 從 Register 建立 ViewModel
    /// </summary>
    public static RegisterItemViewModel FromRegister(RegisterModel register, uint baseAddress, uint addressSize, ILogger logger,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? readRegisterAction = null,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? writeRegisterAction = null,
        Action<PeripheralModel, RegisterModel>? onValueChangedByUserAction = null)
    {
        string addressFormat = GetHexFormat(addressSize);
        uint address = baseAddress + register.AddressOffset;

        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Register,
            DisplayName = register.Name,
            Description = register.Description,
            AddressInfo = $"0x{address.ToString(addressFormat)}",
            ValueHex = register.ValueHex,
            Register = register,
            ReadRegisterAction = readRegisterAction,
            WriteRegisterAction = writeRegisterAction,
            OnValueChangedByUserAction = onValueChangedByUserAction,
            _logger = logger,
            // 儲存初始化時的值作為 previousValue
            _previousValue = register.Value,
            // 同時設定參考值
            _referenceValue = register.Value
        };

        // 建立 Field 子項目
        foreach (var field in register.Fields)
        {
            var fieldViewModel = FromField(field, register, logger);
            fieldViewModel.Parent = viewModel;
            viewModel.Children.Add(fieldViewModel);
        }

        // 初始化參考值
        viewModel.SaveCurrentValueAsReference();

        // 訂閱事件
        viewModel.SubscribeToRegisterEvents();

        return viewModel;
    }

    private void SubscribeToRegisterEvents()
    {
        if (_isSubscribed || Register == null) return;
        Register.PropertyChanged += OnRegisterPropertyChanged;
        Register.ValueChangedByUser += OnRegisterValueChangedByUser;

        // 向 RegisterModel 註冊此訂閱者，並記錄是否為主要訂閱者
        _isPrimarySubscriber = Register.RegisterSubscriber(_subscriberId);

        _isSubscribed = true;
    }

    private void UnsubscribeFromRegisterEvents()
    {
        if (!_isSubscribed || Register == null) return;
        Register.PropertyChanged -= OnRegisterPropertyChanged;
        Register.ValueChangedByUser -= OnRegisterValueChangedByUser;

        // 向 RegisterModel 取消註冊此訂閱者
        Register.UnregisterSubscriber(_subscriberId);

        _isSubscribed = false;
        _isPrimarySubscriber = false;
    }

    private void OnRegisterValueChangedByUser(object? sender, uint newValue)
    {
        if (Register != null && Register.ParentPeripheral != null)
        {
            OnValueChangedByUserAction?.Invoke(Register.ParentPeripheral, Register);
        }
    }

    private void OnRegisterPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Register == null) return;

        if (e.PropertyName == nameof(RegisterModel.Value))
        {
            string valueFormat = GetHexFormat(Register.Size);
            uint address = Register.AddressOffset + (Register.ParentPeripheral?.BaseAddress ?? 0);
            string addressFormat = "X8"; // Default

            // 嘗試取得 Address Size (需要從 Parent 獲取，這裡簡化)

            // 記錄暫存器值變更（僅主要訂閱者記錄，避免重複日誌）
            if (_previousValue != Register.Value && _logger != null && _isPrimarySubscriber)
            {
                if (ShouldHideRegisterDetails?.Invoke() == true)
                {
                    _logger.Information("暫存器值變更");
                }
                else
                {
                    _logger.Information($"暫存器 [{Register.Name}] 值變更: 0x{_previousValue.ToString(valueFormat)} → 0x{Register.Value.ToString(valueFormat)} (位址: 0x{address.ToString(addressFormat)})");
                }
                _previousValue = Register.Value;
            }

            // 檢查數值變更並更新顏色
            CheckValueChange();
        }
        else if (e.PropertyName == nameof(RegisterModel.ValueHex))
        {
            ValueHex = Register.ValueHex;
        }
    }

    /// <summary>
    /// 從 Field 建立 ViewModel
    /// </summary>
    public static RegisterItemViewModel FromField(FieldModel field, RegisterModel parentRegister, ILogger logger)
    {
        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Field,
            DisplayName = field.Name,
            Description = field.Description,
            AddressInfo = $"[{field.BitOffset + field.BitWidth - 1:D2}:{field.BitOffset:D2}]",
            Field = field,
            Register = parentRegister,
            _logger = logger
        };

        viewModel.SubscribeToFieldEvents();

        return viewModel;
    }

    private void SubscribeToFieldEvents()
    {
        if (_isSubscribed || Field == null) return;
        Field.PropertyChanged += OnFieldPropertyChanged;
        _isSubscribed = true;
    }

    private void UnsubscribeFromFieldEvents()
    {
        if (!_isSubscribed || Field == null) return;
        Field.PropertyChanged -= OnFieldPropertyChanged;
        _isSubscribed = false;
    }

    private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Field == null || Register == null) return;

        // 記錄欄位值變更（降級為 Debug 以減少日誌噪音）
        if (_logger != null)
        {
            if (e.PropertyName == nameof(FieldModel.Value))
            {
                _logger.Debug($"欄位 [{Field.Name}] 值變更: {(Field.Value ? "1" : "0")} ({(Field.Value ? "啟用" : "停用")})");
            }
            else if (e.PropertyName == nameof(FieldModel.NumericValue))
            {
                _logger.Debug($"欄位 [{Field.Name}] 數值變更: {Field.FormattedValue} (位元範圍: [{Field.BitOffset + Field.BitWidth - 1}:{Field.BitOffset}])");
            }
        }

        // 當 Field 值改變時通知 Register 更新
        if (e.PropertyName == nameof(FieldModel.Value) ||
            e.PropertyName == nameof(FieldModel.NumericValue))
        {
            Register.UpdateValueFromField(Field);
        }
    }

    /// <summary>
    /// 當 IsFieldsExpanded 改變時，展開或折疊該 Peripheral 下的所有 Field
    /// </summary>
    partial void OnIsFieldsExpandedChanged(bool value)
    {
        if (Type == ItemType.Peripheral)
        {
            ToggleFieldsExpansion(value);
        }
    }

    /// <summary>
    /// 展開或折疊該 Peripheral 下所有 Register 的 Field
    /// </summary>
    private void ToggleFieldsExpansion(bool isExpanded)
    {
        foreach (var register in Children) // Register 層
        {
            // 控制 Register 的展開狀態來顯示/隱藏 Field
            register.IsExpanded = isExpanded;
        }
    }

    // =========================================================================
    // IDisposable Implementation
    // =========================================================================

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposedValue)
        {
            if (disposing)
            {
                // 解除事件訂閱
                switch (Type)
                {
                    case ItemType.Peripheral:
                        UnsubscribeFromPeripheralEvents();
                        break;
                    case ItemType.Register:
                        UnsubscribeFromRegisterEvents();
                        break;
                    case ItemType.Field:
                        UnsubscribeFromFieldEvents();
                        break;
                }

                // 遞迴釋放子項目
                foreach (var child in Children)
                {
                    child.Dispose();
                }
                Children.Clear();
            }

            // 釋放 unmanaged 資源 (如果有)
            _disposedValue = true;
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
