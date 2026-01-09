using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    public partial class LayoutPreviewWindow : Window
    {
        public LayoutPreviewWindow(LayoutPreviewViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
