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

        [ObservableProperty]
        private int _activeCursorIndex = 0; // 0 for Cursor A, 1 for Cursor B

        partial void OnSelectedSignalChanged(PlotSignal? oldValue, PlotSignal? newValue)
        {
            // Save cursors to old signal
            if (oldValue != null)
            {
                oldValue.LineWidth = 1.5f;
                oldValue.Cursor1X = Cursor1X;
                oldValue.Cursor1Y = Cursor1Y;
                oldValue.Cursor2X = Cursor2X;
                oldValue.Cursor2Y = Cursor2Y;
            }

            // Restore and SNAP cursors from new signal
            if (newValue != null)
            {
                newValue.LineWidth = 3.0f;
                
                // 如果新訊號之前沒有游標位置，則繼承當前位置並吸附
                if (newValue.Cursor1X == 0 && newValue.Cursor1Y == 0)
                {
                    UpdateCursor1(Cursor1X, Cursor1Y);
                    UpdateCursor2(Cursor2X, Cursor2Y);
                }
                else
                {
                    // 恢復已存位置並觸發同步更新
                    UpdateCursor1(newValue.Cursor1X, newValue.Cursor1Y);
                    UpdateCursor2(newValue.Cursor2X, newValue.Cursor2Y);
                }

                // Sync UI Objects Axes
                if (_plot != null)
                {
                    var yAxis = newValue.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
                    if (_cursor1 != null) _cursor1.Axes.YAxis = yAxis;
                    if (_cursor2 != null) _cursor2.Axes.YAxis = yAxis;
                    if (_marker1 != null) _marker1.Axes.YAxis = yAxis;
                    if (_marker2 != null) _marker2.Axes.YAxis = yAxis;
                    if (_tooltip1 != null) _tooltip1.Axes.YAxis = yAxis;
                    if (_tooltip2 != null) _tooltip2.Axes.YAxis = yAxis;
                }

                UpdateDeltas();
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
        private Crosshair? _cursor1;
        private Crosshair? _cursor2;
        private Marker? _marker1;
        private Marker? _marker2;
        private ScottPlot.Plottables.Text? _tooltip1;
        private ScottPlot.Plottables.Text? _tooltip2;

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

                // 3. Get only visible signal plottables to exclude origin cursors
                var signalPlottables = Signals
                    .Where(s => s.IsVisible && s.Scatter != null && s.DisplayData.Count > 0)
                    .Select(s => (IPlottable)s.Scatter!)
                    .ToList();

                if (signalPlottables.Any())
                {
                    // Always Auto-scale X Axis based on signals
                    _plot.Axes.AutoScaleX(signalPlottables);

                    // Handle Y Axes
                    if (IsLeftYAxisAutoEnabled)
                    {
                        var leftSignals = signalPlottables.Where(p => p.Axes.YAxis == _plot.Axes.Left).ToList();
                        if (leftSignals.Any()) _plot.Axes.AutoScaleY(leftSignals);
                    }
                    else
                    {
                        _plot.Axes.SetLimitsY(LeftYAxisMin, LeftYAxisMax, _plot.Axes.Left);
                    }

                    if (IsRightYAxisAutoEnabled)
                    {
                        var rightSignals = signalPlottables.Where(p => p.Axes.YAxis == _plot.Axes.Right).ToList();
                        if (rightSignals.Any()) _plot.Axes.AutoScaleY(rightSignals);
                    }
                    else
                    {
                        _plot.Axes.SetLimitsY(RightYAxisMin, RightYAxisMax, _plot.Axes.Right);
                    }
                }
                else
                {
                    // Fallback to basic auto-scale if no data yet
                    if (_needsAutoScale) _plot.Axes.AutoScale();
                }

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
                            IsLeftYAxisAutoEnabled = autoAxis.LeftY;
                            IsRightYAxisAutoEnabled = autoAxis.RightY;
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

            // Setup Tooltips (using Text plottable)
            _tooltip1 = _plot.Add.Text("", 0, 0);
            _tooltip2 = _plot.Add.Text("", 0, 0);
            
            _tooltip1.LabelBackgroundColor = Colors.Transparent;
            _tooltip2.LabelBackgroundColor = Colors.Transparent;
            _tooltip1.LabelBorderColor = Colors.Cyan;
            _tooltip2.LabelBorderColor = Colors.Magenta;
            _tooltip1.LabelBorderWidth = 1;
            _tooltip1.LabelFontColor = Colors.Black;
            _tooltip2.LabelFontColor = Colors.Black;
            _tooltip1.LabelFontSize = 12;
            _tooltip2.LabelFontSize = 12;
            
            _tooltip1.OffsetX = 10;
            _tooltip1.OffsetY = -10;
            _tooltip2.OffsetX = 10;
            _tooltip2.OffsetY = -10;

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
            if (_cursor1 == null || _cursor2 == null) return;

            try
            {
                var color = Color.FromHex(CrosshairColorHex);
                float width = (float)CrosshairLineWidth;

                // Apply to Cursor 1
                _cursor1.LineColor = color;
                _cursor1.LineWidth = width;
                _cursor1.LinePattern = LinePattern.Dashed;

                // Apply to Cursor 2
                _cursor2.LineColor = color;
                _cursor2.LineWidth = width;
                _cursor2.LinePattern = LinePattern.Dashed;

                RequestRefresh();
            }
            catch { }
        }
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
            
            if (signal.UseRightAxis) scatter.Axes.YAxis = _plot.Axes.Right;
            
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
            _needsRefresh = true;
        }

        [RelayCommand]
        public void ResetZoom()
        {
            if (_plot == null) return;
            _needsAutoScale = true;
            _needsRefresh = true;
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

        public bool IsHitOnActiveCursor(Pixel mousePixel)
        {
            if (_plot == null || !AreMarkersVisible) return false;

            // 取得最後一次繪圖的數據區域資訊，這是最精準的像素參考
            var dataRect = _plot.LastRender.DataRect;
            if (dataRect.Width <= 0 || dataRect.Height <= 0) return false;

            var xAxis = _plot.Axes.Bottom;
            var yAxis = (SelectedSignal?.UseRightAxis == true) ? _plot.Axes.Right : _plot.Axes.Left;
            
            double threshold = PlotConstants.CursorLineGrabPadding;

            // 取得游標目前的數據座標
            double cursorX = (ActiveCursorIndex == 0) ? Cursor1X : Cursor2X;
            double cursorY = (ActiveCursorIndex == 0) ? Cursor1Y : Cursor2Y;

            // 1. 計算垂直線在螢幕上的 X 像素位置
            // GetPixel 會回傳相對於 DataRect 的像素，需加上 DataRect.Left 轉為控制項相對像素
            float linePx = xAxis.GetPixel(cursorX, dataRect) + dataRect.Left;

            // 2. 計算水平線在螢幕上的 Y 像素位置
            float linePy = yAxis.GetPixel(cursorY, dataRect) + dataRect.Top;

            // 3. 全線抓取判定
            // 如果滑鼠的 X 靠近垂直線，或是滑鼠的 Y 靠近水平線，即視為選中
            double dx = Math.Abs(mousePixel.X - linePx);
            double dy = Math.Abs(mousePixel.Y - linePy);

            // 額外檢查：只有在繪圖區域內才觸發全線抓取 (避免在邊界標籤處誤觸)
            bool isWithinPlotX = mousePixel.X >= dataRect.Left && mousePixel.X <= dataRect.Right;
            bool isWithinPlotY = mousePixel.Y >= dataRect.Top && mousePixel.Y <= dataRect.Bottom;

            if (isWithinPlotX && dx < threshold) return true; // 抓到垂直線
            if (isWithinPlotY && dy < threshold) return true; // 抓到水平線

            return false;
        }

        partial void OnIsDraggingCursor2Changed(bool value) => UpdateCursorVisibility();

        private void UpdateCursorVisibility()
        {
            if (_cursor1 == null || _cursor2 == null || _marker1 == null || _marker2 == null || _tooltip1 == null || _tooltip2 == null) return;

            _marker1.IsVisible = AreMarkersVisible;
            _marker2.IsVisible = AreMarkersVisible;

            _cursor1.IsVisible = AreCrosshairsVisible;
            _cursor2.IsVisible = AreCrosshairsVisible;

            _tooltip1.IsVisible = AreCrosshairsVisible && IsDraggingCursor1;
            _tooltip2.IsVisible = AreCrosshairsVisible && IsDraggingCursor2;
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
            // 強制吸附至最近的真實數據點
            var snapped = GetNearestRealPoint(x);
            Cursor1X = snapped.X;
            Cursor1Y = snapped.Y;

            if (SelectedSignal != null)
            {
                SelectedSignal.Cursor1X = Cursor1X;
                SelectedSignal.Cursor1Y = Cursor1Y;
            }

            if (_cursor1 != null) _cursor1.Position = snapped;
            if (_marker1 != null) 
            {
                _marker1.X = snapped.X;
                _marker1.Y = snapped.Y;
            }
            if (_tooltip1 != null)
            {
                _tooltip1.Location = snapped;
                _tooltip1.LabelText = $"X: {snapped.X:F3}\nY: {snapped.Y:F3}";
            }
            UpdateDeltas();
        }

        public void UpdateCursor2(double x, double y)
        {
            // 強制吸附至最近的真實數據點
            var snapped = GetNearestRealPoint(x);
            Cursor2X = snapped.X;
            Cursor2Y = snapped.Y;

            if (SelectedSignal != null)
            {
                SelectedSignal.Cursor2X = Cursor2X;
                SelectedSignal.Cursor2Y = Cursor2Y;
            }

            if (_cursor2 != null) _cursor2.Position = snapped;
            if (_marker2 != null)
            {
                _marker2.X = snapped.X;
                _marker2.Y = snapped.Y;
            }
            if (_tooltip2 != null)
            {
                _tooltip2.Location = snapped;
                _tooltip2.LabelText = $"X: {snapped.X:F3}\nY: {snapped.Y:F3}";
            }
            UpdateDeltas();
        }

        private Coordinates GetSnappedCoordinates(double targetX)
        {
            if (_plot == null || SelectedSignal == null || SelectedSignal.DisplayData.Count == 0 || !SelectedSignal.IsVisible)
            {
                 return new Coordinates(targetX, 0);
            }

            var data = SelectedSignal.DisplayData;

            // --- 線性插值邏輯 (沿線滑動) ---
            if (PlotConstants.CursorInterpolationEnabled)
            {
                // 尋找目標 X 左右兩側的數據點
                for (int i = 0; i < data.Count - 1; i++)
                {
                    if (data[i].X <= targetX && data[i + 1].X >= targetX)
                    {
                        Coordinates pLeft = data[i];
                        Coordinates pRight = data[i + 1];
                        
                        double dx = pRight.X - pLeft.X;
                        if (Math.Abs(dx) < 1e-9) return pLeft;

                        // 計算插值 Y
                        double t = (targetX - pLeft.X) / dx;
                        double interpolatedY = pLeft.Y + t * (pRight.Y - pLeft.Y);

                        return new Coordinates(targetX, interpolatedY);
                    }
                }
            }

            // 如果不在兩點之間 (例如超出邊界) 或未開啟插值，回退到最近點邏輯
            return GetNearestRealPoint(targetX);
        }

        private Coordinates GetNearestRealPoint(double targetX)
        {
            if (SelectedSignal == null || SelectedSignal.DisplayData.Count == 0) return new Coordinates(targetX, 0);
            
            var data = SelectedSignal.DisplayData;
            Coordinates nearest = data[0];
            double minDx = Math.Abs(nearest.X - targetX);

            foreach (var pt in data)
            {
                double dx = Math.Abs(pt.X - targetX);
                if (dx < minDx)
                {
                    minDx = dx;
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