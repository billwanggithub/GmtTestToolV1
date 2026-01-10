using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;
using GmtTestTool.Helpers;
using ScottPlot;

namespace GmtTestTool.Views.M8322ca
{
    public partial class SpeedCurveOooControl : UserControl
    {
        private Point _dragStartPoint;
        private double _initialX;
        private double _initialY;
        private bool _isDragging;
        private M8322caViewModel? _viewModel;
        private SpeedCurvePlotHelper? _cursorHelper;

        public SpeedCurveOooControl()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            this.Unloaded += (s, e) => Cleanup();
            
            // Setup Plot
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 105, 0, 105);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");
            SpeedCurvePlot.Plot.Title("Open Loop (OOO)");
            
            // Init Cursor Helper
            _cursorHelper = new SpeedCurvePlotHelper(SpeedCurvePlot);
            
            SpeedCurvePlot.Refresh();
        }

        private void Cleanup()
        {
            if (_viewModel != null)
            {
                _viewModel.RequestPlotUpdate -= DrawSpeedCurve;
            }
            _cursorHelper?.SetViewModel(null);
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is M8322caViewModel oldVm)
            {
                oldVm.RequestPlotUpdate -= DrawSpeedCurve;
            }
            if (e.NewValue is M8322caViewModel newVm)
            {
                _viewModel = newVm;
                _cursorHelper?.SetViewModel(newVm);
                newVm.RequestPlotUpdate += DrawSpeedCurve;
                DrawSpeedCurve();
            }
        }

        private void DrawSpeedCurve()
        {
            if (_viewModel == null) return;

            SpeedCurvePlot.Plot.Clear();
            
            // OOO Mode Formulas
            double xp1 = (_viewModel.Field0502?.Field?.NumericValue ?? 0) * 1.564;
            double xp2 = 75.0 - (15.0 - (_viewModel.Field0600?.Field?.NumericValue ?? 0)) * 3.128;
            double xp3 = 100.0 - (63.0 - (_viewModel.Field0900?.Field?.NumericValue ?? 0)) * 0.782;

            double yp1 = (_viewModel.Field0700?.Field?.NumericValue ?? 0) * 0.782;
            double yp2 = 75.0 - (63.0 - (_viewModel.Field0800?.Field?.NumericValue ?? 0)) * 0.782;
            double yp3 = (_viewModel.Field0A00?.Field?.NumericValue ?? 0) * 0.782 + 50.734;

            // Check Min Mode (Field0604)
            bool isMinMode = (_viewModel.Field0604?.Field?.NumericValue ?? 0) == 1;
            
            // Calculate Start Point (XP1 Mode + 1.2 approx, or parse from ViewModel)
            double xp1ModeVal = 0;
            if (_viewModel.Field0806?.Field?.ItemList != null && 
                _viewModel.Field0806.Field.NumericValue < _viewModel.Field0806.Field.ItemList.Count)
            {
                string? valStr = _viewModel.Field0806.Field.ItemList[(int)_viewModel.Field0806.Field.NumericValue]?.ToString();
                double.TryParse(valStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out xp1ModeVal);
            }
            // Standard offset for start point seems to be roughly + 1.2 in logic, 
            // but let's assume the "Shutdown Mode %" IS the start threshold base.
            // In ViewModel logic: Start = xp1Mode + 1.2.
            double startPoint = xp1ModeVal + 1.2;
            if (startPoint > xp1) startPoint = xp1; // Clamp

            List<double> xs = new();
            List<double> ys = new();

            if (isMinMode)
            {
                // Min Mode: Start at (0, YP1) -> (XP1, YP1)
                xs.Add(0); ys.Add(yp1);
                xs.Add(xp1); ys.Add(yp1);
            }
            else
            {
                // Shutdown Mode: Step behavior
                // (0,0) -> (stopPoint, 0) -> (stopPoint, yp1) -> (xp1, yp1)
                xs.Add(0); ys.Add(0);
                if (xp1ModeVal > 0)
                {
                    xs.Add(xp1ModeVal); ys.Add(0);
                    xs.Add(xp1ModeVal); ys.Add(yp1);
                }
                xs.Add(xp1); ys.Add(yp1);
            }

            xs.Add(xp2); ys.Add(yp2);
            xs.Add(xp3); ys.Add(yp3);
            xs.Add(100); ys.Add(100);

            var sp = SpeedCurvePlot.Plot.Add.Scatter(xs.ToArray(), ys.ToArray());
            sp.LineWidth = 2;
            sp.LinePattern = LinePattern.Dashed; // Match reference style
            sp.Color = System.Windows.Media.Colors.Blue.ToScottColor(); 
            sp.MarkerSize = 5;
            
            // Register signal for cursor tracking
            _cursorHelper?.RegisterSignal(sp);

            SpeedCurvePlot.Refresh();
        }

        // Drag Logic
        private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Only allow dragging if the global flag is enabled
            if (_viewModel == null || !_viewModel.IsEditMode) return;

            DependencyObject source = (DependencyObject)e.OriginalSource;
            
            // Check if clicking on interactive controls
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
            
            // Check for common interactive controls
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

        private void ResizeThumb_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        {
            if (_viewModel == null || !_viewModel.IsEditMode) return;

            if (sender is System.Windows.Controls.Primitives.Thumb thumb)
            {
                ListBoxItem? item = FindVisualParent<ListBoxItem>(thumb);
                if (item != null)
                {
                    double newWidth = item.ActualWidth + e.HorizontalChange;
                    double newHeight = item.ActualHeight + e.VerticalChange;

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

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (sender is TextBox textBox)
                {
                    // Move focus to trigger LostFocus and apply binding
                    textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                }
            }
        }
    }
}
