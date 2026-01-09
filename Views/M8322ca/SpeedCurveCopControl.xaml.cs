using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;
using ScottPlot;

namespace GmtTestTool.Views.M8322ca
{
    public partial class SpeedCurveCopControl : UserControl
    {
        private Point _dragStartPoint;
        private double _initialX;
        private double _initialY;
        private bool _isDragging;
        private M8322caViewModel? _viewModel;

        public SpeedCurveCopControl()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            
            // Setup Plot
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 105, 0, 105);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");
            SpeedCurvePlot.Plot.Title("Open Loop (Protection)");
            SpeedCurvePlot.Refresh();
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
                newVm.RequestPlotUpdate += DrawSpeedCurve;
                DrawSpeedCurve();
            }
        }

        private void DrawSpeedCurve()
        {
            if (_viewModel == null) return;

            SpeedCurvePlot.Plot.Clear();
            
            double xp1 = (_viewModel.Field0502?.Field?.NumericValue ?? 0) * 1.564;
            double xp2 = (_viewModel.Field0600?.Field?.NumericValue ?? 0) * 3.128 + 53.08;
            double effectiveYp1 = (_viewModel.Field0900?.Field?.NumericValue ?? 0) * 0.782; // RP1
            double effectiveYp2 = (_viewModel.Field0800?.Field?.NumericValue ?? 0) * 0.782 + 50.734; // YP2
            double limitLevel = (_viewModel.Field0A00?.Field?.NumericValue ?? 0) * 0.782 + 50.0; // RP2 Limit Level

            // Green Line (Standard)
            List<double> xs = new() { 0, xp1, xp2, 100 };
            List<double> ys = new() { 0, effectiveYp1, effectiveYp2, 100 };
            var sp = SpeedCurvePlot.Plot.Add.Scatter(xs.ToArray(), ys.ToArray());
            sp.LineWidth = 2;
            sp.Color = System.Windows.Media.Colors.Green.ToScottColor();
            sp.MarkerSize = 5;

            // Orange Limit Line (Horizontal)
            var limitLine = SpeedCurvePlot.Plot.Add.HorizontalLine(limitLevel);
            limitLine.Color = System.Windows.Media.Colors.Orange.ToScottColor();
            limitLine.LineWidth = 2;
            limitLine.LinePattern = LinePattern.Solid; // Explicitly solid
            
            // Add Label for Limit if needed, or just the line is enough per image
            
            SpeedCurvePlot.Refresh();
        }

        // Drag Logic
        private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel != null && _viewModel.IsUserMode) return;

            DependencyObject source = (DependencyObject)e.OriginalSource;
            if (source is TextBox || source is ComboBox || source is ScrollViewer) return;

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

        private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            DependencyObject parentObject = VisualTreeHelper.GetParent(child);
            if (parentObject == null) return null;
            if (parentObject is T parent) return parent;
            return FindVisualParent<T>(parentObject);
        }
    }
}
