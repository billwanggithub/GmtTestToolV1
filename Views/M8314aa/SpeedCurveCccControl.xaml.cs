using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;
using GmtTestTool.Helpers;
using ScottPlot;
using GmtTestTool.Views.M8322ca;

namespace GmtTestTool.Views.M8314aa
{
    public partial class SpeedCurveCccControl : UserControl
    {
        private Point _dragStartPoint;
        private double _initialX;
        private double _initialY;
        private bool _isDragging;
        private M8314aaViewModel? _viewModel;
        private SpeedCurvePlotHelper? _cursorHelper;
        private bool _isInitialized;

        public SpeedCurveCccControl()
        {
            InitializeComponent();
            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;
            DataContextChanged += OnDataContextChanged;

            // Setup Plot
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 105, 0, 105);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");

            // Enable Right Y-Axis for RP(%)
            SpeedCurvePlot.Plot.Axes.Right.Label.Text = "RP(%)";
            SpeedCurvePlot.Plot.Axes.Right.IsVisible = true;
            SpeedCurvePlot.Plot.Axes.SetLimitsY(0, 105, SpeedCurvePlot.Plot.Axes.Right);

            SpeedCurvePlot.Plot.Title("Closed Loop (CCC)");

            // Init Cursor Helper
            _cursorHelper = new SpeedCurvePlotHelper(SpeedCurvePlot);

            _isInitialized = true;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is M8314aaViewModel vm)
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
            if (e.OldValue is M8314aaViewModel oldVm)
            {
                oldVm.RequestPlotUpdate -= DrawSpeedCurve;
            }
            if (e.NewValue is M8314aaViewModel newVm)
            {
                _viewModel = newVm;
                newVm.RequestPlotUpdate -= DrawSpeedCurve;
                newVm.RequestPlotUpdate += DrawSpeedCurve;
                _cursorHelper?.SetViewModel(newVm);

                if (this.IsLoaded)
                {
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

                // M8314AA CCC Formulas（階梯函數）
                double xp1 = (_viewModel.Field0303?.Field?.NumericValue ?? 0) * 1.564;
                double xp2 = (_viewModel.Field0402?.Field?.NumericValue ?? 0) * 3.128 + 53.08;

                double rp1 = (_viewModel.Field0700?.Field?.NumericValue ?? 0) * 0.782;
                double rp2 = (_viewModel.Field0800?.Field?.NumericValue ?? 0) * 0.782 + 50.734;
                double rp3 = (_viewModel.Field0600?.Field?.NumericValue ?? 0) * 1.564 + 51.516;

                // Start Logic
                bool isMinMode = (_viewModel.Field0406?.Field?.NumericValue ?? 0) == 1;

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

                List<double> xs = new();
                List<double> ys = new();

                // 1. Start Segment (to XP1, RP1)
                if (isMinMode)
                {
                    xs.Add(0); ys.Add(rp1);
                    xs.Add(xp1); ys.Add(rp1);
                }
                else
                {
                    xs.Add(0); ys.Add(0);
                    if (xp1ModeVal > 0)
                    {
                        xs.Add(xp1ModeVal); ys.Add(0);
                        xs.Add(xp1ModeVal); ys.Add(rp1);
                    }
                    xs.Add(xp1); ys.Add(rp1);
                }

                // 2. Vertical step: (xp1, rp1) → (xp1, rp2)
                xs.Add(xp1); ys.Add(rp2);

                // 3. Horizontal: (xp1, rp2) → (xp2, rp2)
                xs.Add(xp2); ys.Add(rp2);

                // 4. Vertical step: (xp2, rp2) → (xp2, rp3)
                xs.Add(xp2); ys.Add(rp3);

                // 5. Horizontal to end: (xp2, rp3) → (100, rp3)
                xs.Add(100); ys.Add(rp3);

                var sp = SpeedCurvePlot.Plot.Add.Scatter(xs.ToArray(), ys.ToArray());
                sp.LineWidth = 2;
                sp.Color = System.Windows.Media.Colors.Red.ToScottColor();
                sp.MarkerSize = 5;

                _cursorHelper?.RegisterSignal(sp);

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

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (sender is TextBox textBox)
                {
                    textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    e.Handled = true;
                }
            }
        }

    }
}
