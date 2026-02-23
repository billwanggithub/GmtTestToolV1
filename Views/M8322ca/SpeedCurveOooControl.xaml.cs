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
        private bool _isInitialized;

        public SpeedCurveOooControl()
        {
            InitializeComponent();
            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;
            DataContextChanged += OnDataContextChanged;
            
            // Setup Plot
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 100, 0, 100);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");
            // 停用縮放/平移互動
            SpeedCurvePlot.UserInputProcessor.Disable();

            // Init Cursor Helper
            _cursorHelper = new SpeedCurvePlotHelper(SpeedCurvePlot);

            _isInitialized = true;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is M8322caViewModel vm)
            {
                _viewModel = vm;
                vm.RequestPlotUpdate -= DrawSpeedCurve;
                vm.RequestPlotUpdate += DrawSpeedCurve;
                _cursorHelper?.SetViewModel(vm);
                
                Dispatcher.BeginInvoke(new System.Action(() => DrawSpeedCurve()), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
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
                newVm.RequestPlotUpdate -= DrawSpeedCurve;
                newVm.RequestPlotUpdate += DrawSpeedCurve;
                _cursorHelper?.SetViewModel(newVm);

                if (this.IsLoaded)
                {
                    // 使用非同步延遲執行,避免阻塞視圖切換
                    Dispatcher.BeginInvoke(new System.Action(() => DrawSpeedCurve()),
                        System.Windows.Threading.DispatcherPriority.Loaded);
                }
            }
        }

        private void Cleanup()
        {
            OnUnloaded(this, new RoutedEventArgs());
        }

        private bool _isDrawing;
        private void DrawSpeedCurve()
        {
            if (_viewModel == null || !_isInitialized) return;
            if (this.Visibility != Visibility.Visible) return;
            if (_isDrawing) return;

            try
            {
                _isDrawing = true;
                SpeedCurvePlot.Plot.Clear();
                
                // OOO Mode Formulas
                double xp1 = (_viewModel.Field0502?.Field?.NumericValue ?? 0) * 1.564;
                double xp2 = 75.0 - (15.0 - (_viewModel.Field0600?.Field?.NumericValue ?? 0)) * 3.128;
                double xp3 = 100.0 - (63.0 - (_viewModel.Field0900?.Field?.NumericValue ?? 0)) * 0.782;

                double yp1 = (_viewModel.Field0700?.Field?.NumericValue ?? 0) * 0.782;
                double yp2 = 75.0 - (63.0 - (_viewModel.Field0800?.Field?.NumericValue ?? 0)) * 0.782;
                double yp3 = (_viewModel.Field0A00?.Field?.NumericValue ?? 0) * 0.782 + 50.734;

                // 驗證 OOO 順序：YP3 >= YP2 >= YP1
                var violations = new List<string>();
                if (yp2 < yp1) violations.Add($"YP2({yp2:F1}) < YP1({yp1:F1})");
                if (yp3 < yp2) violations.Add($"YP3({yp3:F1}) < YP2({yp2:F1})");

                bool isMinMode = (_viewModel.Field0604?.Field?.NumericValue ?? 0) == 1;

                // Minimum 模式下停用 XP1 Shutdown mode(%)
                XP1_Shutdown_mode_Container.IsEnabled = !isMinMode;

                double xp1ModeVal = 0;
                if (_viewModel.Field0806?.Field?.ItemList != null &&
                    _viewModel.Field0806.Field.NumericValue < _viewModel.Field0806.Field.ItemList.Count)
                {
                    string? valStr = _viewModel.Field0806.Field.ItemList[(int)_viewModel.Field0806.Field.NumericValue]?.ToString();
                    double.TryParse(valStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out xp1ModeVal);
                }
                double startPoint = xp1ModeVal + 1.2;
                if (startPoint > xp1) startPoint = xp1;

                // XP 順序驗證（依模式而定）
                if (isMinMode)
                {
                    if (xp2 < xp1) violations.Add($"XP2({xp2:F1}) < XP1({xp1:F1})");
                    if (xp3 < xp2) violations.Add($"XP3({xp3:F1}) < XP2({xp2:F1})");
                }
                else
                {
                    if (xp1 < xp1ModeVal) violations.Add($"XP1({xp1:F1}) < XP1 Shutdown({xp1ModeVal:F1})");
                    if (xp2 < xp1) violations.Add($"XP2({xp2:F1}) < XP1({xp1:F1})");
                    if (xp3 < xp2) violations.Add($"XP3({xp3:F1}) < XP2({xp2:F1})");
                }

                if (violations.Count > 0)
                {
                    string rule = (string)Application.Current.FindResource("SpeedCurve_OooOrderRule");
                    _viewModel.OooSpeedCurveWarning = $"⚠ {rule}\n   {string.Join(", ", violations)}";
                }
                else
                {
                    _viewModel.OooSpeedCurveWarning = null;
                }

                // Minimum 模式或 Shutdown 模式 xp1ModeVal=0 時隱藏停轉點
                bool hideStopPoint = isMinMode || (!isMinMode && xp1ModeVal == 0);
                RunStopPointPanel.Visibility = hideStopPoint ? Visibility.Collapsed : Visibility.Visible;

                List<double> xs = new();
                List<double> ys = new();

                if (isMinMode)
                {
                    xs.Add(0); ys.Add(yp1);
                    xs.Add(xp1); ys.Add(yp1);
                }
                else
                {
                    xs.Add(0); ys.Add(0);
                    if (xp1ModeVal > 0)
                    {
                        xs.Add(xp1ModeVal); ys.Add(0);
                    }
                    xs.Add(xp1ModeVal); ys.Add(yp1);
                    xs.Add(xp1); ys.Add(yp1);
                }

                xs.Add(xp2); ys.Add(yp2);
                xs.Add(xp3); ys.Add(yp3);
                xs.Add(100); ys.Add(100);

                var sp = SpeedCurvePlot.Plot.Add.Scatter(xs.ToArray(), ys.ToArray());
                sp.LineWidth = 2;
                sp.LinePattern = LinePattern.Dashed; 
                sp.Color = System.Windows.Media.Colors.Green.ToScottColor();
                sp.MarkerSize = 5;
                
                _cursorHelper?.RegisterSignal(sp);

                // 繪製各 YP 到左側 Y 軸的水平虛線參考線
                var refColor = System.Windows.Media.Colors.DeepSkyBlue.ToScottColor();
                double[] ypValues = { yp1, yp2, yp3, 100 };
                double[] xpValues = { xp1, xp2, xp3, 100 };

                for (int i = 0; i < ypValues.Length; i++)
                {
                    // 水平虛線：從 (0, YPi) 到 (XPi, YPi)
                    var hLine = SpeedCurvePlot.Plot.Add.Scatter(
                        new double[] { 0, xpValues[i] },
                        new double[] { ypValues[i], ypValues[i] });
                    hLine.LineWidth = 1.5f;
                    hLine.LinePattern = LinePattern.Dashed;
                    hLine.Color = refColor;
                    hLine.MarkerSize = 0;

                    // 垂直虛線：從 (XPi, 0) 到 (XPi, YPi)
                    var vLine = SpeedCurvePlot.Plot.Add.Scatter(
                        new double[] { xpValues[i], xpValues[i] },
                        new double[] { 0, ypValues[i] });
                    vLine.LineWidth = 1.5f;
                    vLine.LinePattern = LinePattern.Dashed;
                    vLine.Color = refColor;
                    vLine.MarkerSize = 0;
                }

                Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    SpeedCurvePlot.Refresh();
                    _isDrawing = false;
                }), System.Windows.Threading.DispatcherPriority.Background);
            }
            catch
            {
                _isDrawing = false;
            }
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

                    // Apply scale to delta (Inverse operation: Screen -> Canvas)
                    double deltaX = e.HorizontalChange / scaleX;
                    double deltaY = e.VerticalChange / scaleY;

                    // Use Width/Height if Actual is not reliable or during rapid resize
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

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (sender is TextBox textBox)
                {
                    // Move focus to trigger LostFocus and apply binding
                    textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    e.Handled = true;
                }
            }
        }

    }
}
