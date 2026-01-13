using System.Windows;
using System.Windows.Input;
using GmtTestTool.Services;

namespace GmtTestTool.Views.Dialogs
{
    public partial class ChipSelectionWindow : Window
    {
        public ChipSelectionWindow(object dataContext)
        {
            InitializeComponent();
            DataContext = dataContext;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (ChipListBox.SelectedItem != null)
            {
                DialogResult = true;
                Close();
            }
            else
            {
                CustomMessageBox.Show("Please select a chip model.", "Selection Required", MsgBoxButton.OK, MsgBoxImage.Warning);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ChipListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ChipListBox.SelectedItem != null)
            {
                DialogResult = true;
                Close();
            }
        }
    }
}
