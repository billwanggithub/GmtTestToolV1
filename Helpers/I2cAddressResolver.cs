using System;
using System.Linq;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Helpers;

/// <summary>
/// I2C 設備地址解析器
/// 負責統一管理 I2C 設備地址的解析和更新邏輯
/// </summary>
public class I2cAddressResolver
{
    private readonly ILogger _logger;

    public I2cAddressResolver(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 解析有效的 I2C 設備地址
    /// 優先順序：Peripheral.I2cDeviceAddress > defaultAddress
    /// </summary>
    /// <param name="peripheral">周邊模組（可為 null）</param>
    /// <param name="defaultAddress">預設地址（來自 i2cconfig.json）</param>
    /// <returns>有效的 I2C 設備地址（8-bit 格式）</returns>
    public byte ResolveAddress(PeripheralModel? peripheral, byte defaultAddress)
    {
        return peripheral?.I2cDeviceAddress ?? defaultAddress;
    }

    /// <summary>
    /// 更新 I2C 服務的設備地址（如果地址有變更）
    /// </summary>
    /// <param name="i2cService">I2C 服務實例</param>
    /// <param name="peripheral">目標周邊（若為 null 則使用預設周邊）</param>
    /// <param name="defaultAddress">預設地址</param>
    /// <param name="defaultPeripheral">預設周邊（通常為 "General" 標籤的周邊）</param>
    /// <param name="quietMode">靜默模式（不輸出 Debug 日誌，減少日誌噪音）</param>
    public void UpdateServiceAddress(
        II2cService i2cService,
        PeripheralModel? peripheral,
        byte defaultAddress,
        PeripheralModel? defaultPeripheral = null,
        bool quietMode = false)
    {
        // 如果沒有指定周邊，使用預設周邊
        peripheral ??= defaultPeripheral;

        byte effectiveAddress = ResolveAddress(peripheral, defaultAddress);

        // 僅在地址真的改變時才更新並記錄（減少日誌噪音）
        if (i2cService.DeviceAddress != effectiveAddress)
        {
            i2cService.DeviceAddress = effectiveAddress;

            if (!quietMode)
            {
                _logger.Debug($"已更新 I2C 設備地址: 0x{effectiveAddress:X2} (周邊: {peripheral?.Name ?? "Default"})");
            }
        }
    }

    /// <summary>
    /// 從暫存器樹中尋找 "General" 標籤的周邊作為預設周邊
    /// </summary>
    /// <param name="tree">暫存器樹狀結構</param>
    /// <returns>General 周邊，若不存在則返回第一個周邊，若樹為空則返回 null</returns>
    public PeripheralModel? GetDefaultPeripheral(System.Collections.ObjectModel.ObservableCollection<RegisterItemViewModel> tree)
    {
        if (tree == null || tree.Count == 0)
            return null;

        // 優先尋找 "General" 標籤的周邊
        foreach (var peripheralItem in tree)
        {
            if (peripheralItem.Peripheral != null &&
                string.Equals(peripheralItem.Peripheral.Tag, "General", StringComparison.OrdinalIgnoreCase))
            {
                return peripheralItem.Peripheral;
            }
        }

        // 若找不到，返回第一個周邊
        return tree.FirstOrDefault()?.Peripheral;
    }

    /// <summary>
    /// 從選中的樹狀項目中提取 Peripheral
    /// 支援從 Peripheral/Register/Field 項目往上追溯
    /// </summary>
    /// <param name="selectedItem">選中的樹狀項目</param>
    /// <param name="tree">暫存器樹狀結構（用於查找所屬周邊）</param>
    /// <returns>對應的 Peripheral，若無法找到則返回 null</returns>
    public PeripheralModel? ExtractPeripheralFromSelection(
        RegisterItemViewModel? selectedItem,
        System.Collections.ObjectModel.ObservableCollection<RegisterItemViewModel> tree)
    {
        if (selectedItem == null)
            return null;

        // 1. 如果選中的就是 Peripheral，直接返回
        if (selectedItem.Type == RegisterItemViewModel.ItemType.Peripheral)
        {
            return selectedItem.Peripheral;
        }

        // 2. 如果是 Register，尋找其父級 Peripheral
        if (selectedItem.Type == RegisterItemViewModel.ItemType.Register)
        {
            return FindPeripheralForRegister(selectedItem, tree);
        }

        // 3. 如果是 Field，先找 Register 再找 Peripheral
        if (selectedItem.Type == RegisterItemViewModel.ItemType.Field)
        {
            var (peripheral, _) = FindRegisterInfoForField(selectedItem, tree);
            return peripheral;
        }

        return null;
    }

    /// <summary>
    /// 找到 RegisterItemViewModel 對應的 Peripheral
    /// </summary>
    private PeripheralModel? FindPeripheralForRegister(
        RegisterItemViewModel registerItem,
        System.Collections.ObjectModel.ObservableCollection<RegisterItemViewModel> tree)
    {
        foreach (var peripheralItem in tree)
        {
            if (peripheralItem.Peripheral != null)
            {
                foreach (var regItem in peripheralItem.Children)
                {
                    if (regItem == registerItem)
                    {
                        return peripheralItem.Peripheral;
                    }
                }
            }
        }
        return null;
    }

    /// <summary>
    /// 找到 Field 項目所屬的周邊與暫存器資訊
    /// </summary>
    private (PeripheralModel? Peripheral, RegisterModel? Register) FindRegisterInfoForField(
        RegisterItemViewModel fieldItem,
        System.Collections.ObjectModel.ObservableCollection<RegisterItemViewModel> tree)
    {
        foreach (var peripheralItem in tree)
        {
            if (peripheralItem.Peripheral == null) continue;

            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Register == null) continue;

                foreach (var child in registerItem.Children)
                {
                    if (child == fieldItem)
                    {
                        return (peripheralItem.Peripheral, registerItem.Register);
                    }
                }
            }
        }
        return (null, null);
    }
}
