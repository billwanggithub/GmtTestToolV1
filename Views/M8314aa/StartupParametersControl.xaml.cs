using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views.M8314aa;

public partial class StartupParametersControl : UserControl
{
    private Point _dragStartPoint;
    private double _initialX;
    private double _initialY;
    private bool _isDragging;
    private M8314aaViewModel? _viewModel;
    public StartupParametersControl()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _viewModel = e.NewValue as M8314aaViewModel;
    }

    // Drag Logic
    private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel == null || !_viewModel.IsEditMode) return;

        DependencyObject source = (DependencyObject)e.OriginalSource;

        if (IsInteractive(source)) return;

        ListBoxItem? item = FindVisualParent<ListBoxItem>(source);
        if (item != null)
        {
            _dragStartPoint = e.GetPosition(CanvasListBox);
            _initialX = Canvas.GetLeft(item);
            _initialY = Canvas.GetTop(item);

            if (double.IsNaN(_initialX)) _initialX = 0;
            if (double.IsNaN(_initialY)) _initialY = 0;

            _isDragging = true;
            CanvasListBox.SelectedItem = item;
            item.Focus();
            e.Handled = true;
        }
    }

    private bool IsInteractive(DependencyObject source)
    {
        if (source == null) return false;

        if (FindVisualParent<ComboBox>(source) != null) return true;
        if (FindVisualParent<TextBox>(source) != null) return true;
        if (FindVisualParent<Button>(source) != null) return true;
        if (FindVisualParent<CheckBox>(source) != null) return true;
        if (FindVisualParent<System.Windows.Controls.Primitives.Thumb>(source) != null) return true;

        return false;
    }

    private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
        {
            ListBoxItem? item = CanvasListBox.SelectedItem as ListBoxItem;
            if (item != null)
            {
                Point currentPoint = e.GetPosition(CanvasListBox);
                double deltaX = currentPoint.X - _dragStartPoint.X;
                double deltaY = currentPoint.Y - _dragStartPoint.Y;

                Canvas.SetLeft(item, _initialX + deltaX);
                Canvas.SetTop(item, _initialY + deltaY);
            }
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

    private void ResizeThumb_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        if (_viewModel == null || !_viewModel.IsEditMode) return;

        if (sender is System.Windows.Controls.Primitives.Thumb thumb)
        {
            ListBoxItem? item = FindVisualParent<ListBoxItem>(thumb);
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

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        DependencyObject parentObject = VisualTreeHelper.GetParent(child);
        if (parentObject == null) return null;
        if (parentObject is T parent) return parent;
        return FindVisualParent<T>(parentObject);
    }

}
