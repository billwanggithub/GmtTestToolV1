using GmtTestTool.ViewModels;
using System.Windows;

namespace GmtTestTool.Views
{
    public partial class GpioTestWindow : Window
    {
        public GpioTestWindow(GpioTestViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
