using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool;

/// <summary>
/// MainWindow.xaml 的互動邏輯
/// 主視窗僅作為承載 RegisterViewUserControl 的容器
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>
    /// 建構函式：使用 DI 注入 MainViewModel
    /// </summary>
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();

        // 設置 DataContext
        DataContext = viewModel;

        // 將 ViewModel 傳遞給 RegisterViewUserControl
        RegisterView.ViewModel = viewModel;

        // 視窗載入後自動打開控制台
        Loaded += MainWindow_Loaded;

        // 視窗關閉時自動關閉控制台
        Closing += MainWindow_Closing;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // 取得 MainViewModel 並自動打開控制台
        if (DataContext is MainViewModel viewModel)
        {
            // 延遲一點點時間以確保主視窗完全載入
            Dispatcher.InvokeAsync(() =>
            {
                viewModel.OpenConsoleCommand.Execute(null);
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // 取得 MainViewModel 並關閉控制台窗口
        if (DataContext is MainViewModel viewModel)
        {
            var consoleWindow = viewModel.GetConsoleWindow();
            if (consoleWindow != null && consoleWindow.IsLoaded)
            {
                consoleWindow.Close();
            }
        }
    }
}
