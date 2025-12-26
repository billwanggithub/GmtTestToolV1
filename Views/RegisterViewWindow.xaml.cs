using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// RegisterViewWindow.xaml 的互動邏輯
/// 可獨立彈出的暫存器檢視器窗口
/// </summary>
public partial class RegisterViewWindow : Window
{
    /// <summary>
    /// 建構函式：使用 DI 注入 RegisterViewViewModel
    /// </summary>
    public RegisterViewWindow(RegisterViewViewModel viewModel)
    {
        InitializeComponent();

        // 設置 DataContext
        DataContext = viewModel;

        // 將 ViewModel 傳遞給 RegisterViewUserControl
        RegisterView.ViewModel = viewModel;
    }
}
