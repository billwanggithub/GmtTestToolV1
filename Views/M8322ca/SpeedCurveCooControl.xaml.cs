using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.ViewModels;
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

        public SpeedCurveCooControl()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            
            // Setup Plot
            SpeedCurvePlot.Plot.Axes.SetLimits(0, 105, 0, 105);
            SpeedCurvePlot.Plot.XLabel("XP(%)");
            SpeedCurvePlot.Plot.YLabel("YP(%)");
            SpeedCurvePlot.Plot.Title("Open Loop");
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
                DrawSpeedCurve(); // Initial draw
            }
        }

        private void DrawSpeedCurve()
        {
            if (_viewModel == null) return;

            SpeedCurvePlot.Plot.Clear();

            // Get Values (safely parsing strings or using NumericValue if available via helpers, 
            // but ViewModel properties like _m8322Xp1Setting are strings. 
            // Better to access the raw Fields directly if possible, or parse the formatted strings).
            
            // Accessing raw fields via ViewModel
            double xp1 = (_viewModel.Field0502?.Field?.NumericValue ?? 0) * 1.564;
            double xp2 = (_viewModel.Field0600?.Field?.NumericValue ?? 0) * 3.128 + 53.08;
            double yp1 = (_viewModel.Field0900?.Field?.NumericValue ?? 0) * 0.782; // RP1 as YP1? No, based on Plan YP1 is Field0900?? 
            // Wait, Plan says: Registers: Field0800(YP2), Field0900(RP1), Field0502(XP1), Field0600(XP2).
            // But typical curve is (XP1, YP1), (XP2, YP2). 
            // In COO mode: "Input duty 0%~xp1/xp1~xp2/xp2~100%"
            // Checking M8322CaViewModel.cs register definitions...
            // Field0700 is YP1(%). Field0800 is YP2(%).
            // In COO Layout Plan, I listed: YP2, RP1.  Where is YP1? 
            // Looking at the COO image... "YP2(%)" is visible. "RP1(%)" is visible. "YP1" is NOT visible in the column.
            // But the curve must use YP1? Or is RP1 used as YP1 in this mode?
            // "M8322SpeedCurvePage.xaml" (V0) binding showed: 
            // YP1 Visibility={Binding FanCurveModeVar... Hidden}. So YP1 is hidden in COO.
            // RP1 is Visible.
            // It seems for COO, the curve uses RP1 as the first Y point? Or maybe YP1 is fixed?
            // "RP1(%)" Tag="RP1(%)", Reg09[0]. 
            // Let's assume standard points: (XP1, RP1) and (XP2, YP2) for COO if YP1 is hidden.
            // Actually, Reg09 says "RP1". Reg07 is "YP1".
            // If YP1 is hidden in UI, it might imply RP1 is the functional parameter or YP1 is just not editable.
            // However, typical 3-point curve: (XP1, YP1), (XP2, YP2).
            // Let's look at the image again. "RP1(%)" is at the bottom of the column.
            // The graph shows a point at (XP1, RP1) ??
            // Let's use RP1 as the Y-coord for XP1 point for now, as YP1 is hidden.
            
            double effectiveYp1 = (_viewModel.Field0900?.Field?.NumericValue ?? 0) * 0.782; // RP1
            double effectiveYp2 = (_viewModel.Field0800?.Field?.NumericValue ?? 0) * 0.782 + 50.734; // YP2
            
            // Coordinates
            List<double> xs = new();
            List<double> ys = new();

            // P0
            xs.Add(0); ys.Add(0);

            // P1 (XP1, RP1)
            xs.Add(xp1); ys.Add(effectiveYp1);

            // P2 (XP2, YP2)
            xs.Add(xp2); ys.Add(effectiveYp2);

            // P3 (100, 100)
            xs.Add(100); ys.Add(100);

            // Plot Line
            var sp = SpeedCurvePlot.Plot.Add.Scatter(xs.ToArray(), ys.ToArray());
            sp.LineWidth = 2;
            sp.Color = System.Windows.Media.Colors.Green.ToScottColor();
            sp.MarkerSize = 5;

            SpeedCurvePlot.Refresh();
        }

        // ==========================================
        // Drag Logic
        // ==========================================
        private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel != null && _viewModel.IsUserMode) return; // Disable drag in User Mode

            DependencyObject source = (DependencyObject)e.OriginalSource;
            // Allow dragging only if not clicking inside a TextBox/ComboBox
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
    
    public static class ColorExtensions {
        public static ScottPlot.Color ToScottColor(this System.Windows.Media.Color color)
        {
            return new ScottPlot.Color(color.R, color.G, color.B, color.A);
        }
    }
}
