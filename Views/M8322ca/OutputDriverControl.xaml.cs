using GmtTestTool.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GmtTestTool.Views.M8322ca;

public partial class OutputDriverControl : UserControl
{
    private bool _isDragging;
    private Point _clickPosition;
    private ListBoxItem? _draggedItem;

    public OutputDriverControl()
    {
        InitializeComponent();
    }

    private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not M8322caViewModel vm || !vm.IsEditMode) return;

        var element = e.OriginalSource as FrameworkElement;
        _draggedItem = FindParent<ListBoxItem>(element);

        if (_draggedItem != null)
        {
            _isDragging = true;
            _clickPosition = e.GetPosition(_draggedItem);
            _draggedItem.CaptureMouse();
        }
    }

    private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _draggedItem == null) return;

        var currentPos = e.GetPosition(CanvasListBox);
        double newX = currentPos.X - _clickPosition.X;
        double newY = currentPos.Y - _clickPosition.Y;

        Canvas.SetLeft(_draggedItem, newX);
        Canvas.SetTop(_draggedItem, newY);
    }

    private void ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging && _draggedItem != null)
        {
            _isDragging = false;
            _draggedItem.ReleaseMouseCapture();
            
            if (DataContext is M8322caViewModel vm)
            {
                // 可以記錄新位置到設定檔
            }
        }
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (DataContext is not M8322caViewModel vm || !vm.IsEditMode) return;

        var thumb = sender as Thumb;
        var item = FindParent<ListBoxItem>(thumb);

        if (item != null)
        {
            double newWidth = item.ActualWidth + e.HorizontalChange;
            double newHeight = item.ActualHeight + e.VerticalChange;

            if (newWidth > 20) item.Width = newWidth;
            if (newHeight > 20) item.Height = newHeight;
        }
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
