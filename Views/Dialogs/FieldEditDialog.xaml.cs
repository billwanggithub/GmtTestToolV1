using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using GmtTestTool.ViewModels;
using GmtTestTool.Services;

namespace GmtTestTool.Views.Dialogs;

/// <summary>
/// Field 編輯對話框
/// </summary>
public partial class FieldEditDialog : Window
{
    public FieldEditDialogViewModel ViewModel { get; }

    /// <summary>
    /// 建構子
    /// </summary>
    /// <param name="viewModel">ViewModel</param>
    public FieldEditDialog(FieldEditDialogViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;
        DataContext = ViewModel;

        // 設定標題
        TitleText.Text = viewModel.IsEditMode ? "編輯 Field" : "新增 Field";

        // 綁定基本屬性
        NameTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Name)));
        TagTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Tag)));
        BitOffsetTextTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.BitOffsetText)));
        BitWidthTextTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.BitWidthText)));
        DescriptionTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Description)));

        // 綁定選項屬性
        OptionsJsonTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.OptionsJson)));
        OptionsMapJsonTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.OptionsMapJson)));
        FormulaExpressionTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.FormulaExpression)));
        FormulaStartTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.FormulaStartText)));
        FormulaCountTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.FormulaCountText)));
        FormulaStepTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.FormulaStepText)));
        FormulaOffsetTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.FormulaOffsetText)));
        FormulaFormatTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.FormulaFormat)));
        
        // 綁定 Python 屬性
        PythonScriptNameTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.PythonScriptName)));

        // 初始化選項類型選擇
        InitializeOptionsTypeSelection();
    }

    /// <summary>
    /// 初始化選項類型選擇
    /// </summary>
    private void InitializeOptionsTypeSelection()
    {
        // 根據 ViewModel 的選項類型設定 ComboBox 選擇
        int selectedIndex = ViewModel.SelectedOptionsType switch
        {
            OptionsType.None => 0,
            OptionsType.Options => 1,
            OptionsType.OptionsMap => 2,
            OptionsType.OptionsFormula => 3,
            OptionsType.OptionsPython => 4,
            _ => 0
        };

        OptionsTypeComboBox.SelectedIndex = selectedIndex;
        UpdateOptionsVisibility(ViewModel.SelectedOptionsType);
    }

    /// <summary>
    /// 選項類型變更事件
    /// </summary>
    private void OptionsTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OptionsTypeComboBox.SelectedItem is ComboBoxItem selectedItem)
        {
            var tag = selectedItem.Tag?.ToString() ?? "None";
            var optionsType = tag switch
            {
                "Options" => OptionsType.Options,
                "OptionsMap" => OptionsType.OptionsMap,
                "OptionsFormula" => OptionsType.OptionsFormula,
                "OptionsPython" => OptionsType.OptionsPython,
                _ => OptionsType.None
            };

            ViewModel.SelectedOptionsType = optionsType;
            UpdateOptionsVisibility(optionsType);
        }
    }

    /// <summary>
    /// 更新選項面板可見性
    /// </summary>
    private void UpdateOptionsVisibility(OptionsType optionsType)
    {
        OptionsPanel.Visibility = optionsType == OptionsType.Options ? Visibility.Visible : Visibility.Collapsed;
        OptionsMapPanel.Visibility = optionsType == OptionsType.OptionsMap ? Visibility.Visible : Visibility.Collapsed;
        OptionsFormulaPanel.Visibility = optionsType == OptionsType.OptionsFormula ? Visibility.Visible : Visibility.Collapsed;
        OptionsPythonPanel.Visibility = optionsType == OptionsType.OptionsPython ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// 建立綁定
    /// </summary>
    private Binding CreateBinding(string propertyName)
    {
        return new Binding(propertyName)
        {
            Source = ViewModel,
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.LostFocus
        };
    }

    private void TextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            if (sender is System.Windows.FrameworkElement element)
            {
                element.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
            }
        }
    }

    /// <summary>
    /// 儲存按鈕點擊事件
    /// </summary>
    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.IsValid)
        {
            CustomMessageBox.Show("請填寫所有必填欄位並確保格式正確！\n\n注意：\n- 位元偏移必須在 0-31 之間\n- 位元寬度必須在 1-32 之間\n- 位元偏移 + 位元寬度不能超過 32",
                "驗證錯誤", MsgBoxButton.OK, MsgBoxImage.Warning);
            return;
        }

        DialogResult = true;
        Close();
    }

    /// <summary>
    /// 取消按鈕點擊事件
    /// </summary>
    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
