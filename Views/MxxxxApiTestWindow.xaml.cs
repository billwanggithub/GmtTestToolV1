using System.Windows;

namespace GmtTestTool.Views
{
    public partial class MxxxxApiTestWindow : Window
    {
        public MxxxxApiTestWindow(MxxxxApiTestUserControl userControl)
        {
            InitializeComponent();
            MainGrid.Children.Add(userControl);
        }
    }
}
