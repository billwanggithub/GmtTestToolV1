using System.Windows;
using System.Windows.Controls;
using GmtTestTool.ViewModels;
using GmtTestTool.Services;

namespace GmtTestTool.Views.Dialogs;

/// <summary>
/// Device 編輯對話框
/// </summary>
public partial class DeviceEditDialog : Window
{
    public DeviceEditDialogViewModel ViewModel { get; }

    /// <summary>
    /// 建構子
    /// </summary>
    /// <param name="viewModel">ViewModel</param>
    public DeviceEditDialog(DeviceEditDialogViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;
        DataContext = ViewModel;

        // 設定標題
        TitleText.Text = viewModel.IsEditMode ? "編輯 Device" : "新增 Device";

        // 綁定屬性
        NameTextBox.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(viewModel.Name))
        {
            Source = viewModel,
            Mode = System.Windows.Data.BindingMode.TwoWay,
            UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.LostFocus
        });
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
            CustomMessageBox.Show("請填寫所有必填欄位！", "驗證錯誤", MsgBoxButton.OK, MsgBoxImage.Warning);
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
