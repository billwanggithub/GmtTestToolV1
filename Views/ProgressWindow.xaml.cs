using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// ProgressWindow.xaml 的互動邏輯
/// </summary>
public partial class ProgressWindow : Window
{
    /// <summary>
    /// ProgressViewModel
    /// </summary>
    public ProgressViewModel ViewModel { get; }

    public ProgressWindow(ProgressViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = ViewModel;
    }
}
