using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    /// <summary>
    /// I2cTestWindow.xaml 的互動邏輯
    /// </summary>
    public partial class I2cTestWindow : Window
    {
        public I2cTestWindow(I2cTestViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
