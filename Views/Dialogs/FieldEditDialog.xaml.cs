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

        // 綁定屬性
        NameTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Name)));
        TagTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Tag)));
        BitOffsetTextTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.BitOffsetText)));
        BitWidthTextTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.BitWidthText)));
        DescriptionTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Description)));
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
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        };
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
