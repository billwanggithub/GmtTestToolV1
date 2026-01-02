using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    public partial class FirmwareUpdateWindow : Window
    {
        public FirmwareUpdateWindow(FirmwareUpdateViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
