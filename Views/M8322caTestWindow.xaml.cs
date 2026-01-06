using GmtTestTool.ViewModels;
using System.Windows;

namespace GmtTestTool.Views
{
    /// <summary>
    /// Interaction logic for M8322caTestWindow.xaml
    /// </summary>
    public partial class M8322caTestWindow : Window
    {
        public M8322caTestWindow(M8322caViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
