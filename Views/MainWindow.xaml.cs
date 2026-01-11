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

        // 視窗載入後自動打開控制台
        Loaded += MainWindow_Loaded;

        // 視窗關閉時自動關閉控制台
        Closing += MainWindow_Closing;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // 取得 MainViewModel 並執行啟動流程
        if (DataContext is MainViewModel viewModel)
        {
            // 延遲一點點時間以確保主視窗完全載入
            Dispatcher.InvokeAsync(async () =>
            {
                viewModel.OpenConsoleCommand.Execute(null);
                
                // DEBUG: 臨時自動開啟工具箱視窗
                viewModel.OpenI2cTestCommand.Execute(null);
                viewModel.OpenUartTestCommand.Execute(null);
                viewModel.OpenGpioTestCommand.Execute(null);
                viewModel.OpenPwmTestCommand.Execute(null);
                viewModel.OpenHidTestCommand.Execute(null);
                viewModel.OpenUsbConnectionCommand.Execute(null);
                viewModel.OpenPlotTestCommand.Execute(null);
                
                // 執行逐步啟動流程：USB 自動偵測 -> 檢查韌體版本 -> 載入 Chip JSON
                await viewModel.PerformStartupFlowAsync();
                
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // 關閉所有子視窗
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.CloseAllChildWindows();
        }
    }
}

