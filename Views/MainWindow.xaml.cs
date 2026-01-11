using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// MainWindow.xaml 的互動邏輯
/// 主視窗包含工具列和應用程式入口
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>
    /// 建構函式：使用 DI 注入 MainViewModel
    /// </summary>
    public MainWindow(MainViewModel mainViewModel)
    {
        InitializeComponent();

        // MainWindow 使用 MainViewModel
        DataContext = mainViewModel;
    }
}