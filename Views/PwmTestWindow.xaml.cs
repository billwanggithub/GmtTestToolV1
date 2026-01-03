using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    /// <summary>
    /// PwmTestWindow.xaml 的互動邏輯
    /// </summary>
    public partial class PwmTestWindow : Window
    {
        public PwmTestWindow(PwmTestViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
