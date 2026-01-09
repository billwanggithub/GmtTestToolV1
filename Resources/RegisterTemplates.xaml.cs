using System.Windows;
using System.Windows.Controls;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Resources
{
    public partial class RegisterTemplates : ResourceDictionary
    {
        public RegisterTemplates()
        {
            InitializeComponent();
        }

        private void RegisterTextBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox && textBox.DataContext is RegisterItemViewModel viewModel)
            {
                textBox.IsReadOnly = viewModel.IsReadOnly;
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

        private void Control_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // 防止 TreeViewItem 攔截 ComboBox 的點擊事件
            if (sender is ComboBox comboBox && !comboBox.IsDropDownOpen)
            {
                comboBox.Focus();
                comboBox.IsDropDownOpen = true;
                e.Handled = true;
            }
        }
    }
}
