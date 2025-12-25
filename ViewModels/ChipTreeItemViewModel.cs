using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 晶片編輯器的 TreeView 項目 ViewModel
/// 支援五層結構：Device → Chip → Peripheral → Register → Field
/// </summary>
public partial class ChipTreeItemViewModel : ObservableObject
{
    /// <summary>是否展開</summary>
    [ObservableProperty]
    private bool _isExpanded;

    /// <summary>是否選中</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>
    /// 項目類型（Device、Chip、Peripheral、Register 或 Field）
    /// </summary>
    public enum ItemType
    {
        Device,
        Chip,
        Peripheral,
        Register,
        Field
    }

    /// <summary>節點類型</summary>
    public ItemType Type { get; set; }

    /// <summary>顯示名稱</summary>
    [ObservableProperty]
    private string _displayName = string.Empty;

    /// <summary>描述</summary>
    [ObservableProperty]
    private string _description = string.Empty;

    /// <summary>位址或位移資訊</summary>
    [ObservableProperty]
    private string _addressInfo = string.Empty;

    /// <summary>子項目集合</summary>
    public ObservableCollection<ChipTreeItemViewModel> Children { get; set; } = new();

    /// <summary>關聯的 Device 模型</summary>
    public DeviceModel? Device { get; set; }

    /// <summary>關聯的 Chip 模型</summary>
    public ChipModel? Chip { get; set; }

    /// <summary>關聯的 Peripheral 模型</summary>
    public PeripheralModel? Peripheral { get; set; }

    /// <summary>關聯的 Register 模型</summary>
    public RegisterModel? Register { get; set; }

    /// <summary>關聯的 Field 模型</summary>
    public FieldModel? Field { get; set; }

    /// <summary>
    /// 從 Device 建立 ViewModel
    /// </summary>
    public static ChipTreeItemViewModel FromDevice(DeviceModel device)
    {
        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Device,
            DisplayName = device.Name,
            Description = $"{device.Chips.Count} 個晶片",
            Device = device
        };

        // 訂閱 Device.Name 變更
        device.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(DeviceModel.Name))
            {
                viewModel.DisplayName = device.Name;
            }
        };

        // 建立 Chip 子項目
        foreach (var chip in device.Chips)
        {
            chip.ParentDevice = device;
            viewModel.Children.Add(FromChip(chip));
        }

        return viewModel;
    }

    /// <summary>
    /// 從 Chip 建立 ViewModel
    /// </summary>
    public static ChipTreeItemViewModel FromChip(ChipModel chip)
    {
        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Chip,
            DisplayName = chip.Name,
            Description = chip.Description,
            AddressInfo = $"{chip.Protocol}@{chip.Address}",
            Chip = chip
        };

        // 訂閱 Chip 屬性變更
        chip.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(ChipModel.Name))
            {
                viewModel.DisplayName = chip.Name;
            }
            else if (e.PropertyName == nameof(ChipModel.Description))
            {
                viewModel.Description = chip.Description;
            }
            else if (e.PropertyName == nameof(ChipModel.Protocol) || e.PropertyName == nameof(ChipModel.Address))
            {
                viewModel.AddressInfo = $"{chip.Protocol}@{chip.Address}";
            }
        };

        // 建立 Peripheral 子項目
        foreach (var peripheral in chip.Peripherals)
        {
            viewModel.Children.Add(FromPeripheral(peripheral));
        }

        return viewModel;
    }

    /// <summary>
    /// 從 Peripheral 建立 ViewModel
    /// </summary>
    public static ChipTreeItemViewModel FromPeripheral(PeripheralModel peripheral)
    {
        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Peripheral,
            DisplayName = peripheral.Name,
            Description = peripheral.Description,
            AddressInfo = $"0x{peripheral.BaseAddress:X8}",
            Peripheral = peripheral
        };

        // 訂閱 Peripheral 屬性變更
        peripheral.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(PeripheralModel.Name))
            {
                viewModel.DisplayName = peripheral.Name;
            }
            else if (e.PropertyName == nameof(PeripheralModel.Description))
            {
                viewModel.Description = peripheral.Description;
            }
            else if (e.PropertyName == nameof(PeripheralModel.BaseAddress))
            {
                viewModel.AddressInfo = $"0x{peripheral.BaseAddress:X8}";
            }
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
    public static ChipTreeItemViewModel FromRegister(RegisterModel register, uint baseAddress)
    {
        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Register,
            DisplayName = register.Name,
            Description = register.Description,
            AddressInfo = $"0x{baseAddress + register.AddressOffset:X8}",
            Register = register
        };

        // 訂閱 Register 屬性變更
        register.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(RegisterModel.Name))
            {
                viewModel.DisplayName = register.Name;
            }
            else if (e.PropertyName == nameof(RegisterModel.Description))
            {
                viewModel.Description = register.Description;
            }
            else if (e.PropertyName == nameof(RegisterModel.AddressOffset))
            {
                viewModel.AddressInfo = $"0x{baseAddress + register.AddressOffset:X8}";
            }
        };

        // 建立 Field 子項目
        foreach (var field in register.Fields)
        {
            viewModel.Children.Add(FromField(field));
        }

        return viewModel;
    }

    /// <summary>
    /// 從 Field 建立 ViewModel
    /// </summary>
    public static ChipTreeItemViewModel FromField(FieldModel field)
    {
        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Field,
            DisplayName = field.Name,
            Description = field.Description,
            AddressInfo = $"[{field.BitOffset}:{field.BitOffset + field.BitWidth - 1}]",
            Field = field
        };

        // 訂閱 Field 屬性變更
        field.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(FieldModel.Name))
            {
                viewModel.DisplayName = field.Name;
            }
            else if (e.PropertyName == nameof(FieldModel.Description))
            {
                viewModel.Description = field.Description;
            }
            else if (e.PropertyName == nameof(FieldModel.BitOffset) || e.PropertyName == nameof(FieldModel.BitWidth))
            {
                viewModel.AddressInfo = $"[{field.BitOffset}:{field.BitOffset + field.BitWidth - 1}]";
            }
        };

        return viewModel;
    }
}
