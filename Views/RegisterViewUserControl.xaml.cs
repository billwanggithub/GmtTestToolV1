using System.Windows;
using System.Windows.Controls;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;

namespace GmtTestTool;

/// <summary>
/// RegisterViewUserControl.xaml 的互動邏輯
/// 可重複使用的暫存器檢視器 UserControl
/// </summary>
public partial class RegisterViewUserControl : UserControl
{
    private RegisterViewViewModel? _viewModel;

    public RegisterViewUserControl()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 取得或設定 ViewModel (可從外部設定)
    /// </summary>
    public RegisterViewViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (_viewModel != null)
            {
                _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
            }
            _viewModel = value;
            DataContext = _viewModel;
            if (_viewModel != null)
            {
                _viewModel.PropertyChanged += ViewModel_PropertyChanged;
            }
        }
    }

    /// <summary>
    /// ViewModel 屬性變更事件
    /// </summary>
    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RegisterViewViewModel.AllowEditReadOnly))
        {
            // 強制更新所有 Register TextBox 的 IsReadOnly 狀態
            UpdateAllRegisterTextBoxes();
        }
    }

    /// <summary>
    /// Register TextBox 載入事件 - 設定初始的 IsReadOnly 狀態
    /// </summary>
    private void RegisterTextBox_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateRegisterTextBoxReadOnly(sender as TextBox);
    }

    /// <summary>
    /// 更新單一 Register TextBox 的 IsReadOnly 狀態
    /// </summary>
    private void UpdateRegisterTextBoxReadOnly(TextBox? textBox)
    {
        if (textBox?.DataContext is RegisterItemViewModel viewModel && _viewModel != null)
        {
            // 如果允許編輯唯讀暫存器，則強制設為可編輯
            textBox.IsReadOnly = _viewModel.AllowEditReadOnly ? false : viewModel.IsReadOnly;
        }
    }

    /// <summary>
    /// 更新所有 Register TextBox(當 AllowEditReadOnly 切換時)
    /// </summary>
    private void UpdateAllRegisterTextBoxes()
    {
        // 這個方法會在切換選項時被呼叫
        // 由於 UI 元素會自動在下次 Loaded 時更新,這裡留空即可
    }

    /// <summary>
    /// 全域格式選擇 ComboBox 改變事件
    /// </summary>
    private void GlobalFormatComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem selectedItem)
        {
            // 取得 RegisterViewViewModel
            if (DataContext is RegisterViewViewModel viewModel)
            {
                // 根據 Tag 設定全域格式
                if (selectedItem.Tag is string tag && int.TryParse(tag, out int formatIndex))
                {
                    viewModel.GlobalFormat = (NumericFormat)formatIndex;
                }
            }
        }
    }

    /// <summary>
    /// TextBox 鍵盤事件處理器
    /// 當按下 Enter 或 Tab 鍵時,強制更新綁定
    /// </summary>
    private void TextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            // 檢查是否按下 Enter 鍵
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                // 強制更新綁定
                var bindingExpression = textBox.GetBindingExpression(TextBox.TextProperty);
                bindingExpression?.UpdateSource();

                // 全選文字,方便繼續編輯
                textBox.SelectAll();

                e.Handled = true; // 防止發出 beep 聲
            }
            // Tab 鍵:更新綁定並讓 WPF 自動處理焦點移動
            else if (e.Key == System.Windows.Input.Key.Tab)
            {
                // 強制更新綁定
                var bindingExpression = textBox.GetBindingExpression(TextBox.TextProperty);
                bindingExpression?.UpdateSource();

                // Tab 鍵讓 WPF 自動處理焦點移動(不設定 e.Handled)
            }
        }
    }

    /// <summary>
    /// 周邊顯示按鈕點擊事件 - 顯示 ContextMenu
    /// </summary>
    private void PeripheralVisibilityButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.ContextMenu != null)
        {
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            button.ContextMenu.IsOpen = true;
        }
    }
}
