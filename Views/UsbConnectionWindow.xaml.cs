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
}
