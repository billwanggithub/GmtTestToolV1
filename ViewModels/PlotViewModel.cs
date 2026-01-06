using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Interfaces;
using ScottPlot;
using ScottPlot.Plottables;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class PlotViewModel : ObservableObject, IDisposable, IRecipient<PlotMessage>
    {
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _plotLock = new(1, 1);
        private readonly IDecimationService _decimationService;
        private ScottPlot.Plot? _plot;
        private Action? _refreshAction;
        private System.Windows.Threading.DispatcherTimer? _renderTimer;
        private bool _needsRefresh = false;
        private bool _needsAutoScale = false;

        // Thread-safe buffers for incoming data to avoid Dispatcher congestion
        private readonly ConcurrentQueue<AddDataPointPayload> _dataBuffer = new();
        private readonly ConcurrentQueue<UpdateSignalDataPayload> _batchUpdateBuffer = new();

        [ObservableProperty]
        private bool _isDecimationEnabled = false;

        partial void OnIsDecimationEnabledChanged(bool value)
        {
            _needsRefresh = true;
            _needsAutoScale = true;
            _logger.Information($"數據抽取 (Decimation) 已{(value ? "開啟" : "關閉")}");
        }

        [ObservableProperty]
        private bool _isAutoYAxisEnabled = true;

        [ObservableProperty]
        private double _leftYAxisMax = 1.2;

        [ObservableProperty]
        private double _leftYAxisMin = -1.2;

        [ObservableProperty]
        private double _rightYAxisMax = 1.2;

        [ObservableProperty]
        private double _rightYAxisMin = -1.2;

        [ObservableProperty]
        private bool _isLegendVisible = true;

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

        partial void OnMaxDisplayPointsChanged(int value)
        {
            // Immediately prune all signals when the limit is changed
            foreach (var signal in Signals)
            {
                while (signal.RawData.Count > value && signal.RawData.Count > 0)
                {
                    signal.RawData.RemoveAt(0);
                }
            }
            UpdateTotalPointCount();
            _needsRefresh = true;
            _needsAutoScale = true;
        }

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
        private string _crosshairColorHex = "#000000";

        [ObservableProperty]
        private double _crosshairLineWidth = 1.0;

        [ObservableProperty]
        private double _cursorSize = 10;

        // Axis Labels
        [ObservableProperty]
        private string _xAxisLabel = "Time (s)";

        [ObservableProperty]
        private string _yAxisLabel = "Amplitude";

        [ObservableProperty]
        private string _yAxisRightLabel = "";

        [ObservableProperty]
        private PlotSignal? _selectedSignal;

        partial void OnSelectedSignalChanged(PlotSignal? oldValue, PlotSignal? newValue)
        {
            // Save cursors to old signal
            if (oldValue != null)
            {
                oldValue.LineWidth = 1.5f;
            }

            // Restore and SNAP cursors from new signal
            if (newValue != null)
            {
                newValue.LineWidth = 3.0f;
                
                // Sync UI Objects Axes
                if (_plot != null)
                {
                    var yAxis = newValue.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
                }
            }
            
            UpdateAxisColors();
        }

        [RelayCommand]
        public void SelectSignal(PlotSignal? signal)
        {
            if (signal != null)
            {
                SelectedSignal = signal;
                _logger.Information($"手動選取訊號: {signal.Name}");
                _needsRefresh = true;
            }
        }

        public PlotSignal? GetNearestSignal(Pixel mousePixel)
        {
            if (_plot == null) return null;

            PlotSignal? nearestSignal = null;
            double minPixelDist = double.MaxValue;
            const double MaxVerticalDist = 40; // 垂直感應範圍 (像素)

            foreach (var signal in Signals)
            {
                if (!signal.IsVisible || signal.Scatter == null || signal.DisplayData.Count < 2) continue;

                var xAxis = signal.Scatter.Axes.XAxis;
                var yAxis = signal.Scatter.Axes.YAxis;

                Coordinates mouseCoords = _plot.GetCoordinates(mousePixel, xAxis, yAxis);

                // 尋找圍繞滑鼠 X 座標的兩個鄰近點
                Coordinates p1 = default;
                Coordinates p2 = default;
                bool foundSegment = false;

                for (int i = 0; i < signal.DisplayData.Count - 1; i++)
                {
                    var ptA = signal.DisplayData[i];
                    var ptB = signal.DisplayData[i + 1];

                    if ((ptA.X <= mouseCoords.X && ptB.X >= mouseCoords.X) || 
                        (ptB.X <= mouseCoords.X && ptA.X >= mouseCoords.X))
                    {
                        p1 = ptA;
                        p2 = ptB;
                        foundSegment = true;
                        break;
                    }
                }

                if (!foundSegment) continue;

                // 線性插值計算目標 Y
                double dx = p2.X - p1.X;
                double targetY;
                if (Math.Abs(dx) < 1e-9) targetY = p1.Y;
                else targetY = p1.Y + (p2.Y - p1.Y) * (mouseCoords.X - p1.X) / dx;

                // 將插值後的「線上點」轉回像素，計算垂直像素距離
                Pixel linePixel = _plot.GetPixel(new Coordinates(mouseCoords.X, targetY), xAxis, yAxis);
                double pixelDy = Math.Abs(mousePixel.Y - linePixel.Y);

                if (pixelDy <= MaxVerticalDist)
                {
                    if (pixelDy < minPixelDist)
                    {
                        minPixelDist = pixelDy;
                        nearestSignal = signal;
                    }
                }
            }

            return nearestSignal;
        }

        public ObservableCollection<PlotSignal> Signals { get; } = new();

        // ScottPlot Plottables

        public PlotViewModel(IDecimationService decimationService, ILogger logger)
        {
            _decimationService = decimationService;
            _logger = logger;
            // Register early to avoid losing API messages during startup
            WeakReferenceMessenger.Default.Register<PlotMessage>(this);
        }

        public void Initialize(ScottPlot.Plot plot, Action refreshAction)
        {
            _plot = plot;
            _refreshAction = refreshAction;

            SetupPlot();

            // Re-sync any signals that were added before Initialize
            foreach (var signal in Signals)
            {
                SyncSignalToPlot(signal);
            }

            // Setup Render Timer (30 FPS) to avoid UI hanging
            _renderTimer = new System.Windows.Threading.DispatcherTimer(
                TimeSpan.FromMilliseconds(33), 
                System.Windows.Threading.DispatcherPriority.Render, 
                OnRenderTick, 
                App.Current.Dispatcher);
            _renderTimer.Start();
        }

        private void OnRenderTick(object? sender, EventArgs e)
        {
            if (!IsLiveRefreshEnabled || _plot == null) return;

            // 1. Process all pending data points from the buffer in ONE go
            bool hasNewData = false;
            while (_dataBuffer.TryDequeue(out var data))
            {
                AddDataPoint(data.SignalName, data.X, data.Y);
                hasNewData = true;
            }

            // 2. Process all pending batch updates
            while (_batchUpdateBuffer.TryDequeue(out var batch))
            {
                UpdateSignalData(batch.SignalName, batch.Data);
                hasNewData = true;
            }

            if (_needsRefresh || hasNewData)
            {
                // 2. Optimization: Sync RawData to DisplayData (apply decimation if needed)
                foreach (var signal in Signals)
                {
                    if (signal.Scatter == null) continue;

                    signal.DisplayData.Clear();

                    if (IsDecimationEnabled && signal.RawData.Count > PlotConstants.DecimationThreshold)
                    {
                        // Calculate decimated points and add to display list
                        var decimated = _decimationService.Decimate(signal.RawData, PlotConstants.DefaultDecimatedPoints);
                        signal.DisplayData.AddRange(decimated);
                    }
                    else
                    {
                        // Direct copy for small datasets
                        signal.DisplayData.AddRange(signal.RawData);
                    }
                }

                // 3. Apply Axis Limits (Auto or Manual)
                ApplyAxisLimits();

                _needsAutoScale = false;
                _refreshAction?.Invoke();
                _needsRefresh = false;
                
                // Update counters once per frame
                UpdateTotalPointCount();
            }
        }

        public void Receive(PlotMessage message)
        {
            // PERFORMANCE: Handle Data via high-speed buffers without hitting Dispatcher
            if (message.Command == PlotCommandType.AddDataPoint && message.Payload is AddDataPointPayload addData)
            {
                _dataBuffer.Enqueue(addData);
                _needsRefresh = true;
                return;
            }
            
            if (message.Command == PlotCommandType.UpdateSignalData && message.Payload is UpdateSignalDataPayload updateData)
            {
                _batchUpdateBuffer.Enqueue(updateData);
                _needsRefresh = true;
                return;
            }

            _logger.Information($"PlotViewModel 接收到指令: {message.Command}");

            // Other control commands still use Dispatcher but are less frequent
            App.Current.Dispatcher.InvokeAsync(async () =>
            {
                switch (message.Command)
                {
                    case PlotCommandType.AddSignal:
                        if (message.Payload is AddSignalPayload addSignal)
                            AddSignal(addSignal.Name, addSignal.UseRightAxis, addSignal.LogFilePath);
                        break;
                    case PlotCommandType.DeleteSignal:
                        if (message.Payload is string signalName)
                        {
                            var signal = Signals.FirstOrDefault(s => s.Name == signalName);
                            if (signal != null) DeleteSignal(signal);
                        }
                        break;
                    case PlotCommandType.UpdateSignalData:
                        if (message.Payload is UpdateSignalDataPayload updateData)
                            UpdateSignalData(updateData.SignalName, updateData.Data);
                        break;
                    case PlotCommandType.ClearAllData:
                        ClearAllData();
                        break;
                    case PlotCommandType.ClearSignalData:
                        if (message.Payload is string name)
                        {
                            var signal = Signals.FirstOrDefault(s => s.Name == name);
                            if (signal != null)
                            {
                                signal.RawData.Clear();
                                signal.DisplayData.Clear();
                                _logger.Information($"PlotViewModel 清除訊號數據: {name}");
                                _needsRefresh = true;
                                UpdateTotalPointCount();
                            }
                        }
                        break;
                    case PlotCommandType.ResetZoom:
                        ResetZoom();
                        break;
                    case PlotCommandType.SetAutoAxis:
                        if (message.Payload is SetAutoAxisPayload autoAxis)
                        {
                            IsAutoYAxisEnabled = autoAxis.AutoY;
                        }
                        break;
                    case PlotCommandType.SetYAxisLimits:
                        if (message.Payload is SetYAxisLimitsPayload limits)
                        {
                            if (limits.LeftMin.HasValue) LeftYAxisMin = limits.LeftMin.Value;
                            if (limits.LeftMax.HasValue) LeftYAxisMax = limits.LeftMax.Value;
                            if (limits.RightMin.HasValue) RightYAxisMin = limits.RightMin.Value;
                            if (limits.RightMax.HasValue) RightYAxisMax = limits.RightMax.Value;
                            UpdateAxisLimits();
                        }
                        break;
                    case PlotCommandType.ExportImage:
                        if (message.Payload is ExportPayload exportImg)
                        {
                            if (_plot != null) await ExportPlotImageAsync(exportImg.FilePath);
                        }
                        break;
                    case PlotCommandType.ExportCsv:
                        if (message.Payload is ExportPayload exportCsv)
                            await ExportCsvAsync(exportCsv.FilePath);
                        break;
                }
            });
        }

        private void SetupPlot()
        {
            if (_plot == null) return;

            UpdateCrosshairStyle();
            UpdateCursorVisibility();
            UpdateLegend(); // Ensure initial legend state
            
            // Style
            UpdateBackground();
            UpdateGrid();
            UpdateAxisLabels();
            UpdateAxisLimits();
            UpdateAxisColors(); // This handles Outline too
        }

        partial void OnGridColorHexChanged(string value) => UpdateGrid();
        partial void OnOutlineColorHexChanged(string value) => UpdateAxisColors(); // Use UpdateAxisColors
        partial void OnBackgroundColorHexChanged(string value) => UpdateBackground();
        partial void OnCrosshairColorHexChanged(string value) => UpdateCrosshairStyle();
        partial void OnCrosshairLineWidthChanged(double value) => UpdateCrosshairStyle();
        partial void OnXAxisLabelChanged(string value) => UpdateAxisLabels();

        private void UpdateCrosshairStyle()
        {
            // Removed cursor style updates
        }
        partial void OnYAxisLabelChanged(string value) => UpdateAxisLabels();
        partial void OnYAxisRightLabelChanged(string value) => UpdateAxisLabels();
        
        partial void OnCursorSizeChanged(double value)
        {
            // Removed marker size updates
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
            UpdateAxisColors();
        }

        private void UpdateAxisColors()
        {
            if (_plot == null) return;
            try
            {
                var outlineColor = Color.FromHex(OutlineColorHex);
                
                // Bottom and Top are always outline color
                ApplyColorToAxis(_plot.Axes.Bottom, outlineColor);
                ApplyColorToAxis(_plot.Axes.Top, outlineColor);

                // Default for Y Axes
                ApplyColorToAxis(_plot.Axes.Left, outlineColor);
                ApplyColorToAxis(_plot.Axes.Right, outlineColor);

                // Highlight selected signal's axis
                if (SelectedSignal != null)
                {
                    var axis = SelectedSignal.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
                    ApplyColorToAxis(axis, SelectedSignal.Color);
                }

                RequestRefresh();
            }
            catch { }
        }

        private void ApplyColorToAxis(IAxis axis, Color color)
        {
            try
            {
                dynamic dynAxis = axis;
                dynAxis.FrameLineStyle.Color = color;
                dynAxis.FrameLineStyle.IsVisible = IsOutlineVisible;
            }
            catch { }

            axis.Label.ForeColor = color;
            axis.TickLabelStyle.ForeColor = color;
            axis.MajorTickStyle.Color = color;
            axis.MinorTickStyle.Color = color;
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
            // Avoid duplicate signals
            if (Signals.Any(s => s.Name == name)) return;

            var color = Colors.Category10[Signals.Count % 10]; 
            var signal = new PlotSignal(name, color, useRightAxis, logFilePath);
            
            signal.PropertyChanged += OnSignalChanged;
            Signals.Add(signal);
            
            // Link to ScottPlot if available
            SyncSignalToPlot(signal);
            
            if (SelectedSignal == null)
            {
                SelectedSignal = signal;
            }
            
            UpdateLegend();
            _needsRefresh = true;
        }

        private void SyncSignalToPlot(PlotSignal signal)
        {
            if (_plot == null) return;

            // IMPORTANT: Bind Scatter to DisplayData list (which we will refill in RenderTick)
            var scatter = _plot.Add.Scatter(signal.DisplayData);
            
            // Sync current signal state to the scatter object
            scatter.Color = signal.Color;
            scatter.LegendText = signal.Name;
            scatter.LineStyle.IsVisible = true;
            scatter.LineWidth = signal.LineWidth;
            scatter.MarkerStyle.Size = signal.MarkerSize;
            scatter.MarkerStyle.Shape = signal.IsMarkerVisible ? MarkerShape.FilledCircle : MarkerShape.None;
            scatter.MarkerStyle.FillColor = signal.MarkerColor;
            scatter.MarkerStyle.LineColor = signal.MarkerColor;
            
            // Explicitly set the Y-axis based on signal property
            scatter.Axes.YAxis = signal.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
            
            signal.Scatter = scatter;
        }

        private void OnSignalChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
             var signal = sender as PlotSignal;
             if (signal == null) return;

             if (e.PropertyName == nameof(PlotSignal.UseRightAxis))
             {
                 if (signal.Scatter != null && _plot != null)
                 {
                     signal.Scatter.Axes.YAxis = signal.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
                     _needsAutoScale = true;
                 }
                 if (signal == SelectedSignal) UpdateAxisColors();
             }
             else if (e.PropertyName == nameof(PlotSignal.Color))
             {
                 if (signal == SelectedSignal) UpdateAxisColors();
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
                
                bool wasSelected = SelectedSignal == signal;
                Signals.Remove(signal);
                
                if (wasSelected)
                {
                    SelectedSignal = Signals.FirstOrDefault();
                }
                
                _needsAutoScale = true;
                RequestRefresh();
            }
        }

        [RelayCommand]
        public void ClearAllData()
        {
            foreach (var signal in Signals)
            {
                signal.RawData.Clear();
                signal.DisplayData.Clear();
            }
            UpdateTotalPointCount();
            _needsAutoScale = true;
            _needsRefresh = true;
        }

        [RelayCommand]
        public void ResetZoom()
        {
            if (_plot == null) return;
            
            // Force enable auto-scaling for all axes when "Fit All" is clicked
            IsAutoYAxisEnabled = true;
            
            _needsAutoScale = true;
            _needsRefresh = true;
            
            _logger.Information("Plot Reset Zoom (Fit All) triggered.");
        }

        public void AddDataPoint(string signalName, double x, double y)
        {
            var signal = Signals.FirstOrDefault(s => s.Name == signalName);
            if (signal != null)
            {
                // FIFO: Remove in chunks if limit exceeded to avoid O(N) performance hit
                if (signal.RawData.Count >= MaxDisplayPoints)
                {
                    int toRemove = Math.Max(1, MaxDisplayPoints / 100); 
                    for(int i = 0; i < toRemove && signal.RawData.Count > 0; i++)
                    {
                        signal.RawData.RemoveAt(0);
                    }
                }

                signal.RawData.Add(new Coordinates(x, y));

                if (!string.IsNullOrEmpty(signal.LogFilePath))
                {
                    _ = Task.Run(() => LogDataToFile(signal.LogFilePath, x, y));
                }
            }
        }

        /// <summary>
        /// Updates the entire data list for a specified signal. 
        /// If the data list is null, clears the signal data.
        /// Respects the MaxDisplayPoints setting.
        /// </summary>
        public void UpdateSignalData(string signalName, IEnumerable<Coordinates>? data)
        {
            var signal = Signals.FirstOrDefault(s => s.Name == signalName);
            if (signal == null) return;

            signal.RawData.Clear();
            if (data != null)
            {
                // TRUNCATION LOGIC: Only take the last MaxDisplayPoints to respect UI limits
                var dataList = data.ToList();
                _logger.Information($"PlotViewModel 批次更新訊號 {signalName}: {dataList.Count} 點");
                if (dataList.Count > MaxDisplayPoints)
                {
                    signal.RawData.AddRange(dataList.GetRange(dataList.Count - MaxDisplayPoints, MaxDisplayPoints));
                }
                else
                {
                    signal.RawData.AddRange(dataList);
                }
            }

            UpdateTotalPointCount();
            _needsRefresh = true;
            _needsAutoScale = true;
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

        [ObservableProperty]
        private string _pointCountSummary = "Points: 0";

        private void UpdateTotalPointCount()
        {
            int sum = 0;
            var summary = new StringBuilder("Points: ");
            foreach(var s in Signals)
            {
                int count = s.RawData.Count;
                s.PointCount = count;
                sum += count;
                summary.Append($"{s.Name}:{count}  ");
            }
            CurrentDisplayPoints = sum;
            PointCountSummary = summary.ToString().Trim();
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

        [ObservableProperty]
        private bool _isDraggingCursor1;
        [ObservableProperty]
        private bool _isDraggingCursor2;

        private void UpdateCursorVisibility()
        {
            // Removed
        }

        partial void OnLeftYAxisMaxChanged(double value) => UpdateAxisLimits();
        partial void OnLeftYAxisMinChanged(double value) => UpdateAxisLimits();
        partial void OnIsAutoYAxisEnabledChanged(bool value) => UpdateAxisLimits();
        partial void OnRightYAxisMaxChanged(double value) => UpdateAxisLimits();
        partial void OnRightYAxisMinChanged(double value) => UpdateAxisLimits();

        private void UpdateAxisLimits()
        {
            ApplyAxisLimits();
            RequestRefresh();
        }

        private void ApplyAxisLimits()
        {
            if (_plot == null) return;

            var visibleSignals = Signals
                .Where(s => s.IsVisible && s.Scatter != null && s.DisplayData.Count > 0)
                .ToList();

            if (visibleSignals.Any())
            {
                // X Axis - always auto scaled to visible data
                var signalPlottables = visibleSignals.Select(s => (IPlottable)s.Scatter!).ToList();
                _plot.Axes.AutoScaleX(signalPlottables);

                // Left Y Axis
                if (IsAutoYAxisEnabled)
                {
                    var leftSignals = visibleSignals.Where(s => !s.UseRightAxis).ToList();
                    AutoFitY(_plot.Axes.Left, leftSignals);
                }
                else
                {
                    _plot.Axes.SetLimitsY(LeftYAxisMin, LeftYAxisMax, _plot.Axes.Left);
                }

                // Right Y Axis
                if (IsAutoYAxisEnabled)
                {
                    var rightSignals = visibleSignals.Where(s => s.UseRightAxis).ToList();
                    AutoFitY(_plot.Axes.Right, rightSignals);
                }
                else
                {
                    _plot.Axes.SetLimitsY(RightYAxisMin, RightYAxisMax, _plot.Axes.Right);
                }
            }
            else
            {
                // Fallback to basic auto-scale if no data yet (only if explicitly requested)
                if (_needsAutoScale) _plot.Axes.AutoScale();
            }
        }

        private void AutoFitY(ScottPlot.IYAxis axis, List<PlotSignal> signals)
        {
            if (!signals.Any()) return;

            double min = double.MaxValue;
            double max = double.MinValue;
            bool hasData = false;

            foreach (var signal in signals)
            {
                // Use DisplayData to ensure we fit what is seen
                foreach (var point in signal.DisplayData)
                {
                    if (point.Y < min) min = point.Y;
                    if (point.Y > max) max = point.Y;
                    hasData = true;
                }
            }

            if (!hasData) return;

            if (Math.Abs(max - min) < 1e-9)
            {
                // Handle flat line or single point
                max += 1.0;
                min -= 1.0;
            }

            double range = max - min;
            // Add 5% margin on top and bottom
            double margin = (range > 0) ? range * 0.05 : 1.0;

            _plot.Axes.SetLimitsY(min - margin, max + margin, axis);
        }

        private void UpdateDeltas()
        {
            // Removed
        }
        
        [RelayCommand]
        public async Task ExportCsvAsync(string filePath)
        {
            await Task.Run(() =>
            {
                var sb = new StringBuilder();
                sb.AppendLine("Signal,X,Y");
                foreach (var sig in Signals)
                {
                    var data = sig.RawData;
                    foreach (var point in data)
                    {
                        sb.AppendLine($"{sig.Name},{point.X},{point.Y}");
                    }
                }
                File.WriteAllText(filePath, sb.ToString());
            });
        }

        [RelayCommand]
        public async Task ExportPlotImageAsync(string filePath)
        {
            if (_plot == null) return;
            await Task.Run(() => _plot.Save(filePath, 800, 600));
        }

        public void Dispose()
        {
            _renderTimer?.Stop();
            WeakReferenceMessenger.Default.UnregisterAll(this);
        }
    }
}