using System.Windows.Controls;

namespace GmtTestTool.Views
{
    /// <summary>
    /// HidTestUserControl.xaml 的互動邏輯
    /// </summary>
    public partial class HidTestUserControl : UserControl
    {
        public HidTestUserControl()
        {
            InitializeComponent();
        }

        /// <summary>
        /// 自動捲動到底部（當新資料加入時）
        /// </summary>
        private void ReceiveDataTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is ViewModels.HidTestViewModel viewModel && viewModel.IsAutoScroll)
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
