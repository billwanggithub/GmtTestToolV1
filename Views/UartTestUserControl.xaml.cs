using System.Windows.Controls;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    /// <summary>
    /// UartTestUserControl.xaml 的互動邏輯
    /// </summary>
    public partial class UartTestUserControl : UserControl
    {
        public UartTestUserControl()
        {
            InitializeComponent();
        }

        private void ReceiveDataTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is UartTestViewModel viewModel && viewModel.IsAutoScroll)
            {
                ReceiveDataTextBox.ScrollToEnd();
            }
        }

        private void TextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                if (sender is System.Windows.FrameworkElement element)
                {
                    element.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
                }
            }
        }
    }
}
