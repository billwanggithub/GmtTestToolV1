using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;

namespace GmtTestTool.ViewModels;

/// <summary>
/// Field 編輯對話框的 ViewModel
/// </summary>
public partial class FieldEditDialogViewModel : ObservableObject
{
    /// <summary>
    /// 欄位名稱
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// 標籤（Tag）
    /// </summary>
    [ObservableProperty]
    private string _tag = string.Empty;

    /// <summary>
    /// 位元偏移
    /// </summary>
    [ObservableProperty]
    private string _bitOffsetText = "0";

    /// <summary>
    /// 位元寬度
    /// </summary>
    [ObservableProperty]
    private string _bitWidthText = "1";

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
        IsValidNumber(BitOffsetText) &&
        IsValidNumber(BitWidthText) &&
        ParseNumber(BitOffsetText) < 32 &&
        ParseNumber(BitWidthText) > 0 &&
        ParseNumber(BitWidthText) <= 32 &&
        (ParseNumber(BitOffsetText) + ParseNumber(BitWidthText)) <= 32;

    /// <summary>
    /// 建構子（新增模式）
    /// </summary>
    public FieldEditDialogViewModel()
    {
        IsEditMode = false;
        Name = "NewField";
    }

    /// <summary>
    /// 建構子（編輯模式）
    /// </summary>
    /// <param name="field">要編輯的 Field</param>
    public FieldEditDialogViewModel(FieldModel field)
    {
        IsEditMode = true;
        Name = field.Name;
        Tag = field.Tag;
        BitOffsetText = field.BitOffset.ToString();
        BitWidthText = field.BitWidth.ToString();
        Description = field.Description;
    }

    /// <summary>
    /// 將資料應用到 FieldModel
    /// </summary>
    /// <param name="field">目標 FieldModel</param>
    public void ApplyTo(FieldModel field)
    {
        field.Name = Name;
        field.Tag = Tag;
        field.BitOffset = ParseNumber(BitOffsetText);
        field.BitWidth = ParseNumber(BitWidthText);
        field.Description = Description;
    }

    /// <summary>
    /// 驗證數字格式
    /// </summary>
    private bool IsValidNumber(string text)
    {
        return uint.TryParse(text, out _);
    }

    /// <summary>
    /// 解析數字
    /// </summary>
    private int ParseNumber(string text)
    {
        return int.TryParse(text, out var result) ? result : 0;
    }
}
