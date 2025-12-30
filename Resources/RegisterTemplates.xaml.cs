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
            if (sender is TextBox textBox)
            {
                if (e.Key == System.Windows.Input.Key.Enter)
                {
                    var bindingExpression = textBox.GetBindingExpression(TextBox.TextProperty);
                    bindingExpression?.UpdateSource();
                    textBox.SelectAll();
                    e.Handled = true;
                }
                else if (e.Key == System.Windows.Input.Key.Tab)
                {
                    var bindingExpression = textBox.GetBindingExpression(TextBox.TextProperty);
                    bindingExpression?.UpdateSource();
                }
            }
        }
    }
}
