using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GmtTestTool.ViewModels;
using GmtTestTool.Services;

namespace GmtTestTool.Views
{
    public partial class RegisterTestView : UserControl
    {
        private Point _dragStartPoint;
        private double _initialX;
        private double _initialY;
        private bool _isDragging;

        public RegisterTestView()
        {
            InitializeComponent();
        }

        private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (sender is Thumb thumb && FindVisualParent<ListBoxItem>(thumb) is ListBoxItem listBoxItem &&
                listBoxItem.DataContext is RegisterItemViewModel data)
            {
                // If current size is NaN, get the actual rendered size first
                double currentWidth = double.IsNaN(data.Width) ? listBoxItem.ActualWidth : data.Width;
                double currentHeight = double.IsNaN(data.Height) ? listBoxItem.ActualHeight : data.Height;

                data.Width = Math.Max(20, currentWidth + e.HorizontalChange);
                data.Height = Math.Max(20, currentHeight + e.VerticalChange);
            }
        }

        private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(TestItemsListBox);
            
            // Check if we are clicking on a Thumb (Resize Handle)
            if (FindVisualParent<Thumb>((DependencyObject)e.OriginalSource) != null)
            {
                _isDragging = false;
                return;
            }

            ListBoxItem? listBoxItem = FindVisualParent<ListBoxItem>((DependencyObject)e.OriginalSource);
            if (listBoxItem != null)
            {
                if (listBoxItem.DataContext is RegisterItemViewModel data)
                {
                    _initialX = data.X;
                    _initialY = data.Y;
                    _isDragging = true;
                    TestItemsListBox.SelectedItem = data;
                    // Mouse.Capture(listBoxItem); // Optional: ensure mouse events stay with the item
                }
            }
        }

        private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging && e.LeftButton == MouseButtonState.Pressed && TestItemsListBox.SelectedItem is RegisterItemViewModel data)
            {
                Point currentPoint = e.GetPosition(TestItemsListBox);
                double deltaX = currentPoint.X - _dragStartPoint.X;
                double deltaY = currentPoint.Y - _dragStartPoint.Y;

                data.X = _initialX + deltaX;
                data.Y = _initialY + deltaY;
            }
            else
            {
                _isDragging = false;
            }
        }

        private void ListBoxItem_Drop(object sender, DragEventArgs e)
        {
            // Drop logic is no longer needed for free-form Canvas movement
            // but we keep the handler empty or remove it if not needed.
        }

        private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Clear selection when clicking on the background
            TestItemsListBox.SelectedItem = null;
        }

        private void CaptureToClipboard_Click(object sender, RoutedEventArgs e)
        {
            if (TestItemsListBox.SelectedItem == null) return;

            if (TestItemsListBox.ItemContainerGenerator.ContainerFromItem(TestItemsListBox.SelectedItem) is ListBoxItem itemContainer)
            {
                CaptureElementToClipboard(itemContainer);
            }
        }

        private void CopyCanvas_Click(object sender, RoutedEventArgs e)
        {
            // Capture the whole ListBox area
            CaptureElementToClipboard(TestItemsListBox);
        }

        private void CaptureElementToClipboard(FrameworkElement element)
        {
            try
            {
                double width = element.ActualWidth;
                double height = element.ActualHeight;

                if (width <= 0 || height <= 0) return;

                RenderTargetBitmap bmp = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
                VisualBrush brush = new VisualBrush(element);

                DrawingVisual visual = new DrawingVisual();
                using (DrawingContext context = visual.RenderOpen())
                {
                    context.DrawRectangle(brush, null, new Rect(new Point(0, 0), new Point(width, height)));
                }

                bmp.Render(visual);
                Clipboard.SetImage(bmp);
                // MessageBox.Show("Image captured to clipboard!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Failed to capture image: {ex.Message}", "Error", MsgBoxButton.OK, MsgBoxImage.Error);
            }
        }

        private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            DependencyObject parentObject = VisualTreeHelper.GetParent(child);
            if (parentObject == null) return null;
            if (parentObject is T parent) return parent;
            return FindVisualParent<T>(parentObject);
        }
    }
}