using GmtTestTool.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;

namespace GmtTestTool.Views
{
    public partial class PlotTestWindow : Window
    {
        public PlotTestWindow(PlotTestViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            Loaded += (s, e) => viewModel.SetupDemo();
        }
    }
}
