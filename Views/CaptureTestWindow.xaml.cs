using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    /// <summary>
    /// CaptureTestWindow.xaml 的互動邏輯
    /// </summary>
    public partial class CaptureTestWindow : Window
    {
        public CaptureTestWindow(CaptureTestViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
