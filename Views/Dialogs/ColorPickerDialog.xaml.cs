using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace GmtTestTool.Views.Dialogs
{
    public partial class ColorPickerDialog : Window
    {
        public string SelectedColorHex { get; private set; } = "#FFFFFF";

        public ColorPickerDialog(string initialHex)
        {
            InitializeComponent();
            HexTextBox.Text = initialHex;
            LoadStandardColors();
        }

        private void LoadStandardColors()
        {
            var colors = typeof(Colors)
                .GetProperties(BindingFlags.Static | BindingFlags.Public)
                .Select(p => p.GetValue(null))
                .Where(v => v is Color)
                .Select(v => new SolidColorBrush((Color)v!))
                .ToList();

            ColorItems.ItemsSource = colors;
        }

        private void ColorButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is SolidColorBrush brush)
            {
                var color = brush.Color;
                HexTextBox.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            SelectedColorHex = HexTextBox.Text;
            DialogResult = true;
            Close();
        }
    }
}
