using System.Windows;
using System.Windows.Controls;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views
{
    public partial class RegisterTestView : UserControl
    {
        public RegisterTestView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Register TextBox 載入事件 - 設定初始的 IsReadOnly 狀態
        /// </summary>
        private void RegisterTextBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox && textBox.DataContext is RegisterItemViewModel viewModel)
            {
                // 這裡暫時只使用 viewModel 的 IsReadOnly 屬性
                // 如果需要支援 AllowEditReadOnly 功能，需要從 ViewModel 獲取設定
                textBox.IsReadOnly = viewModel.IsReadOnly;
            }
        }

        /// <summary>
        /// TextBox 鍵盤事件處理器
        /// 當按下 Enter 或 Tab 鍵時,強制更新綁定
        /// </summary>
        private void TextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                // 檢查是否按下 Enter 鍵
                if (e.Key == System.Windows.Input.Key.Enter)
                {
                    // 強制更新綁定
                    var bindingExpression = textBox.GetBindingExpression(TextBox.TextProperty);
                    bindingExpression?.UpdateSource();

                    // 全選文字,方便繼續編輯
                    textBox.SelectAll();

                    e.Handled = true; // 防止發出 beep 聲
                }
                // Tab 鍵:更新綁定並讓 WPF 自動處理焦點移動
                else if (e.Key == System.Windows.Input.Key.Tab)
                {
                    // 強制更新綁定
                    var bindingExpression = textBox.GetBindingExpression(TextBox.TextProperty);
                    bindingExpression?.UpdateSource();

                    // Tab 鍵讓 WPF 自動處理焦點移動(不設定 e.Handled)
                }
            }
        }
    }
}
