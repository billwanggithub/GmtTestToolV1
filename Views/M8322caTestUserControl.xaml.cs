using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;
using ScottPlot;
using ScottPlot.WPF;

namespace GmtTestTool.Views
{
    /// <summary>
    /// Interaction logic for M8322caTestUserControl.xaml
    /// </summary>
    public partial class M8322caTestUserControl : UserControl
    {
        private class PointInfo
        {
            public double PixelX { get; set; }
            public double PixelY { get; set; }
            public double PlotX { get; set; }
            public double PlotY { get; set; }
            public RegisterItemViewModel? FieldX { get; set; }
            public RegisterItemViewModel? FieldY { get; set; }
            
            public bool IsXDraggable => FieldX != null;
            public bool IsYDraggable => FieldY != null;

            // Checks if this point is near the mouse click
            public bool IsHit(double mouseX, double mouseY, double tolerance = 10)
            {
                return Math.Abs(PixelX - mouseX) < tolerance && Math.Abs(PixelY - mouseY) < tolerance;
            }
        }

        private List<PointInfo> _currentPoints = new();
        private PointInfo? _draggingPoint = null;
        private bool _isPlotDragging = false; // Dragging a data point inside the plot

        // Canvas Drag Variables
        private Point _dragStartPoint;
        private double _initialX;
        private double _initialY;
        private bool _isCanvasItemDragging;
        
        // Reference to the WpfPlot inside the DataTemplate
        private WpfPlot? _speedCurvePlot;

        public M8322caTestUserControl()
        {
            InitializeComponent();
            this.DataContextChanged += M8322caTestUserControl_DataContextChanged;
        }

        private void M8322caTestUserControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is M8322caViewModel vm)
            {
                vm.RequestPlotUpdate = UpdatePlot;
                UpdatePlot();
            }
        }

        private void SpeedCurvePlot_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is WpfPlot plot)
            {
                _speedCurvePlot = plot;
                InitializePlot();
                UpdatePlot();
            }
        }

        private void InitializePlot()
        {
            if (_speedCurvePlot == null) return;
            var plot = _speedCurvePlot.Plot;
            plot.Title("Speed Curve Preview");
            plot.XLabel("Input Duty (%)");
            plot.YLabel("Output Duty / RPM (%)");
            
            // Set axis limits slightly wider to show edge points
            plot.Axes.SetLimits(-5, 105, -5, 105);
            
            _speedCurvePlot.Refresh();
        }

        private void UpdatePlot()
        {
            if (DataContext is not M8322caViewModel vm || _speedCurvePlot == null) return;
            
            // If plot is not loaded yet, we can't draw. 
            // But we should try to reload it if it becomes available later.
            if (_speedCurvePlot == null) 
            {
                System.Diagnostics.Debug.WriteLine("[M8322caTestUserControl] UpdatePlot skipped: _speedCurvePlot is null.");
                return;
            }

            try
            {
                // Parse percentages to doubles
                double xp1 = ParsePercent(vm.M8322Xp1Setting);
                double xp2 = ParsePercent(vm.M8322Xp2Setting);
                double yp1 = ParsePercent(vm.M8322Yp1Setting);
                double yp2 = ParsePercent(vm.M8322Yp2Setting);
                double rp1 = ParsePercent(vm.M8322Rpm1Setting); 
                double rp2 = ParsePercent(vm.M8322Rpm2Setting);
                
                System.Diagnostics.Debug.WriteLine($"[UpdatePlot] XP1={xp1}, XP2={xp2}, YP1={yp1}, YP2={yp2}, RP1={rp1}, RP2={rp2}");

                var plot = _speedCurvePlot.Plot;
                plot.Clear();
                _currentPoints.Clear();
                
                // Force background to be white to ensure visibility
                plot.FigureBackground.Color = ScottPlot.Colors.White;
                plot.DataBackground.Color = ScottPlot.Colors.White;

                // Detect OOO mode (mode == 2)
                bool isOOO = vm.Field0500?.Field?.NumericValue == 2;

                double[] xs, ys;
                
                if (isOOO)
                {
                    // OOO mode
                    xs = new double[] { 0, xp1, xp2, rp1, 100 };
                    ys = new double[] { 0, yp1, yp2, rp2, rp2 };
                    RegisterPoints(vm, isOOO, xs, ys);
                }
                else
                {
                    // Standard mode
                    xs = new double[] { 0, xp1, xp2, 100 };
                    ys = new double[] { 0, yp1, yp2, rp1 > 0 ? rp1 : 100 };
                    RegisterPoints(vm, isOOO, xs, ys);
                }

                var line = plot.Add.ScatterLine(xs, ys);
                line.LineWidth = 2;
                line.Color = ScottPlot.Colors.RoyalBlue;

                // Add markers and labels
                for (int i = 0; i < xs.Length; i++)
                {
                    var marker = plot.Add.Marker(xs[i], ys[i]);
                    marker.Shape = MarkerShape.FilledCircle;
                    marker.Size = 10; 
                    marker.Color = ScottPlot.Colors.Crimson;

                    if (i > 0 && i < xs.Length - 1)
                    {
                        var txt = plot.Add.Text($"{xs[i]:F1},{ys[i]:F1}", xs[i], ys[i]);
                        txt.LabelFontSize = 10;
                        txt.LabelFontColor = ScottPlot.Colors.DarkSlateGray;
                        txt.Alignment = Alignment.LowerCenter;
                        txt.LabelBold = true;
                    }
                }

                plot.Axes.SetLimits(-5, 105, -5, 105);
                _speedCurvePlot.Refresh();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[M8322caTestUserControl] UpdatePlot Error: {ex}");
            }
        }

        private void RegisterPoints(M8322caViewModel vm, bool isOOO, double[] xs, double[] ys)
        {
            if (xs.Length > 1)
            {
                var p1 = new PointInfo { PlotX = xs[1], PlotY = ys[1], FieldX = vm.Field0502 }; 
                if (isOOO) p1.FieldY = vm.Field0700; 
                else p1.FieldY = null; 
                _currentPoints.Add(p1);
            }

            if (xs.Length > 2)
            {
                var p2 = new PointInfo { PlotX = xs[2], PlotY = ys[2], FieldX = vm.Field0600, FieldY = vm.Field0800 };
                _currentPoints.Add(p2);
            }

            if (xs.Length > 3)
            {
                if (isOOO)
                {
                    var p3 = new PointInfo { PlotX = xs[3], PlotY = ys[3], FieldX = vm.Field0900, FieldY = vm.Field0A00 };
                    _currentPoints.Add(p3);
                }
                else
                {
                    var p3 = new PointInfo { PlotX = xs[3], PlotY = ys[3], FieldX = null, FieldY = vm.Field0900 };
                    _currentPoints.Add(p3);
                }
            }
        }

        // =========================================================
        // Plot Data Interaction (Dragging points inside the plot)
        // =========================================================

        private void SpeedCurvePlot_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is M8322caViewModel vm && vm.IsUserMode) return;
            if (_speedCurvePlot == null) return;
            var mousePos = e.GetPosition(_speedCurvePlot);
            
            foreach (var p in _currentPoints)
            {
                var pix = _speedCurvePlot.Plot.GetPixel(new Coordinates(p.PlotX, p.PlotY));
                p.PixelX = pix.X;
                p.PixelY = pix.Y;
            }

            _draggingPoint = _currentPoints.FirstOrDefault(p => p.IsHit(mousePos.X, mousePos.Y));
            if (_draggingPoint != null)
            {
                _isPlotDragging = true;
                _speedCurvePlot.CaptureMouse();
                Mouse.OverrideCursor = Cursors.Hand;
                e.Handled = true; // Prevent bubbling to Canvas Drag
            }
        }

        private void SpeedCurvePlot_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPlotDragging || _draggingPoint == null || _speedCurvePlot == null) return;

            var mousePos = e.GetPosition(_speedCurvePlot);
            var plotCoords = _speedCurvePlot.Plot.GetCoordinates((float)mousePos.X, (float)mousePos.Y);

            if (_draggingPoint.IsXDraggable && _draggingPoint.FieldX != null)
                UpdateFieldToNearestValue(_draggingPoint.FieldX, plotCoords.X);

            if (_draggingPoint.IsYDraggable && _draggingPoint.FieldY != null)
                UpdateFieldToNearestValue(_draggingPoint.FieldY, plotCoords.Y);
        }

        private void SpeedCurvePlot_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isPlotDragging && _speedCurvePlot != null)
            {
                _isPlotDragging = false;
                _draggingPoint = null;
                _speedCurvePlot.ReleaseMouseCapture();
                Mouse.OverrideCursor = null;
            }
        }

        private void UpdateFieldToNearestValue(RegisterItemViewModel item, double targetValue)
        {
            if (item?.Field?.ItemList == null) return;

            int bestIndex = -1;
            double minDiff = double.MaxValue;

            for (int i = 0; i < item.Field.ItemList.Count; i++)
            {
                var obj = item.Field.ItemList[i];
                if (obj == null) continue;

                double val = ParsePercent(obj.ToString());
                double diff = Math.Abs(val - targetValue);

                if (diff < minDiff)
                {
                    minDiff = diff;
                    bestIndex = i;
                }
            }

            if (bestIndex != -1 && item.Field.NumericValue != (uint)bestIndex)
            {
                item.Field.NumericValue = (uint)bestIndex;
            }
        }

        private double ParsePercent(string? text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            string clean = text.Replace("%", "").Trim();
            // Use InvariantCulture to handle "." as decimal separator consistently
            if (double.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out double val)) return val;
            return 0;
        }

        // =========================================================
        // Canvas Dragging Logic (Moving Items on the Canvas)
        // =========================================================

        private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (sender is Thumb thumb && FindVisualParent<ListBoxItem>(thumb) is ListBoxItem listBoxItem &&
                listBoxItem.DataContext is RegisterItemViewModel data)
            {
                double currentWidth = double.IsNaN(data.Width) ? listBoxItem.ActualWidth : data.Width;
                double currentHeight = double.IsNaN(data.Height) ? listBoxItem.ActualHeight : data.Height;

                data.Width = Math.Max(20, currentWidth + e.HorizontalChange);
                data.Height = Math.Max(20, currentHeight + e.VerticalChange);
                
                // If resizing plot, refresh it
                if (data.Type == RegisterItemViewModel.ItemType.Plot && _speedCurvePlot != null)
                {
                    _speedCurvePlot.Refresh();
                }
            }
        }

        private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 0. Disable dragging in User Mode
            if (DataContext is M8322caViewModel vm && vm.IsUserMode) return;

            // 1. Identify what was clicked
            DependencyObject clickedSource = (DependencyObject)e.OriginalSource;

            // 2. Ignore dragging if clicking interactive controls
            if (FindVisualParent<TextBox>(clickedSource) != null ||
                FindVisualParent<ComboBox>(clickedSource) != null ||
                FindVisualParent<CheckBox>(clickedSource) != null)
            {
                return; 
            }

            // 3. For the Plot, we only want to drag by the Header/Border, not when interacting with the graph itself
            WpfPlot? plot = FindVisualParent<WpfPlot>(clickedSource);
            if (plot != null)
            {
                // Clicked inside WpfPlot. If it's a left click, it might be for panning or dragging points.
                // We let WpfPlot handle it and do NOT start a Canvas Drag.
                return;
            }

            // 4. Find the ListBoxItem to start dragging the whole item
            ListBoxItem? listBoxItem = FindVisualParent<ListBoxItem>(clickedSource);
            if (listBoxItem != null)
            {
                _dragStartPoint = e.GetPosition(CurveItemsListBox);
                _initialX = Canvas.GetLeft(listBoxItem);
                _initialY = Canvas.GetTop(listBoxItem);
                
                // If NaN (not set), use 0
                if (double.IsNaN(_initialX)) _initialX = 0;
                if (double.IsNaN(_initialY)) _initialY = 0;

                _isCanvasItemDragging = true;
                
                // Select the item visually
                CurveItemsListBox.SelectedItem = listBoxItem;
            }
        }

        private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isCanvasItemDragging && e.LeftButton == MouseButtonState.Pressed)
            {
                ListBoxItem? listBoxItem = FindVisualParent<ListBoxItem>((DependencyObject)e.OriginalSource);
                if (listBoxItem != null)
                {
                    Point currentPoint = e.GetPosition(CurveItemsListBox);
                    double deltaX = currentPoint.X - _dragStartPoint.X;
                    double deltaY = currentPoint.Y - _dragStartPoint.Y;

                    Canvas.SetLeft(listBoxItem, _initialX + deltaX);
                    Canvas.SetTop(listBoxItem, _initialY + deltaY);
                }
            }
            else
            {
                _isCanvasItemDragging = false;
            }
        }

        private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Deselect if clicking on empty canvas
            CurveItemsListBox.SelectedItem = null;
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