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
        DataContext = new MainViewModel();
    }
}
