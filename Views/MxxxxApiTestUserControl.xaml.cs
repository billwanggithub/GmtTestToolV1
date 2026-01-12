using System.Windows.Controls;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    public partial class MxxxxApiTestUserControl : UserControl
    {
        public MxxxxApiTestUserControl(MxxxxApiTestViewModel viewModel)
        {
            InitializeComponent();
            this.DataContext = viewModel;
        }
    }
}
