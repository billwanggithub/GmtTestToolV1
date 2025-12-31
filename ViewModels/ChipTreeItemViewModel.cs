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

        // 建立 Peripheral 子項目（使用 chip 的 addressSize）
        foreach (var peripheral in chip.Peripherals)
        {
            viewModel.Children.Add(FromPeripheral(peripheral, chip.AddressSize));
        }

        return viewModel;
    }

    /// <summary>
    /// 從 Peripheral 建立 ViewModel
    /// </summary>
    /// <param name="peripheral">周邊模組</param>
    /// <param name="addressSize">位址寬度（位元數）</param>
    public static ChipTreeItemViewModel FromPeripheral(PeripheralModel peripheral, uint addressSize)
    {
        string addressFormat = GetHexFormat(addressSize);

        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Peripheral,
            DisplayName = peripheral.Name,
            Description = peripheral.Description,
            AddressInfo = $"0x{peripheral.BaseAddress.ToString(addressFormat)}",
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
                viewModel.AddressInfo = $"0x{peripheral.BaseAddress.ToString(addressFormat)}";
            }
        };

        // 建立 Register 子項目（傳遞 addressSize）
        foreach (var register in peripheral.Registers)
        {
            viewModel.Children.Add(FromRegister(register, peripheral.BaseAddress, addressSize));
        }

        return viewModel;
    }

    /// <summary>
    /// 從 Register 建立 ViewModel
    /// </summary>
    /// <param name="register">暫存器</param>
    /// <param name="baseAddress">基址</param>
    /// <param name="addressSize">位址寬度（位元數）</param>
    public static ChipTreeItemViewModel FromRegister(RegisterModel register, uint baseAddress, uint addressSize)
    {
        string addressFormat = GetHexFormat(addressSize);
        uint address = baseAddress + register.AddressOffset;

        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Register,
            DisplayName = register.Name,
            Description = register.Description,
            AddressInfo = $"0x{address.ToString(addressFormat)}",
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
                uint newAddress = baseAddress + register.AddressOffset;
                viewModel.AddressInfo = $"0x{newAddress.ToString(addressFormat)}";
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
    public static ChipTreeItemViewModel FromField(FieldModel field, RegisterModel register)
    {
        var viewModel = new ChipTreeItemViewModel
        {
            Type = ItemType.Field,
            DisplayName = field.Name,
            Description = field.Description,
            AddressInfo = $"[{field.BitOffset + field.BitWidth - 1}:{field.BitOffset}]",
            Field = field,
            Register = register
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
                viewModel.AddressInfo = $"[{field.BitOffset + field.BitWidth - 1}:{field.BitOffset}]";
            }
        };

        return viewModel;
    }
}
