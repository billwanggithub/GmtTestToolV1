using System.Windows.Controls;

namespace GmtTestTool.Views
{
    /// <summary>
    /// PwmTestUserControl.xaml 的互動邏輯
    /// </summary>
    public partial class PwmTestUserControl : UserControl
    {
        public PwmTestUserControl()
        {
            InitializeComponent();
        }

        private void TextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                if (sender is System.Windows.FrameworkElement element)
                {
                    // 移動焦點以觸發 LostFocus 綁定更新
                    element.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
                }
            }
        }
    }
}
