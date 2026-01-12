using System.Windows.Controls;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    public partial class UartHidApiTestUserControl : UserControl
    {
        public UartHidApiTestUserControl(UartHidApiTestViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
