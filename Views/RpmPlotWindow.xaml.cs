using GmtTestTool.ViewModels;
using System.Windows;

namespace GmtTestTool.Views
{
    /// <summary>
    /// RPM 繪圖視窗，用於 MXXXX Online 模式下顯示即時 RPM 數據。
    /// 直接使用 PlotViewModel 作為 DataContext，不包含任何 demo 功能。
    /// </summary>
    public partial class RpmPlotWindow : Window
    {
        public RpmPlotWindow(PlotViewModel viewModel)
        {
            InitializeComponent();
            viewModel.YAxisLabel = "RPM";
            DataContext = viewModel;
        }
    }
}
