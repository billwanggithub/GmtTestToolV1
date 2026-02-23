using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;
using GmtTestTool.Helpers;
using ScottPlot;

namespace GmtTestTool.Views.M8322ca
{
    public partial class SpeedCurveCcoControl : UserControl
    {
        private Point _dragStartPoint;
        private double _initialX;
        private double _initialY;
        private bool _isDragging;
        private M8322caViewModel? _viewModel;
        private SpeedCurvePlotHelper? _cursorHelper;
        private bool _isInitialized;

        public SpeedCurveCcoControl()
        {
            InitializeComponent();
            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;
            DataContextChanged += OnDataContextChanged;
            
            // Setup Plot
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 100, 0, 100);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");

            // Enable Right Y-Axis for RP(%)
            SpeedCurvePlot.Plot.Axes.Right.Label.Text = "RP(%)";
            SpeedCurvePlot.Plot.Axes.Right.IsVisible = true;
            SpeedCurvePlot.Plot.Axes.SetLimitsY(0, 100, SpeedCurvePlot.Plot.Axes.Right);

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

                // Standard Formulas
                double xp1 = (_viewModel.Field0502?.Field?.NumericValue ?? 0) * 1.564;
                double xp2 = (_viewModel.Field0600?.Field?.NumericValue ?? 0) * 3.128 + 53.08;

                double rp1 = (_viewModel.Field0900?.Field?.NumericValue ?? 0) * 0.782;
                double rp2 = (_viewModel.Field0A00?.Field?.NumericValue ?? 0) * 0.782 + 50.734;
                double yp2 = (_viewModel.Field0800?.Field?.NumericValue ?? 0) * 0.782 + 50.734;

                double yp1 = (_viewModel.Field0700?.Field?.NumericValue ?? 0) * 0.782;

                // 驗證 CCO 順序：YP2 >= RP2 >= YP1 >= RP1
                var violations = new List<string>();
                if (yp1 < rp1) violations.Add($"YP1({yp1:F1}) < RP1({rp1:F1})");
                if (rp2 < yp1) violations.Add($"RP2({rp2:F1}) < YP1({yp1:F1})");
                if (yp2 < rp2) violations.Add($"YP2({yp2:F1}) < RP2({rp2:F1})");

                // Start Logic
                bool isMinMode = (_viewModel.Field0604?.Field?.NumericValue ?? 0) == 1;

                double xp1ModeVal = 0;
                if (_viewModel.Field0806?.Field?.ItemList != null &&
                    _viewModel.Field0806.Field.NumericValue < _viewModel.Field0806.Field.ItemList.Count)
                {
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

                // XP 順序驗證（依模式而定）
                if (isMinMode)
                {
                    if (xp2 < xp1) violations.Add($"XP2({xp2:F1}) < XP1({xp1:F1})");
                }
                else
                {
                    if (xp1 < xp1ModeVal) violations.Add($"XP1({xp1:F1}) < XP1 Shutdown({xp1ModeVal:F1})");
                    if (xp2 < xp1) violations.Add($"XP2({xp2:F1}) < XP1({xp1:F1})");
                }

                if (violations.Count > 0)
                {
                    string rule = (string)Application.Current.FindResource("SpeedCurve_CcoOrderRule");
                    _viewModel.CcoSpeedCurveWarning = $"⚠ {rule}\n   {string.Join(", ", violations)}";
                }
                else
                {
                    _viewModel.CcoSpeedCurveWarning = null;
                }

                // Minimum 模式下隱藏 XP1 Shutdown mode(%)
                XP1_Shutdown_mode_Container.IsEnabled = !isMinMode;

                // Minimum 模式或 Shutdown 模式 xp1ModeVal=0 時隱藏停轉點
                bool hideStopPoint = isMinMode || (!isMinMode && xp1ModeVal == 0);
                RunStopPointPanel.Visibility = hideStopPoint ? Visibility.Collapsed : Visibility.Visible;

                // Shutdown 模式 xp1ModeVal=0 且 XP1=0 時隱藏 Open loop -> Close(%)
                bool hideOpen2Close = !isMinMode && xp1ModeVal == 0 && xp1 == 0;
                Open2ClosePointPanel.Visibility = hideOpen2Close ? Visibility.Collapsed : Visibility.Visible;

                // === Close Loop 段（實線）：Start → (XP1, RP1) → (XP2, RP2) ===
                List<double> clXs = new();
                List<double> clYs = new();

                if (isMinMode)
                {
                    clXs.Add(0); clYs.Add(rp1);
                    clXs.Add(xp1); clYs.Add(rp1);
                }
                else
                {
                    clXs.Add(0); clYs.Add(0);
                    if (xp1ModeVal > 0)
                    {
                        clXs.Add(xp1ModeVal); clYs.Add(0);
                    }
                    clXs.Add(xp1ModeVal); clYs.Add(rp1);
                    clXs.Add(xp1); clYs.Add(rp1);
                }
                clXs.Add(xp2); clYs.Add(rp2);

                var closedLoop = SpeedCurvePlot.Plot.Add.Scatter(clXs.ToArray(), clYs.ToArray());
                closedLoop.LineWidth = 2;
                closedLoop.LinePattern = LinePattern.Solid;
                closedLoop.Color = System.Windows.Media.Colors.Green.ToScottColor();
                closedLoop.MarkerSize = 5;
                _cursorHelper?.RegisterSignal(closedLoop);

                // === Close→Open 跳躍虛線：(XP2, RP2) → (XP2, YP2) ===
                var jump = SpeedCurvePlot.Plot.Add.Scatter(
                    new double[] { xp2, xp2 },
                    new double[] { rp2, yp2 });
                jump.LineWidth = 2;
                jump.LinePattern = LinePattern.Dashed;
                jump.Color = System.Windows.Media.Colors.Green.ToScottColor();
                jump.MarkerSize = 0;

                // === Open Loop 段（虛線）：(XP2, YP2) → (100, 100) ===
                var openLoop = SpeedCurvePlot.Plot.Add.Scatter(
                    new double[] { xp2, 100 },
                    new double[] { yp2, 100 });
                openLoop.LineWidth = 2;
                openLoop.LinePattern = LinePattern.Dashed;
                openLoop.Color = System.Windows.Media.Colors.Green.ToScottColor();
                openLoop.MarkerSize = 5;
                // 繪製控制點參考線
                var refColor = System.Windows.Media.Colors.DeepSkyBlue.ToScottColor();

                // XP1 垂直參考線
                var vXp1 = SpeedCurvePlot.Plot.Add.Scatter(
                    new double[] { xp1, xp1 },
                    new double[] { 0, rp1 });
                vXp1.LineWidth = 1.5f;
                vXp1.LinePattern = LinePattern.Dashed;
                vXp1.Color = refColor;
                vXp1.MarkerSize = 0;

                // XP2 垂直參考線
                var vXp2 = SpeedCurvePlot.Plot.Add.Scatter(
                    new double[] { xp2, xp2 },
                    new double[] { 0, rp2 });
                vXp2.LineWidth = 1.5f;
                vXp2.LinePattern = LinePattern.Dashed;
                vXp2.Color = refColor;
                vXp2.MarkerSize = 0;

                // RP1 水平參考線（全寬）
                var hRp1 = SpeedCurvePlot.Plot.Add.Scatter(
                    new double[] { 0, 100 },
                    new double[] { rp1, rp1 });
                hRp1.LineWidth = 1.5f;
                hRp1.LinePattern = LinePattern.Dashed;
                hRp1.Color = refColor;
                hRp1.MarkerSize = 0;

                // RP2 水平參考線（全寬）
                var hRp2 = SpeedCurvePlot.Plot.Add.Scatter(
                    new double[] { 0, 100 },
                    new double[] { rp2, rp2 });
                hRp2.LineWidth = 1.5f;
                hRp2.LinePattern = LinePattern.Dashed;
                hRp2.Color = refColor;
                hRp2.MarkerSize = 0;

                // Close Loop 實線覆蓋層：繪製在所有參考線之上，避免被虛線覆蓋
                if (!isMinMode)
                {
                    // 垂直跳躍：(xp1ModeVal, 0) → (xp1ModeVal, rp1)
                    var jumpLine = SpeedCurvePlot.Plot.Add.Scatter(
                        new double[] { xp1ModeVal, xp1ModeVal },
                        new double[] { 0, rp1 });
                    jumpLine.LineWidth = 2;
                    jumpLine.LinePattern = LinePattern.Solid;
                    jumpLine.Color = System.Windows.Media.Colors.Green.ToScottColor();
                    jumpLine.MarkerSize = 0;

                    // 水平段：(xp1ModeVal, rp1) → (xp1, rp1)
                    var hJumpLine = SpeedCurvePlot.Plot.Add.Scatter(
                        new double[] { xp1ModeVal, xp1 },
                        new double[] { rp1, rp1 });
                    hJumpLine.LineWidth = 2;
                    hJumpLine.LinePattern = LinePattern.Solid;
                    hJumpLine.Color = System.Windows.Media.Colors.Green.ToScottColor();
                    hJumpLine.MarkerSize = 0;
                }

                // Close Loop (xp1, rp1) → (xp2, rp2) 對角段覆蓋：避免被 XP1 垂直參考線覆蓋
                {
                    var diagLine = SpeedCurvePlot.Plot.Add.Scatter(
                        new double[] { xp1, xp2 },
                        new double[] { rp1, rp2 });
                    diagLine.LineWidth = 2;
                    diagLine.LinePattern = LinePattern.Solid;
                    diagLine.Color = System.Windows.Media.Colors.Green.ToScottColor();
                    diagLine.MarkerSize = 0;
                }

                // Open↔Close 轉換點垂直跳躍（實線）：(xp2, rp2) → (xp2, yp2)，避免被參考虛線覆蓋
                if (Math.Abs(rp2 - yp2) > 0.01)
                {
                    var transitionLine = SpeedCurvePlot.Plot.Add.Scatter(
                        new double[] { xp2, xp2 },
                        new double[] { rp2, yp2 });
                    transitionLine.LineWidth = 2;
                    transitionLine.LinePattern = LinePattern.Solid;
                    transitionLine.Color = System.Windows.Media.Colors.Green.ToScottColor();
                    transitionLine.MarkerSize = 0;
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
