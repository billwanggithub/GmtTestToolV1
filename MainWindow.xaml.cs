using System.Windows;
using WpfApp1.ViewModels;

namespace WpfApp1;

/// <summary>
/// MainWindow.xaml 的互動邏輯
/// 主視窗僅作為承載 RegisterViewUserControl 的容器
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // 視窗載入後自動打開控制台
        Loaded += MainWindow_Loaded;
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
}
