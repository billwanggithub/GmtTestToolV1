using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 示範程式化存取暫存器與欄位的 ViewModel
/// </summary>
public partial class RegisterAccessDemoViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly RegisterViewViewModel _registerViewViewModel;

    [ObservableProperty]
    private string _targetAddressHex = "0x0000";

    [ObservableProperty]
    private int _targetBitOffset = 0;

    [ObservableProperty]
    private string _targetFieldName = "ENABLE";

    [ObservableProperty]
    private string _statusMessage = "就緒";

    // ===== 查找結果顯示屬性 =====

    [ObservableProperty]
    private RegisterModel? _foundRegister;

    [ObservableProperty]
    private FieldModel? _foundField;

    [ObservableProperty]
    private string _resultText = string.Empty;

    public RegisterAccessDemoViewModel(ILogger logger, RegisterViewViewModel registerViewViewModel)
    {
        _logger = logger;
        _registerViewViewModel = registerViewViewModel;
    }

    /// <summary>
    /// 檢查是否已載入晶片資料
    /// </summary>
    private bool CheckDataLoaded()
    {
        if (_registerViewViewModel.SelectedChip == null || _registerViewViewModel.RegisterTree.Count == 0)
        {
            StatusMessage = "錯誤：尚未載入晶片定義";
            ResultText = "請先在主視窗載入 JSON 並選擇晶片。";
            return false;
        }
        return true;
    }

    /// <summary>
    /// 解析十六進位位址字串
    /// </summary>
    private bool TryParseAddress(out uint address)
    {
        address = 0;
        string hex = TargetAddressHex.Replace("0x", "").Replace("0X", "").Trim();
        if (string.IsNullOrEmpty(hex)) return false;

        try
        {
            address = Convert.ToUInt32(hex, 16);
            return true;
        }
        catch
        {
            StatusMessage = "錯誤：無效的位址格式";
            return false;
        }
    }

    [RelayCommand]
    private void FindRegister()
    {
        if (!CheckDataLoaded()) return;
        if (!TryParseAddress(out uint address)) return;

        StatusMessage = $"正在查找位址 0x{address:X4}...";
        
        // 使用 Helper 查找
        var reg = RegisterLookupHelper.FindRegisterByAddress(_registerViewViewModel.RegisterTree, address);

        if (reg != null)
        {
            FoundRegister = reg;
            FoundField = null; // 清除上一次的欄位結果
            StatusMessage = $"找到暫存器: {reg.Name}";
            ResultText = $"成功找到暫存器!\n名稱: {reg.Name}\n位址: 0x{address:X4}\n目前值: 0x{reg.Value:X}";
        }
        else
        {
            FoundRegister = null;
            StatusMessage = "未找到暫存器";
            ResultText = $"在位址 0x{address:X4} 找不到任何暫存器。";
        }
    }

    [RelayCommand]
    private void FindFieldByBitOffset()
    {
        if (!CheckDataLoaded()) return;
        if (!TryParseAddress(out uint address)) return;

        StatusMessage = $"正在查找位址 0x{address:X4}, 位元位移 {TargetBitOffset}...";

        // 使用 Helper 查找
        var field = RegisterLookupHelper.FindFieldByAddressAndBitOffset(_registerViewViewModel.RegisterTree, address, TargetBitOffset);

        if (field != null)
        {
            FoundField = field;
            FoundRegister = null; // 清除
            StatusMessage = $"找到欄位: {field.Name}";
            ResultText = $"成功找到欄位 (位元位移 {TargetBitOffset})!\n名稱: {field.Name}\n位元範圍: {field.BitOffset} (寬度 {field.BitWidth})\n數值: {field.FormattedValue}";
        }
        else
        {
            FoundField = null;
            StatusMessage = "未找到欄位";
            ResultText = $"在位址 0x{address:X4} 的位元位移 {TargetBitOffset} 找不到欄位。";
        }
    }

    [RelayCommand]
    private void FindFieldByName()
    {
        if (!CheckDataLoaded()) return;
        if (!TryParseAddress(out uint address)) return;

        if (string.IsNullOrWhiteSpace(TargetFieldName))
        {
            StatusMessage = "請輸入欄位名稱";
            return;
        }

        StatusMessage = $"正在查找位址 0x{address:X4}, 名稱 '{TargetFieldName}'...";

        // 使用 Helper 查找
        var field = RegisterLookupHelper.FindFieldByAddressAndName(_registerViewViewModel.RegisterTree, address, TargetFieldName);

        if (field != null)
        {
            FoundField = field;
            FoundRegister = null;
            StatusMessage = $"找到欄位: {field.Name}";
            ResultText = $"成功找到欄位 (名稱 '{TargetFieldName}')!\n名稱: {field.Name}\n位元範圍: {field.BitOffset} (寬度 {field.BitWidth})\n數值: {field.FormattedValue}";
        }
        else
        {
            FoundField = null;
            StatusMessage = "未找到欄位";
            ResultText = $"在位址 0x{address:X4} 找不到名稱為 '{TargetFieldName}' 的欄位。";
        }
    }

    [RelayCommand]
    private void SelectInTree()
    {
        if (!CheckDataLoaded()) return;
        if (!TryParseAddress(out uint address)) return;

        // 使用 Helper 查找 ViewModel
        var itemVM = RegisterLookupHelper.FindRegisterViewModelByAddress(_registerViewViewModel.RegisterTree, address);

        if (itemVM != null)
        {
            // 操作 UI
            itemVM.IsSelected = true;
            itemVM.IsExpanded = true;
            
            // 展開父節點以確保可見
            var parent = itemVM.Parent;
            while (parent != null)
            {
                parent.IsExpanded = true;
                parent = parent.Parent;
            }

            StatusMessage = $"已在樹狀圖中選中: {itemVM.DisplayName}";
            ResultText = "已觸發 UI 更新：選中並展開對應節點。";
        }
        else
        {
            StatusMessage = "在樹狀圖中找不到對應項目";
            ResultText = "無法在 UI 樹狀圖中找到對應的 ViewModel 項目。";
        }
    }
    
    [RelayCommand]
    private void ModifyValue()
    {
        if (FoundRegister != null)
        {
            FoundRegister.Value += 1;
            ResultText += $"\n已將暫存器值 +1 -> 0x{FoundRegister.Value:X}";
        }
        else if (FoundField != null)
        {
            if (FoundField.BitWidth == 1)
                FoundField.Value = !FoundField.Value;
            else
                FoundField.NumericValue += 1;
                
            ResultText += $"\n已修改欄位值 -> {FoundField.FormattedValue}";
        }
        else
        {
            StatusMessage = "請先查找目標物件";
        }
    }
}
