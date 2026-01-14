using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using GmtTestTool.Models;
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
                _viewModel.Messages.CollectionChanged -= OnMessagesCollectionChanged;
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            }

            _viewModel = value;
            DataContext = _viewModel;

            if (_viewModel != null)
            {
                // 訂閱新的 ViewModel
                _viewModel.ScrollToEndRequested += OnScrollToEndRequested;
                _viewModel.Messages.CollectionChanged += OnMessagesCollectionChanged;
                _viewModel.PropertyChanged += OnViewModelPropertyChanged;
                ReloadConsole();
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
                ConsoleRichTextBox.ScrollToEnd();
            }
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConsoleViewModel.ShowTimestamp) ||
            e.PropertyName == nameof(ConsoleViewModel.FilterText))
        {
            ReloadConsole();
        }
    }

    private void OnMessagesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                if (e.NewItems != null)
                {
                    foreach (ConsoleMessage message in e.NewItems)
                    {
                        if (ViewModel?.IsMatchFilter(message) == true)
                        {
                            AppendMessage(message);
                        }
                    }
                }
                break;
            case NotifyCollectionChangedAction.Remove:
                if (e.OldItems != null)
                {
                    // 由於是 Log，通常是從頭部移除（超出 MaxLineCount）
                    for (int i = 0; i < e.OldItems.Count; i++)
                    {
                        if (ConsoleRichTextBox.Document.Blocks.Count > 0)
                        {
                            ConsoleRichTextBox.Document.Blocks.Remove(ConsoleRichTextBox.Document.Blocks.FirstBlock);
                        }
                    }
                }
                break;
            case NotifyCollectionChangedAction.Reset:
                ConsoleRichTextBox.Document.Blocks.Clear();
                break;
        }
    }

    private void ReloadConsole()
    {
        ConsoleRichTextBox.Document.Blocks.Clear();
        if (ViewModel != null)
        {
            foreach (var message in ViewModel.Messages)
            {
                if (ViewModel.IsMatchFilter(message))
                {
                    AppendMessage(message);
                }
            }
        }
    }

    private bool IsMatchFilter(ConsoleMessage message)
    {
        return ViewModel?.IsMatchFilter(message) ?? true;
    }

    private void AppendMessage(ConsoleMessage message)
    {
        var run = new Run();
        
        // 綁定文字內容
        Binding textBinding = new Binding(nameof(ConsoleMessage.DisplayText))
        {
            Source = message,
            Mode = BindingMode.OneWay
        };
        BindingOperations.SetBinding(run, Run.TextProperty, textBinding);

        // 綁定顏色
        Binding foregroundBinding = new Binding(nameof(ConsoleMessage.Foreground))
        {
            Source = message,
            Mode = BindingMode.OneWay
        };
        BindingOperations.SetBinding(run, TextElement.ForegroundProperty, foregroundBinding);

        var paragraph = new Paragraph(run);
        ConsoleRichTextBox.Document.Blocks.Add(paragraph);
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
