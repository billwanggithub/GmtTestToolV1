using System.Windows.Controls;

namespace GmtTestTool.Views
{
    /// <summary>
    /// CaptureTestUserControl.xaml 的互動邏輯
    /// </summary>
    public partial class CaptureTestUserControl : UserControl
    {
        public CaptureTestUserControl()
        {
            InitializeComponent();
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
