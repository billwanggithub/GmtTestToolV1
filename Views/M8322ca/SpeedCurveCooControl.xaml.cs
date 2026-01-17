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

        private bool _isInitialized;

        public SpeedCurveCooControl()
        {
            InitializeComponent();
            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;
            DataContextChanged += OnDataContextChanged;
            
            // Setup Plot (Static settings don't need refresh)
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 105, 0, 105);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");
            
            // Enable Right Y-Axis for RP(%)
            SpeedCurvePlot.Plot.Axes.Right.Label.Text = "RP(%)";
            SpeedCurvePlot.Plot.Axes.Right.IsVisible = true;
            
            SpeedCurvePlot.Plot.Title("Open Loop");
            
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
                
                // Use a slight delay for the first draw to ensure visual tree is ready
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
            if (this.Visibility != Visibility.Visible) return; // 僅在可見時繪圖, 避免背景重複計算
            if (_isDrawing) return; // Prevent re-entry

            try
            {
                _isDrawing = true;
                SpeedCurvePlot.Plot.Clear();

                // ... calculations ...
                double xp1 = (_viewModel.Field0502?.Field?.NumericValue ?? 0) * 1.564;
                double xp2 = (_viewModel.Field0600?.Field?.NumericValue ?? 0) * 3.128 + 53.08;
                double rp1 = (_viewModel.Field0900?.Field?.NumericValue ?? 0) * 0.782;
                double yp1 = (_viewModel.Field0700?.Field?.NumericValue ?? 0) * 0.782; 
                double yp2 = (_viewModel.Field0800?.Field?.NumericValue ?? 0) * 0.782 + 50.734;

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
                double startPoint = xp1ModeVal + 1.2;
                if (startPoint > xp1) startPoint = xp1;

                List<double> xs = new();
                List<double> ys = new();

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
                xs.Add(xp1); ys.Add(yp1);
                xs.Add(xp2); ys.Add(yp2);
                xs.Add(100); ys.Add(100);

                var sp = SpeedCurvePlot.Plot.Add.Scatter(xs.ToArray(), ys.ToArray());
                sp.LineWidth = 2;
                sp.Color = System.Windows.Media.Colors.Green.ToScottColor();
                sp.MarkerSize = 5;

                _cursorHelper?.RegisterSignal(sp);

                // Use Background priority to ensure it doesn't block UI interactions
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

        public string ExportLayout()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<!-- GmtTestTool Layout Export -->");
            sb.AppendLine("<Viewbox xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"");
            sb.AppendLine("         xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"");
            sb.AppendFormat("         Stretch=\"{0}\">\n", MainViewbox.Stretch);
            sb.AppendFormat("    <ListBox x:Name=\"CanvasListBox\" Width=\"{0}\" Height=\"{1}\" Background=\"#F8F8F8\" BorderThickness=\"0\">\n", CanvasListBox.Width, CanvasListBox.Height);

            foreach (var item in CanvasListBox.Items)
            {
                if (item is ListBoxItem lbi && !string.IsNullOrEmpty(lbi.Name))
                {
                    double left = Canvas.GetLeft(lbi);
                    double top = Canvas.GetTop(lbi);
                    double width = lbi.ActualWidth;
                    double height = lbi.ActualHeight;

                    if (width <= 0) width = lbi.Width;
                    if (height <= 0) height = lbi.Height;

                    string comment = GetItemDescription(lbi);
                    sb.AppendFormat("            <ListBoxItem x:Name=\"{0}\" Canvas.Left=\"{1:F1}\" Canvas.Top=\"{2:F1}\" Width=\"{3:F1}\" Height=\"{4:F1}\" /> {5}\n",
                        lbi.Name, left, top, width, height, string.IsNullOrEmpty(comment) ? "" : "<!-- " + comment + " -->");
                }
            }

            sb.AppendLine("        </ListBox>");
            sb.AppendLine("</Viewbox>");

            return sb.ToString();
        }

        private string GetItemDescription(ListBoxItem lbi)
        {
            if (lbi.Name == "SpeedCurvePlot_Container") return "Content: WpfPlot";
            if (lbi.Name == "border_Container") return "Content: Border";
            
            if (lbi.Content is RegisterItemViewModel rivm && rivm.Type == RegisterItemViewModel.ItemType.Field && rivm.Field != null)
            {
                uint regAddr = (rivm.Register?.ParentPeripheral?.BaseAddress ?? 0) + (rivm.Register?.AddressOffset ?? 0);
                return $"Field: {rivm.Field.Name} (Addr: [{regAddr:X2}:{rivm.Field.BitOffset:X2}])";
            }
            return "";
        }

        public void ImportLayout(string xaml)
        {
            try
            {
                var matches = System.Text.RegularExpressions.Regex.Matches(xaml, @"<ListBoxItem\s+x:Name=""([^""]+)""\s+Canvas\.Left=""([^""]+)""\s+Canvas\.Top=""([^""]+)""\s+Width=""([^""]+)""\s+Height=""([^""]+)""");

                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    string name = match.Groups[1].Value;
                    if (double.TryParse(match.Groups[2].Value, out double left) &&
                        double.TryParse(match.Groups[3].Value, out double top) &&
                        double.TryParse(match.Groups[4].Value, out double width) &&
                        double.TryParse(match.Groups[5].Value, out double height))
                    {
                        var element = this.FindName(name) as ListBoxItem;
                        if (element != null)
                        {
                            Canvas.SetLeft(element, left);
                            Canvas.SetTop(element, top);
                            element.Width = width;
                            element.Height = height;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Import Layout Error: " + ex.Message);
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
