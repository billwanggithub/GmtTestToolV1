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
using System.Windows;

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

        // Interaction State Machine
        private enum PlotInteractionMode { None, DraggingCursor, Panning, ZoomingRect }
        private PlotInteractionMode _interactionMode = PlotInteractionMode.None;

        // Thread-safe buffers for incoming data to avoid Dispatcher congestion
        private readonly ConcurrentQueue<AddDataPointPayload> _dataBuffer = new();
        private readonly ConcurrentQueue<UpdateSignalDataPayload> _batchUpdateBuffer = new();

        // Cursor related fields
        public Marker? cursorMarker;
        Text? cursorText;
        CrosslineModel[] crosslines = new CrosslineModel[2];
        // Annotation? crosslineCursorAnnotation; // Removed in favor of Toolbar status

        private AxisLine? PlottableBeingDragged = null;
        private VerticalLine? vLineBeingDragged = null;
        private int crosslineIndex = -1;

        // Double click detection
        private DateTime lastClickTime = DateTime.MinValue;
        private System.Windows.Input.MouseButton? lastClickButton = null;
        
        // Panning variables
        private Pixel _mouseDownPixel;
        private Pixel panStartPixel;
        private Coordinates panStartCoords;
        private double origXmin, origXmax, origYmin, origYmax;
        
        // Zoom Rect variables
        private Pixel zoomStartPixel;
        private Coordinates zoomStartCoords;
        private ScottPlot.Plottables.Rectangle? _zoomRect;

        [ObservableProperty]
        private string _cursorStatusText = "";

        [ObservableProperty]
        private string _measurementStatusText = "";

        [ObservableProperty]
        private string _cursorTooltipText = "";

        [ObservableProperty]
        private double _cursorTooltipX = 0;

        [ObservableProperty]
        private double _cursorTooltipY = 0;

        [ObservableProperty]
        private bool _isCursorTooltipVisible = false;

        [ObservableProperty]
        private bool _isShowCursor = false;

        [ObservableProperty]
        private int _cursorXDecimalPlaces = PlotConstants.DefaultCursorXDecimalPlaces;

        [ObservableProperty]
        private int _cursorYDecimalPlaces = PlotConstants.DefaultCursorYDecimalPlaces;

        [ObservableProperty]
        private int _axisXDecimalPlaces = PlotConstants.DefaultAxisXDecimalPlaces;

        [ObservableProperty]
        private int _axisYDecimalPlaces = PlotConstants.DefaultAxisYDecimalPlaces;

        // Cached format strings for Cursor
        private string _cursorXFormat = $"F{PlotConstants.DefaultCursorXDecimalPlaces}";
        private string _cursorYFormat = $"F{PlotConstants.DefaultCursorYDecimalPlaces}";

        partial void OnCursorXDecimalPlacesChanged(int value)
        {
            _cursorXFormat = $"F{value}";
            RequestRefresh();
        }

        partial void OnCursorYDecimalPlacesChanged(int value)
        {
            _cursorYFormat = $"F{value}";
            RequestRefresh();
        }

        partial void OnAxisXDecimalPlacesChanged(int value)
        {
            UpdateAxisTickFormat();
            RequestRefresh();
        }

        partial void OnAxisYDecimalPlacesChanged(int value)
        {
            UpdateAxisTickFormat();
            RequestRefresh();
        }

        partial void OnIsShowCursorChanged(bool value)
        {
            if (cursorMarker != null) cursorMarker.IsVisible = value;
            if (cursorText != null) cursorText.IsVisible = false; // Always false, we use WPF Tooltip
            IsCursorTooltipVisible = value; // Sync tooltip visibility
            ShowCrossLineCursor(value);
            RequestRefresh();
        }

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
            InitCursor();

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

        private void InitCursor()
        {
            if (_plot == null) return;

            // 1. Create tracking cursor components
            cursorMarker = _plot.Add.Marker(0, 0, MarkerShape.OpenCircle, 10);
            cursorMarker.Color = PlotConstants.CursorMarkerColor;
            cursorMarker.IsVisible = IsShowCursor;

            cursorText = _plot.Add.Text("", 0, 0);
            cursorText.IsVisible = false; // Using WPF Tooltip instead
            cursorText.LabelBackgroundColor = PlotConstants.CursorLabelBgColor;
            cursorText.LabelBold = true;
            cursorText.LabelBorderColor = Colors.Black;
            cursorText.Alignment = Alignment.LowerLeft;

            // 2. Annotation removed (moved to Toolbar)

            // 3. Create Crosslines
            for (int i = 0; i < 2; i++)
            {
                crosslines[i] = new CrosslineModel();
                var crossline = crosslines[i];
                
                // Vertical Line
                crossline.vLine = _plot.Add.VerticalLine(0);
                crossline.vLine.LinePattern = LinePattern.DenselyDashed;
                crossline.vLine.LineColor = PlotConstants.CursorCrossLineColor;
                crossline.vLine.LineWidth = 2;
                crossline.vLine.IsVisible = IsShowCursor;
                crossline.vLine.IsDraggable = true;
                crossline.vLine.Text = "";
                crossline.vLine.LabelFontSize = 12;
                crossline.vLine.ManualLabelAlignment = Alignment.LowerCenter;

                // Horizontal Line
                crossline.hLine = _plot.Add.HorizontalLine(0);
                crossline.hLine.LinePattern = LinePattern.DenselyDashed;
                crossline.hLine.LineColor = PlotConstants.CursorCrossLineColor;
                crossline.hLine.LineWidth = 2;
                crossline.hLine.IsVisible = IsShowCursor;
                crossline.hLine.IsDraggable = false; // Only drag vertical for now, or both if needed
                crossline.hLine.Text = "";

                // Annotation Label removed

                // Coordinate Text
                // Use format string from constants or just a simple label
                crossline.xText = _plot.Add.Text(string.Format(CursorFormatStrings.CrossLineLabelFormat, i), 0, 0);
                crossline.xText.LabelBackgroundColor = PlotConstants.CursorLabelBgColor;
                crossline.xText.LabelBold = true;
                crossline.xText.IsVisible = IsShowCursor;
                crossline.xText.LabelBorderColor = Colors.Black;
                crossline.xText.Alignment = Alignment.UpperCenter;
            }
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

                    lock (signal.SyncLock)
                    {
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
                        DeleteAllSignals();
                        break;
                    case PlotCommandType.ClearSignalData:
                        if (message.Payload is string name)
                        {
                            var signal = Signals.FirstOrDefault(s => s.Name == name);
                            if (signal != null)
                            {
                                lock (signal.SyncLock)
                                {
                                    signal.RawData.Clear();
                                    signal.DisplayData.Clear();
                                }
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
                    
                    // New API Handlers
                    case PlotCommandType.SetCursorPosition:
                        if (message.Payload is SetCursorPositionPayload cursorPos)
                        {
                            if (cursorPos.CursorIndex >= 0 && cursorPos.CursorIndex < crosslines.Length)
                            {
                                IsShowCursor = true; // Auto-show if moving
                                var cl = crosslines[cursorPos.CursorIndex];
                                // Update Vertical Line
                                if (cl.vLine != null) cl.vLine.X = cursorPos.X;
                                
                                // Snap to data if possible
                                if (SelectedSignal != null)
                                {
                                    var nearest = GetNearestPoint(SelectedSignal, new Coordinates(cursorPos.X, 0));
                                    if (nearest.HasValue && nearest.Value.IsReal)
                                    {
                                        UpdateCrossLinesPosition(cl, nearest.Value);
                                    }
                                    else
                                    {
                                        // Fallback if no data or signal
                                        if (cl.vLine != null) cl.vLine.X = cursorPos.X;
                                        // Assume Y=0 if no data
                                        if (cl.hLine != null) cl.hLine.Y = 0; 
                                    }
                                }
                                UpdateCrossLineText();
                                RequestRefresh();
                            }
                        }
                        break;
                    case PlotCommandType.SetCursorVisibility:
                        if (message.Payload is bool isVisible)
                        {
                            IsShowCursor = isVisible;
                        }
                        break;
                    case PlotCommandType.SetPrecision:
                        if (message.Payload is SetPrecisionPayload precision)
                        {
                            if (precision.AxisX >= 0) AxisXDecimalPlaces = precision.AxisX;
                            if (precision.AxisY >= 0) AxisYDecimalPlaces = precision.AxisY;
                            if (precision.CursorX >= 0) CursorXDecimalPlaces = precision.CursorX;
                            if (precision.CursorY >= 0) CursorYDecimalPlaces = precision.CursorY;
                        }
                        break;
                    case PlotCommandType.SetSignalVisibility:
                        if (message.Payload is SetSignalPropertyPayload sigVis)
                        {
                            var signal = Signals.FirstOrDefault(s => s.Name == sigVis.SignalName);
                            if (signal != null && sigVis.Value is bool v)
                            {
                                signal.IsVisible = v;
                                _needsRefresh = true;
                                _needsAutoScale = true;
                            }
                        }
                        break;
                    case PlotCommandType.SetSignalColor:
                        if (message.Payload is SetSignalPropertyPayload sigColor)
                        {
                            var signal = Signals.FirstOrDefault(s => s.Name == sigColor.SignalName);
                            if (signal != null && sigColor.Value is string hex)
                            {
                                try { signal.Color = Color.FromHex(hex); } catch { }
                                _needsRefresh = true;
                            }
                        }
                        break;
                }
            });
        }

        private void SetupPlot()
        {
            if (_plot == null) return;

            // Initialize zoom rectangle for visual feedback
            _zoomRect = _plot.Add.Rectangle(0, 0, 0, 0);
            _zoomRect.FillColor = Colors.Blue.WithAlpha(0.2);
            _zoomRect.LineColor = Colors.Blue.WithAlpha(0.5);
            _zoomRect.IsVisible = false;

            UpdateCrosshairStyle();
            UpdateCursorVisibility();
            UpdateLegend(); // Ensure initial legend state
            
            // Style
            UpdateBackground();
            UpdateGrid();
            UpdateAxisLabels();
            UpdateAxisLimits();
            UpdateAxisColors(); // This handles Outline too
            UpdateAxisTickFormat();
        }

        partial void OnGridColorHexChanged(string value) => UpdateGrid();
        partial void OnOutlineColorHexChanged(string value) => UpdateAxisColors(); // Use UpdateAxisColors
        partial void OnBackgroundColorHexChanged(string value) => UpdateBackground();
        partial void OnCrosshairColorHexChanged(string value) => UpdateCrosshairStyle();
        partial void OnCrosshairLineWidthChanged(double value) => UpdateCrosshairStyle();
        partial void OnXAxisLabelChanged(string value) => UpdateAxisLabels();

        private void UpdateAxisTickFormat()
        {
            if (_plot == null) return;

            // Apply to Bottom Axis (X)
            var xFormat = $"F{AxisXDecimalPlaces}";
            // ScottPlot 5 Tick Generator customization
            // We need to set a custom Label Formatter.
            // Assuming we are using NumericAutomatic (default)
            // But we can just set ManualTickGenerator or update existing if possible.
            // Or easier: Standard Numeric format string is not directly exposed as property in all Generators.
            // We can assign a lambda to manual formatting if needed, or if NumericAutomatic supports it.
            // Let's try replacing the TickGenerator with a new one that has the correct formatting if simple property isn't available.
            // Actually, ScottPlot 5.0.x might allow `Axes.Bottom.TickGenerator = new NumericAutomatic { LabelFormatter = ... }`
            
            // For now, let's use a lambda formatter approach if possible or assume standard numeric.
            // Checking ScottPlot 5 docs pattern:
            
            // X Axis
            if (_plot.Axes.Bottom.TickGenerator is ScottPlot.TickGenerators.NumericAutomatic xTickGen)
            {
                xTickGen.LabelFormatter = (value) => value.ToString(xFormat);
            }

            // Y Axes (Left and Right)
            var yFormat = $"F{AxisYDecimalPlaces}";
            
            if (_plot.Axes.Left.TickGenerator is ScottPlot.TickGenerators.NumericAutomatic leftTickGen)
            {
                leftTickGen.LabelFormatter = (value) => value.ToString(yFormat);
            }

            if (_plot.Axes.Right.TickGenerator is ScottPlot.TickGenerators.NumericAutomatic rightTickGen)
            {
                rightTickGen.LabelFormatter = (value) => value.ToString(yFormat);
            }
        }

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
                lock (signal.SyncLock)
                {
                    signal.RawData.Clear();
                    signal.DisplayData.Clear();
                }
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
                lock (signal.SyncLock)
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
                }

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

            lock (signal.SyncLock)
            {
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

        private void UpdateLegend()
        {
            if (_plot == null) return;
            
            // We always hide the built-in legend for the UI 
            // because we are using a custom WPF overlay for interaction.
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
            if (_plot == null) return;
            ShowCrossLineCursor(IsShowCursor);
        }

        private void ShowCrossLineCursor(bool isShow)
        {
            foreach (var crossline in crosslines)
            {
                if (crossline == null) continue;
                if (crossline.vLine != null)
                {
                    crossline.vLine.IsVisible = isShow;
                    crossline.hLine.IsVisible = isShow;
                    if (crossline.xText != null) crossline.xText.IsVisible = isShow;
                    // Annotation removed
                }
            }
            // Annotation removed
        }

        // =========================================================
        // Mouse Interaction Handlers (Called from View Code-behind)
        // =========================================================

        public void OnChartMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e, FrameworkElement plotControl)
        {
            if (_plot == null) return;

            var pos = e.GetPosition(plotControl);
            float x = (float)pos.X;
            float y = (float)pos.Y;
            _mouseDownPixel = new Pixel(x, y);
            var now = DateTime.Now;

            // 1. Double Click Detection (Auto Scale)
            if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
            {
                if ((now - lastClickTime).TotalMilliseconds <= PlotConstants.CursorDoubleClickThresholdMs && lastClickButton == e.ChangedButton)
                {
                    _plot.Axes.AutoScale();
                    RequestRefresh();
                    lastClickTime = DateTime.MinValue;
                    lastClickButton = null;
                    return;
                }
                lastClickTime = now;
                lastClickButton = e.ChangedButton;
            }

            // 2. Priority 1: Line Dragging Detection (Magnetic Snap) - 僅限左鍵
            if (IsShowCursor && e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                var lineUnderMouse = GetLineUnderMouse(x, y);
                if (lineUnderMouse is not null)
                {
                    _interactionMode = PlotInteractionMode.DraggingCursor;
                    PlottableBeingDragged = lineUnderMouse;
                    
                    // 立即將選中的游標移動到滑鼠點擊的位置 (Snap to click)
                    if (lineUnderMouse is VerticalLine vLine)
                    {
                        vLine.X = _plot.GetCoordinates(new Pixel(x, y)).X;
                        vLineBeingDragged = vLine;
                        for(int i=0; i<crosslines.Length; i++)
                        {
                            if (crosslines[i].vLine == vLine) { crosslineIndex = i; break; }
                        }
                        
                        // 更新顯示
                        RequestRefresh();
                    }
                    
                    plotControl.CaptureMouse();
                    e.Handled = true;
                    return;
                }
            }

            // 3. Priority 2: Pan / Zoom Rect
            // 如果顯示游標，上面的邏輯已經處理了左鍵點擊；若未開啟游標，才進入平移邏輯
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                if (IsShowCursor) return; // 雙重保護，左鍵此時由游標捕捉邏輯接管

                _interactionMode = PlotInteractionMode.Panning;
                panStartPixel = new Pixel(pos.X, pos.Y);
                panStartCoords = _plot.GetCoordinates(panStartPixel);
                var limits = _plot.Axes.GetLimits();
                origXmin = limits.Left;
                origXmax = limits.Right;
                origYmin = limits.Bottom;
                origYmax = limits.Top;
                plotControl.CaptureMouse();
            }
            else if (e.ChangedButton == System.Windows.Input.MouseButton.Right)
            {
                // 當游標開啟時，右鍵改為平移功能
                if (IsShowCursor)
                {
                    _interactionMode = PlotInteractionMode.Panning;
                    panStartPixel = new Pixel(pos.X, pos.Y);
                    panStartCoords = _plot.GetCoordinates(panStartPixel);
                    var limits = _plot.Axes.GetLimits();
                    origXmin = limits.Left;
                    origXmax = limits.Right;
                    origYmin = limits.Bottom;
                    origYmax = limits.Top;
                }
                else
                {
                    // 游標關閉時，右鍵保留框選縮放
                    _interactionMode = PlotInteractionMode.ZoomingRect;
                    zoomStartPixel = new Pixel(pos.X, pos.Y);
                    zoomStartCoords = _plot.GetCoordinates(zoomStartPixel);
                }
                plotControl.CaptureMouse();
            }
        }

        public void OnChartMouseMove(object sender, System.Windows.Input.MouseEventArgs e, FrameworkElement plotControl)
        {
            if (_plot == null) return;
            var pos = e.GetPosition(plotControl);
            Pixel mousePixel = new Pixel(pos.X, pos.Y);
            Coordinates mouseLocation = _plot.GetCoordinates(mousePixel);

            // ALWAYS update hover tracking if no active interaction is happening
            if (_interactionMode == PlotInteractionMode.None && IsShowCursor && SelectedSignal != null)
            {
                UpdateHoverCursor(mouseLocation);
            }

            // Switch behavior based on active state
            switch (_interactionMode)
            {
                case PlotInteractionMode.DraggingCursor:
                    if (PlottableBeingDragged is VerticalLine vLine && crosslineIndex >= 0 && _plot != null)
                    {
                        DataPoint dp = new DataPoint(mouseLocation, 0);
                        if (SelectedSignal != null)
                        {
                            var nearest = GetNearestPoint(SelectedSignal, mouseLocation);
                            if (nearest.HasValue) dp = nearest.Value;
                        }
                        UpdateCrossLinesPosition(crosslines[crosslineIndex], dp);
                        UpdateCrossLineText();

                        // Unified update for Tooltip and Status Bar
                        UpdateCursorDetails(dp);

                        RequestRefresh();
                        e.Handled = true; // 攔截事件
                    }
                    break;

                case PlotInteractionMode.Panning:
                    double dx = mouseLocation.X - panStartCoords.X;
                    double dy = mouseLocation.Y - panStartCoords.Y;
                    _plot.Axes.SetLimits(origXmin - dx, origXmax - dx, origYmin - dy, origYmax - dy);
                    RequestRefresh();
                    break;

                case PlotInteractionMode.ZoomingRect:
                    if (_zoomRect != null)
                    {
                        Coordinates endCoords = _plot.GetCoordinates(mousePixel);
                        double xmin = Math.Min(zoomStartCoords.X, endCoords.X);
                        double xmax = Math.Max(zoomStartCoords.X, endCoords.X);
                        double ymin = Math.Min(zoomStartCoords.Y, endCoords.Y);
                        double ymax = Math.Max(zoomStartCoords.Y, endCoords.Y);
                        
                        _zoomRect.X1 = xmin;
                        _zoomRect.X2 = xmax;
                        _zoomRect.Y1 = ymin;
                        _zoomRect.Y2 = ymax;
                        _zoomRect.IsVisible = true;
                        RequestRefresh();
                    }
                    break;
            }
        }

        private void UpdateHoverCursor(Coordinates mouseLocation)
        {
            if (SelectedSignal == null || SelectedSignal.DisplayData.Count == 0 || cursorMarker == null || cursorText == null || _plot == null)
            {
                IsCursorTooltipVisible = false;
                return;
            }

            var nearest = GetNearestPoint(SelectedSignal, mouseLocation);
            if (nearest.HasValue && nearest.Value.IsReal)
            {
                UpdateCursorDetails(nearest.Value);
                RequestRefresh();
            }
            else
            {
                IsCursorTooltipVisible = false;
            }
        }

        private void UpdateCursorDetails(DataPoint dp)
        {
            if (_plot == null || cursorMarker == null || cursorText == null) return;

            // 1. Update ScottPlot Marker (Visual reference on signal)
            cursorMarker.Location = new Coordinates(dp.X, dp.Y);
            cursorMarker.Color = SelectedSignal?.Color ?? Colors.Yellow;
            
            // 2. Hide original ScottPlot text to avoid duplication with WPF Tooltip
            cursorText.IsVisible = false; 

            // 3. Update WPF Tooltip Properties
            string coordText = string.Format($"{{0:{_cursorXFormat}}}, {{1:{_cursorYFormat}}}", dp.X, dp.Y);
            CursorTooltipText = coordText;
            
            Pixel pixel = _plot.GetPixel(new Coordinates(dp.X, dp.Y));
            CursorTooltipX = pixel.X + 10;
            CursorTooltipY = pixel.Y + 10;
            IsCursorTooltipVisible = IsShowCursor;

            // 4. Update Status Bar Texts
            CursorStatusText = $"Cursor: {dp.X.ToString(_cursorXFormat)}, {dp.Y.ToString(_cursorYFormat)}";

            if (crosslines[0].point != null && crosslines[1].point != null)
            {
                double dx = crosslines[1].point!.Value.X - crosslines[0].point!.Value.X;
                double dy = crosslines[1].point!.Value.Y - crosslines[0].point!.Value.Y;
                MeasurementStatusText = $"C0: ({crosslines[0].point!.Value.X.ToString(_cursorXFormat)}, {crosslines[0].point!.Value.Y.ToString(_cursorYFormat)})  " +
                                        $"C1: ({crosslines[1].point!.Value.X.ToString(_cursorXFormat)}, {crosslines[1].point!.Value.Y.ToString(_cursorYFormat)})  " +
                                        $"\u0394X: {dx.ToString(_cursorXFormat)}  \u0394Y: {dy.ToString(_cursorYFormat)}";
            }
        }

        public void OnChartMouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e, FrameworkElement plotControl)
        {
             if (_plot == null) return;

             var pos = e.GetPosition(plotControl);
             Pixel mouseUpPixel = new Pixel(pos.X, pos.Y);
             double dx_px = Math.Abs(mouseUpPixel.X - _mouseDownPixel.X);
             double dy_px = Math.Abs(mouseUpPixel.Y - _mouseDownPixel.Y);
             bool isClick = (dx_px < 5 && dy_px < 5);

             if (_interactionMode == PlotInteractionMode.ZoomingRect)
             {
                 if (_zoomRect != null) _zoomRect.IsVisible = false;

                 Coordinates endCoords = _plot.GetCoordinates(mouseUpPixel);
                 double xmin = Math.Min(zoomStartCoords.X, endCoords.X);
                 double xmax = Math.Max(zoomStartCoords.X, endCoords.X);
                 double ymin = Math.Min(zoomStartCoords.Y, endCoords.Y);
                 double ymax = Math.Max(zoomStartCoords.Y, endCoords.Y);

                 if (Math.Abs(xmax - xmin) > 1e-6 && Math.Abs(ymax - ymin) > 1e-6)
                 {
                     _plot.Axes.SetLimits(xmin, xmax, ymin, ymax);
                     if (IsAutoYAxisEnabled)
                     {
                         IsAutoYAxisEnabled = false;
                         _logger.Information("框選縮放：已自動關閉 Y 軸自動對齊模式");
                     }
                 }
             }

             if (_interactionMode == PlotInteractionMode.Panning || _interactionMode == PlotInteractionMode.DraggingCursor)
             {
                 plotControl.ReleaseMouseCapture();
             }

             // 如果是右鍵單擊 (且非拖曳中)，我們不設定 Handled = true，讓 ContextMenu 彈出
             bool shouldHandle = true;
             if (e.ChangedButton == System.Windows.Input.MouseButton.Right && isClick)
             {
                 shouldHandle = false;
             }

             // Reset everything
             _interactionMode = PlotInteractionMode.None;
             PlottableBeingDragged = null;
             vLineBeingDragged = null;
             crosslineIndex = -1;

             RequestRefresh();
             if (shouldHandle) e.Handled = true;
        }

        public void OnChartMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e, FrameworkElement plotControl)
        {
            if (_plot == null) return;

            double zoomFactor = e.Delta > 0 ? PlotConstants.CursorZoomFactorIn : PlotConstants.CursorZoomFactorOut;
            var pos = e.GetPosition(plotControl);
            Pixel mousePixel = new Pixel(pos.X, pos.Y);
            
            bool isCtrlPressed = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control);

            if (!isCtrlPressed)
            {
                // 水平縮放 (X Axis)
                var xAxis = _plot.Axes.Bottom;
                double mouseX = _plot.GetCoordinates(mousePixel, xAxis, _plot.Axes.Left).X;
                double xMin = xAxis.Min;
                double xMax = xAxis.Max;
                
                double newXMin = mouseX - (mouseX - xMin) * zoomFactor;
                double newXMax = mouseX + (xMax - mouseX) * zoomFactor;
                
                _plot.Axes.SetLimitsX(newXMin, newXMax, xAxis);
            }
            else
            {
                // 垂直縮放 (Y Axes)
                // 我們對所有 Y 軸 (左軸與右軸) 分別進行縮放，以保持各自的比例
                var yAxes = new ScottPlot.IYAxis[] { _plot.Axes.Left, _plot.Axes.Right };
                foreach (var yAxis in yAxes)
                {
                    double mouseY = _plot.GetCoordinates(mousePixel, _plot.Axes.Bottom, yAxis).Y;
                    double yMin = yAxis.Min;
                    double yMax = yAxis.Max;
                    
                    double newYMin = mouseY - (mouseY - yMin) * zoomFactor;
                    double newYMax = mouseY + (yMax - mouseY) * zoomFactor;
                    
                    _plot.Axes.SetLimitsY(newYMin, newYMax, yAxis);
                }
                
                // 如果開啟了自動縮放，垂直手動縮放後應關閉自動縮放，否則下一幀會被自動對齊邏輯覆蓋
                if (IsAutoYAxisEnabled)
                {
                    IsAutoYAxisEnabled = false;
                    _logger.Information("垂直手動縮放：已自動關閉 Y 軸自動對齊模式");
                }
            }

            RequestRefresh();
        }

        private AxisLine? GetLineUnderMouse(float x, float y)
        {
            if (_plot == null) return null;
            
            // 磁吸感應範圍大幅增加到 200 像素 (幾乎涵蓋整個圖表區域)
            const float maxPixelDistance = 200.0f; 
            
            AxisLine? nearestLine = null;
            float minDistance = float.MaxValue;

            // 遍歷所有垂直線
            foreach (var vLine in _plot.GetPlottables<VerticalLine>())
            {
                if (!vLine.IsVisible) continue;

                // 獲取該線當前的螢幕像素位置
                // ScottPlot 5 需要指定 Axis 以獲取正確的像素位置
                Pixel linePixel = _plot.GetPixel(new Coordinates(vLine.X, 0));
                float distance = Math.Abs(x - linePixel.X);

                if (distance <= maxPixelDistance && distance < minDistance)
                {
                    minDistance = distance;
                    nearestLine = vLine;
                }
            }

            if (nearestLine != null)
            {
                _logger.Debug($"[HitTest] 捕捉最近游標: 距離 {minDistance:F1}px");
            }

            return nearestLine;
        }

        private DataPoint? GetNearestPoint(PlotSignal signal, Coordinates mouseLocation)
        {
             // Simple implementation
             if (signal.DisplayData.Count == 0) return null;
             
             // Find point with minimal X distance
             // Optimization: Binary search if sorted.
             // Fallback: Linear search
             
             DataPoint bestPoint = DataPoint.None;
             double minDiff = double.MaxValue;
             
             foreach(var pt in signal.DisplayData)
             {
                 double diff = Math.Abs(pt.X - mouseLocation.X);
                 if (diff < minDiff)
                 {
                     minDiff = diff;
                     bestPoint = new DataPoint(new Coordinates(pt.X, pt.Y), 0);
                 }
             }
             return bestPoint;
        }

        private void UpdateCrossLinesPosition(CrosslineModel crossline, DataPoint dp)
        {
            if (dp.IsReal)
            {
                crossline.vLine.X = dp.X;
                crossline.hLine.Y = dp.Y;
                crossline.point = dp;
            }
        }

        private void UpdateCrossLineText()
        {
            if (_plot == null) return;
            var limits = _plot.Axes.GetLimits();
            foreach (var crossline in crosslines)
            {
                if (crossline?.xText != null && crossline.vLine != null)
                {
                    crossline.xText.Location = new Coordinates { X = crossline.vLine.X, Y = limits.Top };
                }
            }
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
            if (_plot == null || axis == null || !signals.Any()) return;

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

            // axis 已在方法開頭進行 null 檢查,此處使用 null-forgiving 運算子
            _plot.Axes.SetLimitsY(min - margin, max + margin, axis!);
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
                    lock (sig.SyncLock)
                    {
                        var data = sig.RawData;
                        foreach (var point in data)
                        {
                            sb.AppendLine($"{sig.Name},{point.X},{point.Y}");
                        }
                    }
                }
                File.WriteAllText(filePath, sb.ToString());
            });
        }

        [RelayCommand]
        public async Task ExportPlotImageAsync(string filePath)
        {
            if (_plot == null) return;
            await Task.Run(() => 
            {
                // Temporarily show legend for export if it should be visible
                if (IsLegendVisible) _plot.ShowLegend();
                
                _plot.Save(filePath, 800, 600);
                
                // Hide it again for the UI overlay
                _plot.HideLegend();
            });
        }

        [RelayCommand]
        public void DeleteAllSignals()
        {
            if (_plot == null) return;

            foreach (var signal in Signals.ToList())
            {
                signal.PropertyChanged -= OnSignalChanged;
                if (signal.Scatter != null) _plot.Remove(signal.Scatter);
                Signals.Remove(signal);
            }

            SelectedSignal = null;
            UpdateTotalPointCount();
            _needsAutoScale = true;
            _needsRefresh = true;
            _logger.Information("PlotViewModel: 已移除所有訊號");
        }

        public void Dispose()
        {
            _renderTimer?.Stop();
            DeleteAllSignals();
            WeakReferenceMessenger.Default.UnregisterAll(this);
        }
    }
}