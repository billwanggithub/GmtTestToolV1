using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    public partial class ProgrammingModeWindow : Window
    {
        public ProgrammingModeWindow(ProgrammingModeViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        public ProgrammingModeViewModel ViewModel => (ProgrammingModeViewModel)DataContext;
    }
}
