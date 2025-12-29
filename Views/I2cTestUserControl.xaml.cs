using System.Windows.Controls;

namespace GmtTestTool.Views
{
    /// <summary>
    /// I2cTestUserControl.xaml 的互動邏輯
    /// </summary>
    public partial class I2cTestUserControl : UserControl
    {
        public I2cTestUserControl()
        {
            InitializeComponent();
        }

        /// <summary>
        /// 當讀取資料文字框內容變更時，自動捲動到底部
        /// </summary>
        private void ReadDataTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            // 自動捲動到最底部以顯示最新資料
            if (sender is TextBox textBox)
            {
                textBox.ScrollToEnd();
            }
        }
    }
}
