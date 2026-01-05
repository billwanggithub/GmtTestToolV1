using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using ScottPlot;
using ScottPlot.Plottables;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class PlotViewModel : ObservableObject, IDisposable
    {
        private readonly SemaphoreSlim _plotLock = new(1, 1);
        private ScottPlot.Plot? _plot;
        private Action? _refreshAction;

        [ObservableProperty]
        private bool _isLeftYAxisAutoEnabled = true;

        [ObservableProperty]
        private double _leftYAxisMax = 1.2;

        [ObservableProperty]
        private double _leftYAxisMin = -1.2;

        [ObservableProperty]
        private bool _isRightYAxisAutoEnabled = true;

        [ObservableProperty]
        private double _rightYAxisMax = 1.2;

        [ObservableProperty]
        private double _rightYAxisMin = -1.2;

        [ObservableProperty]
        private bool _isLegendVisible = false;

        [ObservableProperty]
        private bool _isGridVisible = true;

        [ObservableProperty]
        private bool _isOutlineVisible = true;

        [ObservableProperty]
        private bool _areMarkersVisible = true;

        [ObservableProperty]
        private bool _areCrosshairsVisible = true;

        [ObservableProperty]
        private bool _isLiveRefreshEnabled = true;

        [ObservableProperty]
        private int _maxDisplayPoints = 10000;

        [ObservableProperty]
        private int _currentDisplayPoints;

        // Customization
        [ObservableProperty]
        private string _gridColorHex = "#E0E0E0"; 

        [ObservableProperty]
        private string _outlineColorHex = "#000000";

        [ObservableProperty]
        private string _backgroundColorHex = "#FFFFFF";

        [ObservableProperty]
        private double _cursorSize = 10;

        // Axis Labels
        [ObservableProperty]
        private string _xAxisLabel = "Time (s)";

        [ObservableProperty]
        private string _yAxisLabel = "Amplitude";

        [ObservableProperty]
        private string _yAxisRightLabel = "";

        // Cursor Properties
        [ObservableProperty]
        private double _cursor1X;
        [ObservableProperty]
        private double _cursor1Y;
        [ObservableProperty]
        private double _cursor2X;
        [ObservableProperty]
        private double _cursor2Y;
        
        [ObservableProperty]
        private double _cursorDeltaX;
        [ObservableProperty]
        private double _cursorDeltaY;

        [ObservableProperty]
        private PlotSignal? _selectedSignal;

        public ObservableCollection<PlotSignal> Signals { get; } = new();

        // ScottPlot Plottables
        private Crosshair? _cursor1;
        private Crosshair? _cursor2;
        private Marker? _marker1;
        private Marker? _marker2;

        public PlotViewModel()
        {
        }

        public void Initialize(ScottPlot.Plot plot, Action refreshAction)
        {
            _plot = plot;
            _refreshAction = refreshAction;

            SetupPlot();
        }

        private void SetupPlot()
        {
            if (_plot == null) return;

            // Setup Cursors
            _cursor1 = _plot.Add.Crosshair(0, 0);
            _cursor2 = _plot.Add.Crosshair(0, 0);
            
            // Setup Markers
            _marker1 = _plot.Add.Marker(0, 0);
            _marker2 = _plot.Add.Marker(0, 0);
            
            _marker1.Color = Colors.Cyan;
            _marker2.Color = Colors.Magenta;
            _marker1.Size = (float)CursorSize;
            _marker2.Size = (float)CursorSize;

            _cursor1.LineColor = Colors.Cyan.WithOpacity(0.5);
            _cursor2.LineColor = Colors.Magenta.WithOpacity(0.5);

            UpdateCursorVisibility();
            
            // Style
            UpdateBackground();
            UpdateGrid();
            UpdateOutline();
            UpdateAxisLabels();
            UpdateAxisLimits();
            
            _plot.Axes.Color(Colors.Black);
        }

        partial void OnGridColorHexChanged(string value) => UpdateGrid();
        partial void OnOutlineColorHexChanged(string value) => UpdateOutline();
        partial void OnBackgroundColorHexChanged(string value) => UpdateBackground();
        partial void OnXAxisLabelChanged(string value) => UpdateAxisLabels();
        partial void OnYAxisLabelChanged(string value) => UpdateAxisLabels();
        partial void OnYAxisRightLabelChanged(string value) => UpdateAxisLabels();
        
        partial void OnCursorSizeChanged(double value)
        {
            if (_marker1 != null) _marker1.Size = (float)value;
            if (_marker2 != null) _marker2.Size = (float)value;
            RequestRefresh();
        }

        private void UpdateGrid()
        {
            if (_plot == null) return;
            try
            {
                var color = Color.FromHex(GridColorHex);
                _plot.Grid.MajorLineColor = color;
                _plot.Grid.IsVisible = IsGridVisible;
                if (IsGridVisible)
                {
                    _plot.Grid.MajorLineWidth = 1;
                }
                RequestRefresh();
            }
            catch { }
        }

        private void UpdateOutline()
        {
            if (_plot == null) return;
            try
            {
                var color = Color.FromHex(OutlineColorHex);
                _plot.Axes.Left.FrameLineStyle.IsVisible = IsOutlineVisible;
                _plot.Axes.Left.FrameLineStyle.Color = color;
                _plot.Axes.Right.FrameLineStyle.IsVisible = IsOutlineVisible;
                _plot.Axes.Right.FrameLineStyle.Color = color;
                _plot.Axes.Bottom.FrameLineStyle.IsVisible = IsOutlineVisible;
                _plot.Axes.Bottom.FrameLineStyle.Color = color;
                _plot.Axes.Top.FrameLineStyle.IsVisible = IsOutlineVisible;
                _plot.Axes.Top.FrameLineStyle.Color = color;
                RequestRefresh();
            }
            catch { }
        }

        private void UpdateBackground()
        {
            if (_plot == null) return;
            try
            {
                var color = Color.FromHex(BackgroundColorHex);
                _plot.FigureBackground.Color = color;
                _plot.DataBackground.Color = color;
                RequestRefresh();
            }
            catch { }
        }

        private void UpdateAxisLabels()
        {
            if (_plot == null) return;
            _plot.Axes.Bottom.Label.Text = XAxisLabel;
            _plot.Axes.Left.Label.Text = YAxisLabel;
            _plot.Axes.Right.Label.Text = YAxisRightLabel;
            RequestRefresh();
        }

        public void AddSignal(string name, bool useRightAxis, string? logFilePath = null)
        {
            if (_plot == null) return;

            var color = Colors.Category10[Signals.Count % 10]; 

            var signal = new PlotSignal(name, color, useRightAxis, logFilePath);
            
            signal.PropertyChanged += OnSignalChanged;

            // Use Scatter for Line + Markers
            var scatter = _plot.Add.Scatter(signal.ScatterData);
            
            // Initial Sync
            scatter.Color = color;
            scatter.LegendText = name;
            
            // Configure Line
            scatter.LineStyle.IsVisible = true;
            scatter.LineWidth = signal.LineWidth;
            
            // Configure Markers
            scatter.MarkerStyle.Size = signal.MarkerSize;
            scatter.MarkerStyle.Shape = signal.IsMarkerVisible ? MarkerShape.FilledCircle : MarkerShape.None;
            scatter.MarkerStyle.FillColor = signal.MarkerColor;
            scatter.MarkerStyle.LineColor = signal.MarkerColor;
            
            if (useRightAxis) scatter.Axes.YAxis = _plot.Axes.Right;
            
            signal.Scatter = scatter;
            signal.Logger = null; // Unused

            Signals.Add(signal);
            
            if (SelectedSignal == null)
            {
                SelectedSignal = signal;
            }
            
            UpdateLegend();
            RequestRefresh();
        }

        private void OnSignalChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
             if (e.PropertyName == nameof(PlotSignal.UseRightAxis))
             {
                 var signal = sender as PlotSignal;
                 if (signal != null && signal.Scatter != null && _plot != null)
                 {
                     signal.Scatter.Axes.YAxis = signal.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
                 }
             }
             RequestRefresh();
        }

        [RelayCommand]
        public void DeleteSignal(PlotSignal signal)
        {
            if (signal == null || _plot == null) return;

            if (Signals.Contains(signal))
            {
                signal.PropertyChanged -= OnSignalChanged;
                if (signal.Scatter != null) _plot.Remove(signal.Scatter);
                Signals.Remove(signal);
                RequestRefresh();
            }
        }

        [RelayCommand]
        public void ClearAllData()
        {
            foreach (var signal in Signals)
            {
                signal.ScatterData.Clear();
            }
            CurrentDisplayPoints = 0;
            RequestRefresh();
        }

        [RelayCommand]
        public void ResetZoom()
        {
            if (_plot == null) return;
            _plot.Axes.AutoScale();
            RequestRefresh();
        }

        public void AddDataPoint(string signalName, double x, double y)
        {
            if (!IsLiveRefreshEnabled) return;

            var signal = Signals.FirstOrDefault(s => s.Name == signalName);
            if (signal != null)
            {
                // FIFO Logic
                if (signal.ScatterData.Count >= MaxDisplayPoints)
                {
                    signal.ScatterData.RemoveAt(0);
                }

                signal.ScatterData.Add(new Coordinates(x, y));

                if (!string.IsNullOrEmpty(signal.LogFilePath))
                {
                    Task.Run(() => LogDataToFile(signal.LogFilePath, x, y));
                }
            }

            UpdateTotalPointCount();

            if (_plot != null)
            {
                // Always call AutoScale first to handle X-axis and potentially both Y-axes
                _plot.Axes.AutoScale();

                // If any axis is NOT auto, override its limits
                if (!IsLeftYAxisAutoEnabled)
                {
                    _plot.Axes.SetLimitsY(LeftYAxisMin, LeftYAxisMax, _plot.Axes.Left);
                }

                if (!IsRightYAxisAutoEnabled)
                {
                    _plot.Axes.SetLimitsY(RightYAxisMin, RightYAxisMax, _plot.Axes.Right);
                }
            }
            
            RequestRefresh();
        }

        private async Task LogDataToFile(string path, double x, double y)
        {
            try
            {
                using (var sw = new StreamWriter(path, true, Encoding.UTF8))
                {
                    await sw.WriteLineAsync($"{x},{y}");
                }
            }
            catch { }
        }

        private void UpdateTotalPointCount()
        {
            int sum = 0;
            foreach(var s in Signals)
            {
                sum += s.ScatterData.Count;
            }
            CurrentDisplayPoints = sum;
        }

        private void RequestRefresh()
        {
            _refreshAction?.Invoke();
        }

        partial void OnIsLegendVisibleChanged(bool value)
        {
            UpdateLegend();
            RequestRefresh();
        }

        private void UpdateLegend()
        {
            if (_plot == null) return;
            if (IsLegendVisible)
                _plot.ShowLegend();
            else
                _plot.HideLegend();
        }

        partial void OnIsGridVisibleChanged(bool value)
        {
            UpdateGrid();
        }

        partial void OnAreMarkersVisibleChanged(bool value)
        {
            UpdateCursorVisibility();
            RequestRefresh();
        }

        partial void OnAreCrosshairsVisibleChanged(bool value)
        {
             if (_plot != null)
             {
                UpdateCursorVisibility(); 
                RequestRefresh();
             }
        }

        private void UpdateCursorVisibility()
        {
            if (_cursor1 == null || _cursor2 == null || _marker1 == null || _marker2 == null) return;

            _marker1.IsVisible = AreMarkersVisible;
            _marker2.IsVisible = AreMarkersVisible;

            _cursor1.IsVisible = AreCrosshairsVisible;
            _cursor2.IsVisible = AreCrosshairsVisible;
        }

        partial void OnLeftYAxisMaxChanged(double value) => UpdateAxisLimits();
        partial void OnLeftYAxisMinChanged(double value) => UpdateAxisLimits();
        partial void OnIsLeftYAxisAutoEnabledChanged(bool value) => UpdateAxisLimits();
        partial void OnRightYAxisMaxChanged(double value) => UpdateAxisLimits();
        partial void OnRightYAxisMinChanged(double value) => UpdateAxisLimits();
        partial void OnIsRightYAxisAutoEnabledChanged(bool value) => UpdateAxisLimits();

        private void UpdateAxisLimits()
        {
            if (_plot == null) return;

            // Always call AutoScale first to handle X-axis and potentially both Y-axes
            _plot.Axes.AutoScale();

            // Override with manual limits where applicable
            if (!IsLeftYAxisAutoEnabled)
                _plot.Axes.SetLimitsY(LeftYAxisMin, LeftYAxisMax, _plot.Axes.Left);

            if (!IsRightYAxisAutoEnabled)
                _plot.Axes.SetLimitsY(RightYAxisMin, RightYAxisMax, _plot.Axes.Right);

            RequestRefresh();
        }

        public void UpdateCursor1(double x, double y)
        {
            var snapped = GetNearestPoint(x, y);
            Cursor1X = snapped.X;
            Cursor1Y = snapped.Y;
            if (_cursor1 != null) _cursor1.Position = snapped;
            if (_marker1 != null) 
            {
                _marker1.X = snapped.X;
                _marker1.Y = snapped.Y;
            }
            UpdateDeltas();
        }

        public void UpdateCursor2(double x, double y)
        {
            var snapped = GetNearestPoint(x, y);
            Cursor2X = snapped.X;
            Cursor2Y = snapped.Y;
            if (_cursor2 != null) _cursor2.Position = snapped;
            if (_marker2 != null)
            {
                _marker2.X = snapped.X;
                _marker2.Y = snapped.Y;
            }
            UpdateDeltas();
        }

        private Coordinates GetNearestPoint(double targetX, double targetY)
        {
            if (SelectedSignal == null || SelectedSignal.ScatterData.Count == 0 || !SelectedSignal.IsVisible)
            {
                 return new Coordinates(targetX, targetY);
            }

            Coordinates nearest = new Coordinates(targetX, targetY);
            double minDistSq = double.MaxValue;

            // Use cached list
            var data = SelectedSignal.ScatterData;
            
            for (int i = 0; i < data.Count; i++)
            {
                var pt = data[i];
                double dx = pt.X - targetX;
                double dy = pt.Y - targetY;
                double dSq = dx*dx + dy*dy;
                
                if (dSq < minDistSq)
                {
                    minDistSq = dSq;
                    nearest = pt;
                }
            }
            return nearest;
        }

        private void UpdateDeltas()
        {
            CursorDeltaX = Math.Abs(Cursor2X - Cursor1X);
            CursorDeltaY = Math.Abs(Cursor2Y - Cursor1Y);
        }
        
        [RelayCommand]
        public void ExportCsv(string filePath)
        {
             var sb = new StringBuilder();
             sb.AppendLine("Signal,X,Y");
             foreach(var sig in Signals)
             {
                 var data = sig.ScatterData;
                 foreach(var point in data)
                 {
                     sb.AppendLine($"{sig.Name},{point.X},{point.Y}");
                 }
             }
             File.WriteAllText(filePath, sb.ToString());
        }

        [RelayCommand]
        public void ExportPlotImage(string filePath)
        {
            if (_plot == null) return;
            _plot.Save(filePath, 800, 600);
        }

        public void Dispose()
        {
        }
    }
}