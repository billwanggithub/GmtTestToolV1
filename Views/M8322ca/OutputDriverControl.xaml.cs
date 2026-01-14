using GmtTestTool.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GmtTestTool.Views.M8322ca;

public partial class OutputDriverControl : UserControl
{
    private bool _isDragging;
    private Point _dragStartPoint;
    private double _initialX;
    private double _initialY;
    private ListBoxItem? _draggedItem;

    public OutputDriverControl()
    {
        InitializeComponent();
    }

    private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not M8322caViewModel vm || !vm.IsEditMode) return;

        DependencyObject source = (DependencyObject)e.OriginalSource;
        if (IsInteractive(source)) return;

        _draggedItem = FindParent<ListBoxItem>(source);

        if (_draggedItem != null)
        {
            _dragStartPoint = e.GetPosition(CanvasListBox);
            _initialX = Canvas.GetLeft(_draggedItem);
            _initialY = Canvas.GetTop(_draggedItem);

            if (double.IsNaN(_initialX)) _initialX = 0;
            if (double.IsNaN(_initialY)) _initialY = 0;

            _isDragging = true;
            CanvasListBox.SelectedItem = _draggedItem;
            _draggedItem.Focus();
            e.Handled = true;
        }
    }

    private bool IsInteractive(DependencyObject source)
    {
        if (source == null) return false;
        if (FindParent<ComboBox>(source) != null) return true;
        if (FindParent<TextBox>(source) != null) return true;
        if (FindParent<Button>(source) != null) return true;
        if (FindParent<CheckBox>(source) != null) return true;
        if (FindParent<Thumb>(source) != null) return true;
        return false;
    }

    private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed && _draggedItem != null)
        {
            Point currentPoint = e.GetPosition(CanvasListBox);
            double deltaX = currentPoint.X - _dragStartPoint.X;
            double deltaY = currentPoint.Y - _dragStartPoint.Y;

            Canvas.SetLeft(_draggedItem, _initialX + deltaX);
            Canvas.SetTop(_draggedItem, _initialY + deltaY);
        }
    }

    private void ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
    }

    private (double ScaleX, double ScaleY) GetScaleFactors()
    {
        if (MainViewbox.Child is FrameworkElement content && content.ActualWidth > 0 && content.ActualHeight > 0)
        {
            double scaleX = MainViewbox.ActualWidth / content.ActualWidth;
            double scaleY = MainViewbox.ActualHeight / content.ActualHeight;
            return (scaleX, scaleY);
        }
        return (1.0, 1.0);
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (DataContext is not M8322caViewModel vm || !vm.IsEditMode) return;

        if (sender is Thumb thumb)
        {
            var item = FindParent<ListBoxItem>(thumb);
            if (item != null)
            {
                var (scaleX, scaleY) = GetScaleFactors();
                if (scaleX <= 0) scaleX = 1;
                if (scaleY <= 0) scaleY = 1;

                double deltaX = e.HorizontalChange / scaleX;
                double deltaY = e.VerticalChange / scaleY;

                double currentW = double.IsNaN(item.Width) ? item.ActualWidth : item.Width;
                double currentH = double.IsNaN(item.Height) ? item.ActualHeight : item.Height;

                double newWidth = currentW + deltaX;
                double newHeight = currentH + deltaY;

                if (newWidth > 20) item.Width = newWidth;
                if (newHeight > 20) item.Height = newHeight;
            }
        }
    }

    public string ExportLayout()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<!-- GmtTestTool Layout Export (Output Driver) -->");
        foreach (var item in CanvasListBox.Items)
        {
            if (item is ListBoxItem lbi && !string.IsNullOrEmpty(lbi.Name))
            {
                double left = Canvas.GetLeft(lbi);
                double top = Canvas.GetTop(lbi);
                double width = lbi.Width;
                double height = lbi.Height;
                sb.AppendFormat("            <ListBoxItem x:Name=\"{0}\" Canvas.Left=\"{1:F1}\" Canvas.Top=\"{2:F1}\" Width=\"{3:F1}\" Height=\"{4:F1}\" />\n",
                    lbi.Name, left, top, width, height);
            }
        }
        return sb.ToString();
    }

    private T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null && child is not T)
        {
            child = System.Windows.Media.VisualTreeHelper.GetParent(child);
        }
        return child as T;
    }

    private void TextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var element = sender as UIElement;
            element?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        }
    }
}
