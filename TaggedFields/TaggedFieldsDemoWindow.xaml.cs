using System.Threading.Tasks;
using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.TaggedFields;

public partial class TaggedFieldsDemoWindow : Window
{
    public TaggedFieldsDemoWindow(TaggedFieldsDemoViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        
        // Auto-initialize when loaded
        Loaded += async (s, e) => await viewModel.InitializeAsync();
    }
}
