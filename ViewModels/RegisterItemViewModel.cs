using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels;

/// <summary>
/// TreeView 項目的 ViewModel
/// 支援三層結構：Peripheral → Register → Field
/// </summary>
        public partial class RegisterItemViewModel  : ObservableObject
        {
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
    
            /// <summary>之前的值（用於比較）</summary>
            private uint _previousValue;
    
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

    /// <summary>位址或位移（十六進位字串）</summary>
    public string AddressInfo { get; set; } = string.Empty;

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
            IsValueChanged = (Register.Value != _previousValue);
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

    /// <summary>
    /// 從 Peripheral 建立 ViewModel
    /// </summary>
    /// <param name="peripheral">周邊模組</param>
    /// <param name="addressSize">位址寬度（位元數）</param>
    /// <param name="logger">日誌服務</param>
    /// <param name="readRegisterAction">讀取暫存器的委派（可選）</param>
    /// <param name="writeRegisterAction">寫入暫存器的委派（可選）</param>
    public static RegisterItemViewModel FromPeripheral(PeripheralModel peripheral, uint addressSize, ILogger logger,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? readRegisterAction = null,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? writeRegisterAction = null)
    {
        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Peripheral,
            DisplayName = peripheral.Name,
            Description = peripheral.Description,
            AddressInfo = $"0x{peripheral.BaseAddress.ToString(GetHexFormat(addressSize))}",
            Peripheral = peripheral
        };

        // 建立 Register 子項目並設置反向引用
        foreach (var register in peripheral.Registers)
        {
            // 設置反向引用
            register.ParentPeripheral = peripheral;
            var registerViewModel = FromRegister(register, peripheral.BaseAddress, addressSize, logger, readRegisterAction, writeRegisterAction);
            registerViewModel.Parent = viewModel;
            viewModel.Children.Add(registerViewModel);
        }

        // 初始化 CRC 值
        peripheral.UpdateCrc();

        // 訂閱 CRC 變更事件，記錄 CRC 資訊
        ushort previousCrc = peripheral.Crc;
        peripheral.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(PeripheralModel.Crc))
            {
                // 記錄 CRC 變更資訊
                logger.Information($"[{peripheral.Name}] CRC 變更: 0x{previousCrc:X4} → 0x{peripheral.Crc:X4}");
                previousCrc = peripheral.Crc;
            }
        };

        return viewModel;
    }

    /// <summary>
    /// 從 Register 建立 ViewModel
    /// </summary>
    /// <param name="register">暫存器</param>
    /// <param name="baseAddress">基址</param>
    /// <param name="addressSize">位址寬度（位元數）</param>
    /// <param name="logger">日誌服務</param>
    /// <param name="readRegisterAction">讀取暫存器的委派（可選）</param>
    /// <param name="writeRegisterAction">寫入暫存器的委派（可選）</param>
    public static RegisterItemViewModel FromRegister(RegisterModel register, uint baseAddress, uint addressSize, ILogger logger,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? readRegisterAction = null,
        Func<RegisterItemViewModel, System.Threading.CancellationToken, Task>? writeRegisterAction = null)
    {
        string addressFormat = GetHexFormat(addressSize);
        string valueFormat = GetHexFormat(register.Size);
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
            WriteRegisterAction = writeRegisterAction
        };

        // 追蹤暫存器的舊值
        uint previousValue = register.Value;

        // 訂閱 Register 的值變更事件
        register.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(RegisterModel.Value))
            {
                // 記錄暫存器值變更（使用動態格式）
                if (previousValue != register.Value)
                {
                    logger.Information($"暫存器 [{register.Name}] 值變更: 0x{previousValue.ToString(valueFormat)} → 0x{register.Value.ToString(valueFormat)} (位址: 0x{address.ToString(addressFormat)})");
                    previousValue = register.Value;
                }
                
                // 檢查數值變更並更新顏色
                viewModel.CheckValueChange();
            }

            if (e.PropertyName == nameof(RegisterModel.ValueHex))
            {
                viewModel.ValueHex = register.ValueHex;
                // Setter handles PropertyChanged
                // viewModel.OnPropertyChanged(nameof(ValueHex));
            }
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

        return viewModel;
    }

    /// <summary>
    /// 從 Field 建立 ViewModel
    /// 建立欄位層級的 TreeView 項目，並設置屬性變更事件處理器
    /// </summary>
    /// <param name="field">欄位模型，包含位元範圍、名稱和值資訊</param>
    /// <param name="parentRegister">父暫存器模型，用於值更新時的反向通知</param>
    /// <param name="logger">日誌服務，用於記錄欄位值變更事件</param>
    /// <returns>設定完成的 RegisterItemViewModel 實例，類型為 ItemType.Field</returns>
    /// <remarks>
    /// 此方法會自動訂閱欄位的 PropertyChanged 事件，當欄位值改變時：
    /// 1. 記錄值變更到日誌
    /// 2. 通知父暫存器更新其值
    /// </remarks>
    public static RegisterItemViewModel FromField(FieldModel field, RegisterModel parentRegister, ILogger logger)
    {
        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Field,
            DisplayName = field.Name,
            Description = field.Description,
            AddressInfo = $"[{field.BitOffset + field.BitWidth - 1:D2}:{field.BitOffset:D2}]",
            Field = field,
            Register = parentRegister
        };

        // 訂閱 Field 的值變更事件
        field.PropertyChanged += (s, e) =>
        {
            // 記錄欄位值變更
            if (e.PropertyName == nameof(FieldModel.Value))
            {
                logger.Information($"欄位 [{field.Name}] 值變更: {(field.Value ? "1" : "0")} ({(field.Value ? "啟用" : "停用")})");
            }
            else if (e.PropertyName == nameof(FieldModel.NumericValue))
            {
                logger.Information($"欄位 [{field.Name}] 數值變更: {field.FormattedValue} (位元範圍: [{field.BitOffset + field.BitWidth - 1}:{field.BitOffset}])");
            }

            // 當 Field 值改變時（無論是 Value 還是 NumericValue），通知 Register 更新
            if (e.PropertyName == nameof(FieldModel.Value) ||
                e.PropertyName == nameof(FieldModel.NumericValue))
            {
                parentRegister.UpdateValueFromField(field);
            }
        };

        return viewModel;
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
}
