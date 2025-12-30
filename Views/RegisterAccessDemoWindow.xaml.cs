using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

public partial class RegisterAccessDemoWindow : Window
{
    public RegisterAccessDemoViewModel ViewModel { get; }

    public RegisterAccessDemoWindow(RegisterAccessDemoViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = ViewModel;
    }
}
