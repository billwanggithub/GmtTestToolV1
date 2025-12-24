using System;
using System.Windows.Controls;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// ConsoleUserControl.xaml 的互動邏輯
/// </summary>
public partial class ConsoleUserControl : UserControl
{
    private ConsoleViewModel? _viewModel;

    /// <summary>
    /// ViewModel 屬性（供外部設置）
    /// </summary>
    public ConsoleViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (_viewModel != null)
            {
                // 取消訂閱舊的 ViewModel
                _viewModel.ScrollToEndRequested -= OnScrollToEndRequested;
            }

            _viewModel = value;
            DataContext = _viewModel;

            if (_viewModel != null)
            {
                // 訂閱新的 ViewModel
                _viewModel.ScrollToEndRequested += OnScrollToEndRequested;
            }
        }
    }

    public ConsoleUserControl()
    {
        InitializeComponent();

        // 設定字體和字體大小的初始值
        Loaded += (s, e) =>
        {
            SetFontFamilySelection();
            SetFontSizeSelection();
        };
    }

    private void OnScrollToEndRequested(object? sender, EventArgs e)
    {
        // 使用 Dispatcher 延遲執行，確保 UI 已經更新
        Dispatcher.BeginInvoke(new Action(() =>
        {
            // 在執行滾動前再次檢查 AutoScroll 設定，避免用戶取消勾選後仍執行排隊中的滾動操作
            if (ViewModel?.AutoScroll == true)
            {
                MessageScrollViewer.ScrollToEnd();
            }
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>
    /// 字體選擇改變事件
    /// </summary>
    private void FontFamilyComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem item && ViewModel != null)
        {
            ViewModel.DefaultFontFamily = item.Content.ToString() ?? "Consolas";
        }
    }

    /// <summary>
    /// 字體大小選擇改變事件
    /// </summary>
    private void FontSizeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem item && ViewModel != null)
        {
            if (double.TryParse(item.Content.ToString(), out double fontSize))
            {
                ViewModel.DefaultFontSize = fontSize;
            }
        }
    }

    /// <summary>
    /// 根據 ViewModel 的值設定字體選擇
    /// </summary>
    private void SetFontFamilySelection()
    {
        if (ViewModel == null) return;

        foreach (ComboBoxItem item in FontFamilyComboBox.Items)
        {
            if (item.Content.ToString() == ViewModel.DefaultFontFamily)
            {
                FontFamilyComboBox.SelectedItem = item;
                return;
            }
        }
        // 如果沒找到，選擇第一個
        if (FontFamilyComboBox.Items.Count > 0)
        {
            FontFamilyComboBox.SelectedIndex = 0;
        }
    }

    /// <summary>
    /// 根據 ViewModel 的值設定字體大小選擇
    /// </summary>
    private void SetFontSizeSelection()
    {
        if (ViewModel == null) return;

        foreach (ComboBoxItem item in FontSizeComboBox.Items)
        {
            if (double.TryParse(item.Content.ToString(), out double size) &&
                Math.Abs(size - ViewModel.DefaultFontSize) < 0.01)
            {
                FontSizeComboBox.SelectedItem = item;
                return;
            }
        }
        // 如果沒找到，選擇預設值 12
        foreach (ComboBoxItem item in FontSizeComboBox.Items)
        {
            if (item.Content.ToString() == "12")
            {
                FontSizeComboBox.SelectedItem = item;
                return;
            }
        }
    }
}
