using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    public partial class UartCdcWindow : Window
    {
        public UartCdcWindow(UartCdcViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
