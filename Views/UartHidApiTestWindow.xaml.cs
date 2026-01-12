using System.Windows;

namespace GmtTestTool.Views
{
    public partial class UartHidApiTestWindow : Window
    {
        public UartHidApiTestWindow(UartHidApiTestUserControl userControl)
        {
            InitializeComponent();
            // 將注入的 UserControl 放入 Grid
            MainGrid.Children.Add(userControl);
        }
    }
}