using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// USB 連接管理視窗
/// </summary>
public partial class UsbConnectionWindow : Window
{
    public UsbConnectionViewModel ViewModel { get; }

    public UsbConnectionWindow(UsbConnectionViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = ViewModel;
    }
}
