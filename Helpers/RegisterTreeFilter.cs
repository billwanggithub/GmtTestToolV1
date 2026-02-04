using System;
using System.Collections.Generic;
using System.Linq;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Helpers;

/// <summary>
/// 暫存器樹狀結構過濾器
/// 負責根據搜尋文字和操作模式過濾暫存器項目
/// </summary>
public class RegisterTreeFilter
{
    /// <summary>
    /// 套用過濾規則到暫存器樹
    /// </summary>
    /// <param name="tree">暫存器樹狀結構</param>
    /// <param name="searchText">搜尋文字（空字串表示不搜尋）</param>
    /// <param name="isUserMode">是否為 User Mode（User Mode 會隱藏 backdoor 周邊）</param>
    public void ApplyFilter(
        IEnumerable<RegisterItemViewModel> tree,
        string searchText,
        bool isUserMode)
    {
        bool isSearching = !string.IsNullOrWhiteSpace(searchText);

        foreach (var item in tree)
        {
            // User Mode 強制隱藏 backdoor 周邊
            if (isUserMode && IsBackdoorPeripheral(item))
            {
                SetVisibility(item, false);
                continue;
            }

            if (isSearching)
            {
                // 執行搜尋過濾
                FilterItem(item, searchText);
            }
            else
            {
                // 顯示全部（除了被強制隱藏的）
                SetVisibility(item, true);
            }
        }
    }

    /// <summary>
    /// 檢查是否為 Backdoor 周邊
    /// </summary>
    private static bool IsBackdoorPeripheral(RegisterItemViewModel item)
    {
        return item.Type == RegisterItemViewModel.ItemType.Peripheral &&
               item.Peripheral?.Tag?.Contains("backdoor", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// 遞迴過濾項目（回傳該項目是否應該可見）
    /// </summary>
    /// <param name="item">要過濾的項目</param>
    /// <param name="searchText">搜尋文字</param>
    /// <returns>該項目是否應該可見</returns>
    private static bool FilterItem(RegisterItemViewModel item, string searchText)
    {
        // 1. 檢查當前項目本身是否匹配
        bool selfMatches = DoesItemMatch(item, searchText);

        // 2. 遞迴檢查子項目，並收集是否有任何子項目匹配
        bool anyChildMatches = false;
        foreach (var child in item.Children)
        {
            if (FilterItem(child, searchText))
            {
                anyChildMatches = true;
            }
        }

        // 3. 決定當前項目的可見性：
        // - 如果自己匹配，則可見
        // - 如果任何子項目匹配，則自己也必須可見（以顯示匹配的子項）
        bool isVisible = selfMatches || anyChildMatches;
        item.IsVisible = isVisible;

        // 如果是因為子項目匹配而顯示，自動展開以顯示結果
        if (anyChildMatches && !string.IsNullOrWhiteSpace(searchText))
        {
            item.IsExpanded = true;
        }

        return isVisible;
    }

    /// <summary>
    /// 檢查項目是否匹配搜尋條件
    /// </summary>
    private static bool DoesItemMatch(RegisterItemViewModel item, string searchText)
    {
        // 檢查顯示名稱
        if (item.DisplayName.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            return true;

        // 檢查位址資訊
        if (item.AddressInfo.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            return true;

        // 檢查描述
        if (item.Description != null && item.Description.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            return true;

        // 檢查 Tag（根據項目類型）
        return item.Type switch
        {
            RegisterItemViewModel.ItemType.Peripheral when item.Peripheral?.Tag != null =>
                item.Peripheral.Tag.Contains(searchText, StringComparison.OrdinalIgnoreCase),

            RegisterItemViewModel.ItemType.Register when item.Register?.Tag != null =>
                item.Register.Tag.Contains(searchText, StringComparison.OrdinalIgnoreCase),

            RegisterItemViewModel.ItemType.Field when item.Field?.Tag != null =>
                item.Field.Tag.Contains(searchText, StringComparison.OrdinalIgnoreCase),

            _ => false
        };
    }

    /// <summary>
    /// 設定項目及其子項目的可見性（遞迴）
    /// </summary>
    private static void SetVisibility(RegisterItemViewModel item, bool isVisible)
    {
        item.IsVisible = isVisible;
        foreach (var child in item.Children)
        {
            SetVisibility(child, isVisible);
        }
    }

    /// <summary>
    /// 清除所有過濾條件，顯示所有項目（除了 User Mode 下的 backdoor）
    /// </summary>
    /// <param name="tree">暫存器樹狀結構</param>
    /// <param name="isUserMode">是否為 User Mode</param>
    public void ClearFilter(IEnumerable<RegisterItemViewModel> tree, bool isUserMode)
    {
        ApplyFilter(tree, string.Empty, isUserMode);
    }
}
