using System;
using System.Windows.Controls;
using WpfApp1.ViewModels;

namespace WpfApp1.Views;

/// <summary>
/// ConsoleUserControl.xaml 的互動邏輯
/// </summary>
public partial class ConsoleUserControl : UserControl
{
    public ConsoleViewModel ViewModel { get; }

    public ConsoleUserControl()
    {
        InitializeComponent();
        ViewModel = new ConsoleViewModel();
        DataContext = ViewModel;

        // 訂閱滾動到底部事件
        ViewModel.ScrollToEndRequested += OnScrollToEndRequested;

        // 設定字體和字體大小的初始值
        Loaded += (s, e) =>
        {
            SetFontFamilySelection();
            SetFontSizeSelection();
        };
    }

    private void OnScrollToEndRequested(object? sender, EventArgs e)
    {
        // 滾動到底部
        MessageScrollViewer.ScrollToEnd();
    }

    /// <summary>
    /// 字體選擇改變事件
    /// </summary>
    private void FontFamilyComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem item)
        {
            ViewModel.DefaultFontFamily = item.Content.ToString() ?? "Consolas";
        }
    }

    /// <summary>
    /// 字體大小選擇改變事件
    /// </summary>
    private void FontSizeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem item)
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
