using System.Windows;
using GmtTestTool.ViewModels;
using GmtTestTool.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GmtTestTool.Views
{
    public partial class RegisterTestWindow : Window
    {
        public RegisterTestWindow(RegisterTestViewModel viewModel, ILogger logger)
        {
            InitializeComponent();
            DataContext = viewModel;
            logger.Information($"RegisterTestWindow created. ViewModel Hash: {viewModel.GetHashCode()}");
        }
    }
}
