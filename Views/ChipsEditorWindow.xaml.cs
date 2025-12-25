using System.Windows;
using System.Windows.Controls;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// 晶片編輯器視窗
/// </summary>
public partial class ChipsEditorWindow : Window
{
    public ChipsEditorViewModel ViewModel { get; }

    /// <summary>
    /// 建構子
    /// </summary>
    /// <param name="viewModel">ViewModel</param>
    public ChipsEditorWindow(ChipsEditorViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;
        DataContext = ViewModel;
    }

    /// <summary>
    /// TreeView 選中項目變更事件
    /// </summary>
    private void TreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is ChipTreeItemViewModel item)
        {
            ViewModel.SelectedItem = item;
            UpdatePropertyPanelVisibility();
        }
        else
        {
            ViewModel.SelectedItem = null;
            UpdatePropertyPanelVisibility();
        }
    }

    /// <summary>
    /// 更新屬性面板可見性
    /// </summary>
    private void UpdatePropertyPanelVisibility()
    {
        if (ViewModel.SelectedItem == null)
        {
            NoSelectionHint.Visibility = Visibility.Visible;
            PropertyPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            NoSelectionHint.Visibility = Visibility.Collapsed;
            PropertyPanel.Visibility = Visibility.Visible;
        }
    }
}
