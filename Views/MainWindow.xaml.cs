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

        // 在建構函式中立即設定初始位置（避免視窗先出現在預設位置再移動）
        const int margin = 50;
        Left = SystemParameters.VirtualScreenLeft + margin;
        Top = SystemParameters.VirtualScreenTop + margin;

        // 訂閱視窗事件
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    /// <summary>
    /// 視窗載入時確認位置（備用檢查）
    /// </summary>
    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // 二次確認位置（防止被其他代碼修改）
        const int margin = 50;
        if (Left != SystemParameters.VirtualScreenLeft + margin ||
            Top != SystemParameters.VirtualScreenTop + margin)
        {
            Left = SystemParameters.VirtualScreenLeft + margin;
            Top = SystemParameters.VirtualScreenTop + margin;
        }
    }

    /// <summary>
    /// 視窗關閉時清理子視窗
    /// </summary>
    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // 調用原有的 CleanupCommand（透過 ViewModel）
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.CloseAllChildWindows();
        }
    }
}