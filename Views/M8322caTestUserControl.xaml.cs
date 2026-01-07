using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GmtTestTool.ViewModels;
using ScottPlot;

namespace GmtTestTool.Views
{
    /// <summary>
    /// Interaction logic for M8322caTestUserControl.xaml
    /// </summary>
    public partial class M8322caTestUserControl : UserControl
    {
        public M8322caTestUserControl()
        {
            InitializeComponent();
            this.DataContextChanged += M8322caTestUserControl_DataContextChanged;
            InitializePlot();
        }

        private void M8322caTestUserControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is M8322caViewModel vm)
            {
                vm.RequestPlotUpdate = UpdatePlot;
                UpdatePlot();
            }
        }

        private void InitializePlot()
        {
            var plot = SpeedCurvePlot.Plot;
            plot.Title("Speed Curve Preview");
            plot.XLabel("Input Duty (%)");
            plot.YLabel("Output Duty / RPM (%)");
            
            // Set axis limits 0-100
            plot.Axes.SetLimits(0, 100, 0, 100);
            
            SpeedCurvePlot.Refresh();
        }

        private void UpdatePlot()
        {
            if (DataContext is not M8322caViewModel vm) return;

            try
            {
                // Parse percentages to doubles
                double xp1 = ParsePercent(vm.M8322Xp1Setting);
                double xp2 = ParsePercent(vm.M8322Xp2Setting);
                double yp1 = ParsePercent(vm.M8322Yp1Setting);
                double yp2 = ParsePercent(vm.M8322Yp2Setting);
                double rp1 = ParsePercent(vm.M8322Rpm1Setting); 
                double rp2 = ParsePercent(vm.M8322Rpm2Setting);

                var plot = SpeedCurvePlot.Plot;
                plot.Clear();

                // Detect OOO mode (mode == 2)
                bool isOOO = vm.Field0500?.Field?.NumericValue == 2;

                double[] xs, ys;
                if (isOOO)
                {
                    // OOO mode: XP3(RP1) is an input point, YP3(RP2) is an output point
                    xs = new double[] { 0, xp1, xp2, rp1, 100 };
                    ys = new double[] { 0, yp1, yp2, rp2, rp2 };
                }
                else
                {
                    // Standard mode
                    xs = new double[] { 0, xp1, xp2, 100 };
                    ys = new double[] { 0, yp1, yp2, rp1 > 0 ? rp1 : 100 };
                }

                var line = plot.Add.ScatterLine(xs, ys);
                line.LineWidth = 2;
                line.Color = ScottPlot.Colors.RoyalBlue;

                // Add markers and labels
                for (int i = 0; i < xs.Length; i++)
                {
                    var marker = plot.Add.Marker(xs[i], ys[i]);
                    marker.Shape = MarkerShape.FilledCircle;
                    marker.Size = 8;
                    marker.Color = ScottPlot.Colors.Crimson;

                    // Add text annotations for key internal points
                    if (i > 0 && i < xs.Length - 1)
                    {
                        var txt = plot.Add.Text($"{xs[i]:F1},{ys[i]:F1}", xs[i], ys[i]);
                        txt.LabelFontSize = 10;
                        txt.LabelFontColor = ScottPlot.Colors.DarkSlateGray;
                        txt.Alignment = Alignment.LowerCenter;
                        txt.LabelBold = true;
                    }
                }

                plot.Axes.SetLimits(0, 100, 0, 100);
                SpeedCurvePlot.Refresh();
            }
            catch { }
        }

        private double ParsePercent(string? text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            string clean = text.Replace("%", "").Trim();
            if (double.TryParse(clean, out double val)) return val;
            return 0;
        }
    }
}
