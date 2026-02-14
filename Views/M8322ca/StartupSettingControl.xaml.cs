using GmtTestTool.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GmtTestTool.Views.M8322ca;

public partial class StartupSettingControl : UserControl
{
    private bool _isDragging;
    private Point _dragStartPoint;
    private double _initialX;
    private double _initialY;
    private ListBoxItem? _draggedItem;
    private ListBox? _activeListBox;

    public StartupSettingControl()
    {
        InitializeComponent();
    }

    private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not M8322caViewModel vm || !vm.IsEditMode) return;

        DependencyObject source = (DependencyObject)e.OriginalSource;
        if (IsInteractive(source)) return;

        _draggedItem = FindParent<ListBoxItem>(source);
        _activeListBox = sender as ListBox;

        if (_draggedItem != null && _activeListBox != null)
        {
            _dragStartPoint = e.GetPosition(_activeListBox);
            _initialX = Canvas.GetLeft(_draggedItem);
            _initialY = Canvas.GetTop(_draggedItem);

            if (double.IsNaN(_initialX)) _initialX = 0;
            if (double.IsNaN(_initialY)) _initialY = 0;

            _isDragging = true;
            _activeListBox.SelectedItem = _draggedItem;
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
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed && _draggedItem != null && _activeListBox != null)
        {
            Point currentPoint = e.GetPosition(_activeListBox);
            double deltaX = currentPoint.X - _dragStartPoint.X;
            double deltaY = currentPoint.Y - _dragStartPoint.Y;

            Canvas.SetLeft(_draggedItem, _initialX + deltaX);
            Canvas.SetTop(_draggedItem, _initialY + deltaY);
        }
    }

    private void ListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        _activeListBox = null;
    }

    private Viewbox? GetActiveViewbox()
    {
        if (_activeListBox == Mode0CanvasListBox) return Mode0Viewbox;
        if (_activeListBox == Mode1CanvasListBox) return Mode1Viewbox;
        if (_activeListBox == Mode2CanvasListBox) return Mode2Viewbox;
        return null;
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (DataContext is not M8322caViewModel vm || !vm.IsEditMode) return;

        if (sender is Thumb thumb)
        {
            var item = FindParent<ListBoxItem>(thumb);
            if (item != null)
            {
                // 找到包含此 thumb 的 Viewbox 以計算縮放因子
                var listBox = FindParent<ListBox>(thumb);
                var viewbox = listBox != null ? FindParentViewbox(listBox) : null;

                double scaleX = 1, scaleY = 1;
                if (viewbox?.Child is FrameworkElement content && content.ActualWidth > 0 && content.ActualHeight > 0)
                {
                    scaleX = viewbox.ActualWidth / content.ActualWidth;
                    scaleY = viewbox.ActualHeight / content.ActualHeight;
                }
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

    private Viewbox? FindParentViewbox(DependencyObject child)
    {
        var parent = System.Windows.Media.VisualTreeHelper.GetParent(child);
        while (parent != null)
        {
            if (parent is Viewbox vb) return vb;
            parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
        }
        return null;
    }

    private T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null && child is not T)
        {
            child = System.Windows.Media.VisualTreeHelper.GetParent(child);
        }
        return child as T;
    }
}
