using System.Windows;
using WpfApp1.ViewModels;

namespace WpfApp1;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // 設定 DataContext 為 MainViewModel
        var viewModel = new MainViewModel();
        DataContext = viewModel;

        // 視窗載入完成後，提示使用者選擇 XML 檔案
        Loaded += (sender, e) =>
        {
            viewModel.SelectXmlFileCommand.Execute(null);
        };
    }
}
