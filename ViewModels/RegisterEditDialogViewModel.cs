using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;

namespace GmtTestTool.ViewModels;

/// <summary>
/// Register 編輯對話框的 ViewModel
/// </summary>
public partial class RegisterEditDialogViewModel : ObservableObject
{
    /// <summary>
    /// 暫存器名稱
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// 標籤（Tag）
    /// </summary>
    [ObservableProperty]
    private string _tag = string.Empty;

    /// <summary>
    /// 顯示名稱
    /// </summary>
    [ObservableProperty]
    private string _displayName = string.Empty;

    /// <summary>
    /// 位址偏移
    /// </summary>
    [ObservableProperty]
    private string _addressOffsetHex = "0x00";

    /// <summary>
    /// 大小（位元數）
    /// </summary>
    [ObservableProperty]
    private string _sizeText = "32";

    /// <summary>
    /// 存取模式
    /// </summary>
    [ObservableProperty]
    private string _access = "read-write";

    /// <summary>
    /// 重置值
    /// </summary>
    [ObservableProperty]
    private string _resetValueHex = "0x00000000";

    /// <summary>
    /// 描述
    /// </summary>
    [ObservableProperty]
    private string _description = string.Empty;

    /// <summary>
    /// 是否為編輯模式（false 表示新增模式）
    /// </summary>
    public bool IsEditMode { get; private set; }

    /// <summary>
    /// 驗證輸入是否有效
    /// </summary>
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Name) &&
        IsValidHexValue(AddressOffsetHex) &&
        IsValidNumber(SizeText) &&
        IsValidHexValue(ResetValueHex);

    /// <summary>
    /// 建構子（新增模式）
    /// </summary>
    public RegisterEditDialogViewModel()
    {
        IsEditMode = false;
        Name = "NewRegister";
    }

    /// <summary>
    /// 建構子（編輯模式）
    /// </summary>
    /// <param name="register">要編輯的 Register</param>
    public RegisterEditDialogViewModel(RegisterModel register)
    {
        IsEditMode = true;
        Name = register.Name;
        Tag = register.Tag;
        DisplayName = register.DisplayName;
        AddressOffsetHex = $"0x{register.AddressOffset:X2}";
        SizeText = register.Size.ToString();
        Access = register.Access;
        ResetValueHex = $"0x{register.ResetValue:X8}";
        Description = register.Description;
    }

    /// <summary>
    /// 將資料應用到 RegisterModel
    /// </summary>
    /// <param name="register">目標 RegisterModel</param>
    public void ApplyTo(RegisterModel register)
    {
        register.Name = Name;
        register.Tag = Tag;
        register.DisplayName = DisplayName;
        register.AddressOffset = ParseHexValue(AddressOffsetHex);
        register.Size = ParseNumber(SizeText);
        register.Access = Access;
        register.ResetValue = ParseHexValue(ResetValueHex);
        register.Description = Description;
    }

    /// <summary>
    /// 驗證十六進位值格式
    /// </summary>
    private bool IsValidHexValue(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        var cleanHex = hex.Trim().Replace("0x", "").Replace("0X", "");
        return uint.TryParse(cleanHex, System.Globalization.NumberStyles.HexNumber, null, out _);
    }

    /// <summary>
    /// 驗證數字格式
    /// </summary>
    private bool IsValidNumber(string text)
    {
        return uint.TryParse(text, out _);
    }

    /// <summary>
    /// 解析十六進位值
    /// </summary>
    private uint ParseHexValue(string hex)
    {
        var cleanHex = hex.Trim().Replace("0x", "").Replace("0X", "");
        return uint.TryParse(cleanHex, System.Globalization.NumberStyles.HexNumber, null, out var result) ? result : 0;
    }

    /// <summary>
    /// 解析數字
    /// </summary>
    private uint ParseNumber(string text)
    {
        return uint.TryParse(text, out var result) ? result : 0;
    }
}
