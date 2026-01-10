using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;
using GmtTestTool.Helpers;
using ScottPlot;

namespace GmtTestTool.Views.M8322ca
{
    public partial class SpeedCurveCooControl : UserControl
    {
        private Point _dragStartPoint;
        private double _initialX;
        private double _initialY;
        private bool _isDragging;
        private M8322caViewModel? _viewModel;
        private SpeedCurvePlotHelper? _cursorHelper;

        public SpeedCurveCooControl()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            this.Unloaded += (s, e) => Cleanup();
            
            // Setup Plot
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 105, 0, 105);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");
            
            // Enable Right Y-Axis for RP(%)
            SpeedCurvePlot.Plot.Axes.Right.Label.Text = "RP(%)";
            SpeedCurvePlot.Plot.Axes.Right.IsVisible = true;
            
            SpeedCurvePlot.Plot.Title("Open Loop");
            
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
                DrawSpeedCurve(); // Initial draw
            }
        }

        private void DrawSpeedCurve()
        {
            if (_viewModel == null) return;

            SpeedCurvePlot.Plot.Clear();

            // Fetch Values
            // Note: In Standard Mode (COO), V0 logic uses RP1 as the start level (before XP1).
            // YP1 is the target level at XP1 (after vertical jump).
            
            double xp1 = (_viewModel.Field0502?.Field?.NumericValue ?? 0) * 1.564;
            double xp2 = (_viewModel.Field0600?.Field?.NumericValue ?? 0) * 3.128 + 53.08;
            
            // RP1 (Start Level)
            double rp1 = (_viewModel.Field0900?.Field?.NumericValue ?? 0) * 0.782;
            
            // YP1 (Target Level after jump) - Field0700
            double yp1 = (_viewModel.Field0700?.Field?.NumericValue ?? 0) * 0.782; 
            
            // YP2
            double yp2 = (_viewModel.Field0800?.Field?.NumericValue ?? 0) * 0.782 + 50.734;

            // Start Logic (Min vs Shutdown)
            bool isMinMode = (_viewModel.Field0604?.Field?.NumericValue ?? 0) == 1;
            
            // Calculate Start Point (XP1 Mode)
            double xp1ModeVal = 0;
            if (_viewModel.Field0806?.Field?.ItemList != null && 
                _viewModel.Field0806.Field.NumericValue < _viewModel.Field0806.Field.ItemList.Count)
            {
                // Try parse item list (Standard list is usually linear, but safe to parse)
                string? valStr = _viewModel.Field0806.Field.ItemList[(int)_viewModel.Field0806.Field.NumericValue]?.ToString();
                if (!double.TryParse(valStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out xp1ModeVal))
                {
                     xp1ModeVal = (_viewModel.Field0806.Field.NumericValue) * 3.125;
                }
            }
            else
            {
                 xp1ModeVal = (_viewModel.Field0806?.Field?.NumericValue ?? 0) * 3.125;
            }
            double startPoint = xp1ModeVal + 1.2;
            if (startPoint > xp1) startPoint = xp1;

            List<double> xs = new();
            List<double> ys = new();

            // 1. Start Segment (to XP1, RP1)
            if (isMinMode)
            {
                // Min Mode: Flat at RP1
                xs.Add(0); ys.Add(rp1);
                xs.Add(xp1); ys.Add(rp1);
            }
            else
            {
                // Shutdown Mode: 0 -> Start -> RP1
                xs.Add(0); ys.Add(0);
                if (xp1ModeVal > 0)
                {
                    xs.Add(xp1ModeVal); ys.Add(0); // Start Point (0)
                    xs.Add(xp1ModeVal); ys.Add(rp1); // Jump to RP1?
                    // V0 Logic: dataX0 = {0, xp1Mode, xp1Mode, xp1}. dataY0 = {0, 0, rp1, rp1}
                    // This implies Step UP at StartPoint to RP1, then Flat to XP1.
                }
                xs.Add(xp1); ys.Add(rp1);
            }

            // 2. Vertical Jump at XP1 (RP1 -> YP1)
            // Note: Only add if RP1 != YP1 to avoid duplicate points? 
            // ScottPlot handles duplicates fine usually.
            xs.Add(xp1); ys.Add(yp1);

            // 3. Middle Segment (XP1, YP1 -> XP2, YP2)
            xs.Add(xp2); ys.Add(yp2);

            // 4. End Segment (XP2, YP2 -> 100, 100)
            xs.Add(100); ys.Add(100);

            // Plot Line
            var sp = SpeedCurvePlot.Plot.Add.Scatter(xs.ToArray(), ys.ToArray());
            sp.LineWidth = 2;
            sp.Color = System.Windows.Media.Colors.Green.ToScottColor();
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
                    textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                }
            }
        }
    }
    
    public static class ColorExtensions {
        public static ScottPlot.Color ToScottColor(this System.Windows.Media.Color color)
        {
            return new ScottPlot.Color(color.R, color.G, color.B, color.A);
        }
    }
}
