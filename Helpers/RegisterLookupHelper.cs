using System;
using System.Collections.Generic;
using System.Linq;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Helpers;

/// <summary>
/// 提供查找暫存器與欄位的靜態輔助方法
/// </summary>
public static class RegisterLookupHelper
{
    /// <summary>
    /// 透過絕對位址查找暫存器模型 (RegisterModel)
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構根節點集合 (通常是 RegisterViewViewModel.RegisterTree)</param>
    /// <param name="targetAddress">目標絕對位址 (BaseAddress + AddressOffset)</param>
    /// <returns>找到的 RegisterModel，若無則回傳 null</returns>
    public static RegisterModel? FindRegisterByAddress(IEnumerable<RegisterItemViewModel> registerTree, uint targetAddress)
    {
        if (registerTree == null) return null;

        // 第一層通常是 Peripheral
        foreach (var peripheralItem in registerTree)
        {
            if (peripheralItem.Type != RegisterItemViewModel.ItemType.Peripheral || peripheralItem.Peripheral == null)
                continue;

            uint baseAddress = peripheralItem.Peripheral.BaseAddress;

            // 第二層是 Register
            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Type != RegisterItemViewModel.ItemType.Register || registerItem.Register == null)
                    continue;

                // 計算絕對位址
                uint absoluteAddress = baseAddress + registerItem.Register.AddressOffset;

                if (absoluteAddress == targetAddress)
                {
                    return registerItem.Register;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 透過暫存器位址與欄位位元位移查找欄位模型 (FieldModel)
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="registerAddress">暫存器絕對位址</param>
    /// <param name="bitOffset">欄位位元位移</param>
    /// <returns>找到的 FieldModel，若無則回傳 null</returns>
    public static FieldModel? FindFieldByAddressAndBitOffset(IEnumerable<RegisterItemViewModel> registerTree, uint registerAddress, int bitOffset)
    {
        var register = FindRegisterByAddress(registerTree, registerAddress);
        if (register == null) return null;

        return register.Fields.FirstOrDefault(f => f.BitOffset == bitOffset);
    }

    /// <summary>
    /// 透過暫存器位址與欄位名稱查找欄位模型 (FieldModel)
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="registerAddress">暫存器絕對位址</param>
    /// <param name="fieldName">欄位名稱 (不區分大小寫)</param>
    /// <returns>找到的 FieldModel，若無則回傳 null</returns>
    public static FieldModel? FindFieldByAddressAndName(IEnumerable<RegisterItemViewModel> registerTree, uint registerAddress, string fieldName)
    {
        var register = FindRegisterByAddress(registerTree, registerAddress);
        if (register == null) return null;

        return register.Fields.FirstOrDefault(f => f.Name.Equals(fieldName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 透過暫存器位址查找對應的 UI ViewModel 項目 (RegisterItemViewModel)
    /// </summary>
    /// <remarks>此方法用於需要控制 UI 行為（如展開節點、選中節點）時</remarks>
    public static RegisterItemViewModel? FindRegisterViewModelByAddress(IEnumerable<RegisterItemViewModel> registerTree, uint targetAddress)
    {
        if (registerTree == null) return null;

        foreach (var peripheralItem in registerTree)
        {
            if (peripheralItem.Type != RegisterItemViewModel.ItemType.Peripheral || peripheralItem.Peripheral == null)
                continue;

            uint baseAddress = peripheralItem.Peripheral.BaseAddress;

            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Type != RegisterItemViewModel.ItemType.Register || registerItem.Register == null)
                    continue;

                uint absoluteAddress = baseAddress + registerItem.Register.AddressOffset;

                if (absoluteAddress == targetAddress)
                {
                    return registerItem;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 透過暫存器位址與欄位名稱查找欄位對應的 UI ViewModel 項目 (RegisterItemViewModel)
    /// </summary>
    public static RegisterItemViewModel? FindFieldViewModelByAddressAndName(IEnumerable<RegisterItemViewModel> registerTree, uint targetAddress, string fieldName)
    {
        var registerItem = FindRegisterViewModelByAddress(registerTree, targetAddress);
        if (registerItem == null) return null;

        // 查找子項中的欄位
        return registerItem.Children.FirstOrDefault(c => 
            c.Type == RegisterItemViewModel.ItemType.Field && 
            c.Field != null && 
            c.Field.Name.Equals(fieldName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 透過暫存器位址與欄位位元位移查找欄位對應的 UI ViewModel 項目 (RegisterItemViewModel)
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="targetAddress">暫存器絕對位址</param>
    /// <param name="bitOffset">欄位位元位移</param>
    /// <returns>找到的 RegisterItemViewModel，若無則回傳 null</returns>
    public static RegisterItemViewModel? FindFieldViewModelByAddressAndBitOffset(IEnumerable<RegisterItemViewModel> registerTree, uint targetAddress, int bitOffset)
    {
        var registerItem = FindRegisterViewModelByAddress(registerTree, targetAddress);
        if (registerItem == null) return null;

        // 查找子項中的欄位
        return registerItem.Children.FirstOrDefault(c =>
            c.Type == RegisterItemViewModel.ItemType.Field &&
            c.Field != null &&
            c.Field.BitOffset == bitOffset);
    }

    /// <summary>
    /// 透過 Tag 查找所有符合的欄位模型 (FieldModel)
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="tag">目標 Tag (不區分大小寫)</param>
    /// <returns>符合條件的 FieldModel 集合</returns>
    public static IEnumerable<FieldModel> FindFieldsByTag(IEnumerable<RegisterItemViewModel> registerTree, string tag)
    {
        if (registerTree == null) yield break;

        foreach (var peripheralItem in registerTree)
        {
            // 確保是 Peripheral 節點
            if (peripheralItem.Type != RegisterItemViewModel.ItemType.Peripheral) continue;

            foreach (var registerItem in peripheralItem.Children)
            {
                // 確保是 Register 節點
                if (registerItem.Type != RegisterItemViewModel.ItemType.Register || registerItem.Register == null) continue;

                foreach (var field in registerItem.Register.Fields)
                {
                    if (string.Equals(field.Tag, tag, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return field;
                    }
                }
            }
        }
    }

    /// <summary>
    /// 透過 Tag 查找所有符合的欄位 ViewModel (RegisterItemViewModel)
    /// </summary>
    /// <param name="registerTree">暫存器樹狀結構</param>
    /// <param name="tag">目標 Tag (不區分大小寫)</param>
    /// <returns>符合條件的 RegisterItemViewModel 集合</returns>
    public static IEnumerable<RegisterItemViewModel> FindFieldViewModelsByTag(IEnumerable<RegisterItemViewModel> registerTree, string tag)
    {
        if (registerTree == null) yield break;

        foreach (var peripheralItem in registerTree)
        {
            if (peripheralItem.Type != RegisterItemViewModel.ItemType.Peripheral) continue;

            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Type != RegisterItemViewModel.ItemType.Register) continue;

                foreach (var fieldItem in registerItem.Children)
                {
                    if (fieldItem.Type == RegisterItemViewModel.ItemType.Field && 
                        fieldItem.Field != null && 
                        string.Equals(fieldItem.Field.Tag, tag, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return fieldItem;
                    }
                }
            }
        }
    }
}
