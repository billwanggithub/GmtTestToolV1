using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using GmtTestTool.ViewModels;
using GmtTestTool.Services;

namespace GmtTestTool.Views.Dialogs;

/// <summary>
/// Peripheral 編輯對話框
/// </summary>
public partial class PeripheralEditDialog : Window
{
    public PeripheralEditDialogViewModel ViewModel { get; }

    /// <summary>
    /// 建構子
    /// </summary>
    /// <param name="viewModel">ViewModel</param>
    public PeripheralEditDialog(PeripheralEditDialogViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;
        DataContext = ViewModel;

        // 設定標題
        TitleText.Text = viewModel.IsEditMode ? "編輯 Peripheral" : "新增 Peripheral";

        // 綁定屬性
        NameTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Name)));
        TagTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.Tag)));
        GroupNameTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.GroupName)));
        BaseAddressHexTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.BaseAddressHex)));
        I2cDeviceAddressHexTextBox.SetBinding(TextBox.TextProperty, CreateBinding(nameof(viewModel.I2cDeviceAddressHex)));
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
            CustomMessageBox.Show("請填寫所有必填欄位並確保格式正確！", "驗證錯誤", MsgBoxButton.OK, MsgBoxImage.Warning);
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
