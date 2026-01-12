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

        private void ReceiveDataTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is UartHidApiTestViewModel viewModel && viewModel.IsAutoScroll)
            {
                ReceiveDataTextBox.ScrollToEnd();
            }
        }
    }
}