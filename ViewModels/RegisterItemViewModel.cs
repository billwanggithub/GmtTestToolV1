using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WpfApp1.Models;

namespace WpfApp1.ViewModels;

/// <summary>
/// TreeView 項目的 ViewModel
/// 支援三層結構：Peripheral → Register → Field
/// </summary>
public partial class RegisterItemViewModel  : ObservableObject
{
    /// <summary>是否展開</summary>
    [ObservableProperty]
    private bool _isExpanded;

    /// <summary>是否選中</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>
    /// 項目類型（Peripheral、Register 或 Field）
    /// </summary>
    public enum ItemType
    {
        Peripheral,
        Register,
        Field
    }

    /// <summary>節點類型</summary>
    public ItemType Type { get; set; }

    /// <summary>顯示名稱</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>位址或位移（十六進位字串）</summary>
    public string AddressInfo { get; set; } = string.Empty;

    /// <summary>當前值（十六進位字串）</summary>
    public string ValueHex { get; set; } = string.Empty;

    /// <summary>子項目集合</summary>
    public ObservableCollection<RegisterItemViewModel> Children { get; set; } = new();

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

    /// <summary>
    /// 從 Peripheral 建立 ViewModel
    /// </summary>
    public static RegisterItemViewModel FromPeripheral(PeripheralModel peripheral)
    {
        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Peripheral,
            DisplayName = peripheral.Name,
            Description = peripheral.Description,
            AddressInfo = $"0x{peripheral.BaseAddress:X8}",
            Peripheral = peripheral
        };

        // 建立 Register 子項目
        foreach (var register in peripheral.Registers)
        {
            viewModel.Children.Add(FromRegister(register, peripheral.BaseAddress));
        }

        return viewModel;
    }

    /// <summary>
    /// 從 Register 建立 ViewModel
    /// </summary>
    public static RegisterItemViewModel FromRegister(RegisterModel register, uint baseAddress)
    {
        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Register,
            DisplayName = register.Name,
            Description = register.Description,
            AddressInfo = $"0x{baseAddress + register.AddressOffset:X8}",
            ValueHex = register.ValueHex,
            Register = register
        };

        // 訂閱 Register 的值變更事件
        register.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(RegisterModel.ValueHex))
            {
                viewModel.ValueHex = register.ValueHex;
                viewModel.OnPropertyChanged(nameof(ValueHex));
            }
        };

        // 建立 Field 子項目
        foreach (var field in register.Fields)
        {
            viewModel.Children.Add(FromField(field, register));
        }

        return viewModel;
    }

    /// <summary>
    /// 從 Field 建立 ViewModel
    /// </summary>
    public static RegisterItemViewModel FromField(FieldModel field, RegisterModel parentRegister)
    {
        var viewModel = new RegisterItemViewModel
        {
            Type = ItemType.Field,
            DisplayName = field.Name,
            Description = field.Description,
            AddressInfo = $"[{field.BitOffset:D2}:{field.BitOffset + field.BitWidth - 1:D2}]",
            Field = field,
            Register = parentRegister
        };

        // 訂閱 Field 的值變更事件
        field.PropertyChanged += (s, e) =>
        {
            // 當 Field 值改變時（無論是 Value 還是 NumericValue），通知 Register 更新
            if (e.PropertyName == nameof(FieldModel.Value) ||
                e.PropertyName == nameof(FieldModel.NumericValue))
            {
                parentRegister.UpdateValueFromField(field);
            }
        };

        return viewModel;
    }
}
