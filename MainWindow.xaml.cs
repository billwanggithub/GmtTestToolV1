using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool;

/// <summary>
/// MainWindow.xaml 的互動邏輯
/// 主視窗包含工具列和 RegisterViewUserControl
/// </summary>
public partial class MainWindow : Window
{
    private readonly RegisterViewViewModel _registerViewViewModel;

    /// <summary>
    /// 公開 RegisterViewViewModel 供綁定使用
    /// </summary>
    public RegisterViewViewModel RegisterViewViewModel => _registerViewViewModel;

    /// <summary>
    /// 建構函式：使用 DI 注入 MainViewModel 和 RegisterViewViewModel
    /// </summary>
    public MainWindow(MainViewModel mainViewModel, RegisterViewViewModel registerViewViewModel)
    {
        _registerViewViewModel = registerViewViewModel;

        InitializeComponent();

        // MainWindow 使用 MainViewModel
        DataContext = mainViewModel;

        // RegisterViewUserControl 使用 RegisterViewViewModel
        RegisterView.ViewModel = registerViewViewModel;

        // 將 MainViewModel 傳遞給 RegisterViewViewModel
        _registerViewViewModel.MainViewModel = mainViewModel;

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
                
                // 初始化 RegisterViewViewModel (自動載入晶片)
                // 必須在視窗載入後呼叫，因為自動載入過程可能會顯示 ProgressWindow 並需要設置 Owner
                _registerViewViewModel.Initialize();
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

