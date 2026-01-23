using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    /// <summary>
    /// HidTestWindow.xaml 的互動邏輯
    /// </summary>
    public partial class HidTestWindow : System.Windows.Window
    {
        /// <summary>
        /// 建構函式 - 透過 DI 注入 ViewModel
        /// </summary>
        public HidTestWindow(HidTestViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
