using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;
using Newtonsoft.Json;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 選項類型枚舉
/// </summary>
public enum OptionsType
{
    None,
    Options,
    OptionsMap,
    OptionsFormula,
    OptionsPython
}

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
    private string? _description;

    /// <summary>
    /// 選項類型
    /// </summary>
    [ObservableProperty]
    private OptionsType _selectedOptionsType = OptionsType.None;

    /// <summary>
    /// Options JSON 文字（用於編輯 options 陣列）
    /// </summary>
    [ObservableProperty]
    private string _optionsJson = string.Empty;

    /// <summary>
    /// OptionsMap JSON 文字（用於編輯 optionsMap 陣列）
    /// </summary>
    [ObservableProperty]
    private string _optionsMapJson = string.Empty;

    /// <summary>
    /// OptionsFormula - Expression
    /// </summary>
    [ObservableProperty]
    private string _formulaExpression = string.Empty;

    /// <summary>
    /// OptionsFormula - Start
    /// </summary>
    [ObservableProperty]
    private string _formulaStartText = "0";

    /// <summary>
    /// OptionsFormula - Count
    /// </summary>
    [ObservableProperty]
    private string _formulaCountText = "0";

    /// <summary>
    /// OptionsFormula - Step
    /// </summary>
    [ObservableProperty]
    private string _formulaStepText = "1";

    /// <summary>
    /// OptionsFormula - Offset
    /// </summary>
    [ObservableProperty]
    private string _formulaOffsetText = "0";

    /// <summary>
    /// OptionsFormula - Format
    /// </summary>
    [ObservableProperty]
    private string _formulaFormat = "F3";

    /// <summary>
    /// Python Script Name
    /// </summary>
    [ObservableProperty]
    private string _pythonScriptName = string.Empty;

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

        // 載入選項資料
        LoadOptionsFromField(field);
    }

    /// <summary>
    /// 從 FieldModel 載入選項資料
    /// </summary>
    private void LoadOptionsFromField(FieldModel field)
    {
        if (field.OptionsMap != null && field.OptionsMap.Length > 0)
        {
            SelectedOptionsType = OptionsType.OptionsMap;
            OptionsMapJson = JsonConvert.SerializeObject(field.OptionsMap, Formatting.Indented);
        }
        else if (field.OptionsFormula != null)
        {
            SelectedOptionsType = OptionsType.OptionsFormula;
            FormulaExpression = field.OptionsFormula.Expression ?? string.Empty;
            FormulaStartText = field.OptionsFormula.Start.ToString();
            FormulaCountText = field.OptionsFormula.Count.ToString();
            FormulaStepText = field.OptionsFormula.Step.ToString();
            FormulaOffsetText = field.OptionsFormula.Offset.ToString();
            FormulaFormat = field.OptionsFormula.Format ?? "F3";
        }
        else if (field.OptionsPython != null)
        {
            SelectedOptionsType = OptionsType.OptionsPython;
            PythonScriptName = field.OptionsPython.ScriptName;
        }
        else if (field.Options != null && field.Options.Length > 0)
        {
            SelectedOptionsType = OptionsType.Options;
            OptionsJson = JsonConvert.SerializeObject(field.Options, Formatting.Indented);
        }
        else
        {
            SelectedOptionsType = OptionsType.None;
        }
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

        // 清除所有選項
        field.Options = null;
        field.OptionsMap = null;
        field.OptionsFormula = null;
        field.OptionsPython = null;

        // 根據選擇的類型設定選項
        switch (SelectedOptionsType)
        {
            case OptionsType.Options:
                if (!string.IsNullOrWhiteSpace(OptionsJson))
                {
                    try
                    {
                        field.Options = JsonConvert.DeserializeObject<object[]>(OptionsJson);
                    }
                    catch
                    {
                        // 解析失敗時保持為 null
                    }
                }
                break;

            case OptionsType.OptionsMap:
                if (!string.IsNullOrWhiteSpace(OptionsMapJson))
                {
                    try
                    {
                        field.OptionsMap = JsonConvert.DeserializeObject<OptionMapItem[]>(OptionsMapJson);
                    }
                    catch
                    {
                        // 解析失敗時保持為 null
                    }
                }
                break;

            case OptionsType.OptionsFormula:
                field.OptionsFormula = new OptionsFormulaData
                {
                    Expression = string.IsNullOrWhiteSpace(FormulaExpression) ? null : FormulaExpression,
                    Start = ParseNumber(FormulaStartText),
                    Count = ParseNumber(FormulaCountText),
                    Step = ParseDecimal(FormulaStepText),
                    Offset = ParseDecimal(FormulaOffsetText),
                    Format = FormulaFormat
                };
                break;

            case OptionsType.OptionsPython:
                field.OptionsPython = new OptionsPythonData
                {
                    ScriptName = PythonScriptName
                };
                break;
        }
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

    /// <summary>
    /// 解析小數
    /// </summary>
    private decimal ParseDecimal(string text)
    {
        return decimal.TryParse(text, out var result) ? result : 0;
    }
}
