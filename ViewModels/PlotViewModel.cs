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
using System.Windows.Media;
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
        private double _dpiScale = 1.0;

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
        
        // Zoom rectangle variables
        private Pixel _zoomStartPixel;
        private Coordinates _zoomStartCoords;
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

        [ObservableProperty]
        private bool _isDecimationEnabled = false;

        private void UpdateTickFormat(int value, ref string format)
        {
            format = $"F{value}";
            _needsRefresh = true;
            RequestRefresh();
        }

        partial void OnCursorXDecimalPlacesChanged(int value) => UpdateTickFormat(value, ref _cursorXFormat);
        partial void OnCursorYDecimalPlacesChanged(int value) => UpdateTickFormat(value, ref _cursorYFormat);

        partial void OnAxisXDecimalPlacesChanged(int value)
        {
            UpdateAxisTickFormat();
            _needsRefresh = true;
            RequestRefresh();
        }

        partial void OnAxisYDecimalPlacesChanged(int value)
        {
            UpdateAxisTickFormat();
            _needsRefresh = true;
            RequestRefresh();
        }

        // Event to notify View layer when cursor mode changes
        public event EventHandler<bool>? CursorModeChanged;

        partial void OnIsShowCursorChanged(bool value)
        {
            if (cursorMarker != null) cursorMarker.IsVisible = value;
            IsCursorTooltipVisible = value;
            ShowCrossLineCursor(value);
            _needsRefresh = true;
            RequestRefresh();
            
            // Notify View to update UserInputProcessor state
            CursorModeChanged?.Invoke(this, value);
        }

        partial void OnIsDecimationEnabledChanged(bool value)
        {
            _needsRefresh = true;
            _needsAutoScale = true;
            _logger.Information($"數據抽取 (Decimation) 已{(value ? "開啟" : "關閉")}");
        }

        [ObservableProperty]
        private bool _isAutoYAxisEnabled = true;

        [ObservableProperty]
        private bool _hasRightAxisSignals;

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
            cursorText.LabelBorderColor = ScottPlot.Colors.Black;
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
                crossline.xText.LabelBorderColor = ScottPlot.Colors.Black;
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
            // High-priority data path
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

            // Other control commands
            App.Current.Dispatcher.InvokeAsync(async () => await HandleCommandAsync(message));
        }

        private async Task HandleCommandAsync(PlotMessage message)
        {
            switch (message.Command)
            {
                case PlotCommandType.AddSignal:
                    if (message.Payload is AddSignalPayload addSignal)
                        AddSignal(addSignal.Name, addSignal.UseRightAxis, addSignal.LogFilePath);
                    break;
                case PlotCommandType.DeleteSignal:
                    if (message.Payload is string signalName)
                        DeleteSignalByName(signalName);
                    break;
                case PlotCommandType.ClearAllData:
                    ClearAllData();
                    break;
                case PlotCommandType.ClearSignalData:
                    if (message.Payload is string name) ClearSignalData(name);
                    break;
                case PlotCommandType.ResetZoom:
                    ResetZoom();
                    break;
                case PlotCommandType.SetAutoAxis:
                    if (message.Payload is SetAutoAxisPayload autoAxis) IsAutoYAxisEnabled = autoAxis.AutoY;
                    break;
                case PlotCommandType.SetYAxisLimits:
                    if (message.Payload is SetYAxisLimitsPayload limits) SetYAxisLimits(limits);
                    break;
                case PlotCommandType.ExportImage:
                    if (message.Payload is ExportPayload exportImg && _plot != null)
                        await ExportPlotImageAsync(exportImg.FilePath);
                    break;
                case PlotCommandType.ExportCsv:
                    if (message.Payload is ExportPayload exportCsv)
                        await ExportCsvAsync(exportCsv.FilePath);
                    break;
                case PlotCommandType.SetCursorPosition:
                    if (message.Payload is SetCursorPositionPayload cursorPos) SetCursorPosition(cursorPos);
                    break;
                case PlotCommandType.SetCursorVisibility:
                    if (message.Payload is bool isVisible) IsShowCursor = isVisible;
                    break;
                case PlotCommandType.SetPrecision:
                    if (message.Payload is SetPrecisionPayload precision) SetPrecision(precision);
                    break;
                case PlotCommandType.SetSignalVisibility:
                    if (message.Payload is SetSignalPropertyPayload sigVis) SetSignalVisibility(sigVis);
                    break;
                case PlotCommandType.SetSignalColor:
                    if (message.Payload is SetSignalPropertyPayload sigColor) SetSignalColor(sigColor);
                    break;
            }
        }

        private void DeleteSignalByName(string name)
        {
            var signal = Signals.FirstOrDefault(s => s.Name == name);
            if (signal != null) DeleteSignal(signal);
        }

        private void ClearSignalData(string name)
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

        private void SetYAxisLimits(SetYAxisLimitsPayload limits)
        {
            if (limits.LeftMin.HasValue) LeftYAxisMin = limits.LeftMin.Value;
            if (limits.LeftMax.HasValue) LeftYAxisMax = limits.LeftMax.Value;
            if (limits.RightMin.HasValue) RightYAxisMin = limits.RightMin.Value;
            if (limits.RightMax.HasValue) RightYAxisMax = limits.RightMax.Value;
            UpdateAxisLimits();
        }

        private void SetCursorPosition(SetCursorPositionPayload cursorPos)
        {
            if (cursorPos.CursorIndex < 0 || cursorPos.CursorIndex >= crosslines.Length) return;

            IsShowCursor = true;
            var cl = crosslines[cursorPos.CursorIndex];
            if (cl.vLine != null) cl.vLine.X = cursorPos.X;

            if (SelectedSignal != null)
            {
                var nearest = GetNearestPoint(SelectedSignal, new Coordinates(cursorPos.X, 0));
                if (nearest.HasValue && nearest.Value.IsReal)
                {
                    UpdateCrossLinesPosition(cl, nearest.Value);
                }
                else
                {
                    if (cl.vLine != null) cl.vLine.X = cursorPos.X;
                    if (cl.hLine != null) cl.hLine.Y = 0;
                }
            }
            UpdateCrossLineText();
            RequestRefresh();
        }

        private void SetPrecision(SetPrecisionPayload precision)
        {
            if (precision.AxisX >= 0) AxisXDecimalPlaces = precision.AxisX;
            if (precision.AxisY >= 0) AxisYDecimalPlaces = precision.AxisY;
            if (precision.CursorX >= 0) CursorXDecimalPlaces = precision.CursorX;
            if (precision.CursorY >= 0) CursorYDecimalPlaces = precision.CursorY;
        }

        private void SetSignalVisibility(SetSignalPropertyPayload sigVis)
        {
            var signal = Signals.FirstOrDefault(s => s.Name == sigVis.SignalName);
            if (signal != null && sigVis.Value is bool v)
            {
                signal.IsVisible = v;
                _needsRefresh = true;
                _needsAutoScale = true;
            }
        }

        private void SetSignalColor(SetSignalPropertyPayload sigColor)
        {
            var signal = Signals.FirstOrDefault(s => s.Name == sigColor.SignalName);
            if (signal != null && sigColor.Value is string hex)
            {
                try { signal.Color = ScottPlot.Color.FromHex(hex); } catch { }
                _needsRefresh = true;
            }
        }

        private void SetupPlot()
        {
            if (_plot == null) return;

            // Initialize zoom rectangle for box zoom feature
            _zoomRect = _plot.Add.Rectangle(0, 0, 0, 0);
            _zoomRect.FillColor = ScottPlot.Colors.Blue.WithAlpha(0.2);
            _zoomRect.LineColor = ScottPlot.Colors.Blue.WithAlpha(0.5);
            _zoomRect.LineWidth = 2;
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

            var xFormat = $"F{AxisXDecimalPlaces}";
            var yFormat = $"F{AxisYDecimalPlaces}";

            if (_plot.Axes.Bottom.TickGenerator is ScottPlot.TickGenerators.NumericAutomatic xTickGen)
                xTickGen.LabelFormatter = (value) => value.ToString(xFormat);

            if (_plot.Axes.Left.TickGenerator is ScottPlot.TickGenerators.NumericAutomatic leftTickGen)
                leftTickGen.LabelFormatter = (value) => value.ToString(yFormat);

            if (_plot.Axes.Right.TickGenerator is ScottPlot.TickGenerators.NumericAutomatic rightTickGen)
                rightTickGen.LabelFormatter = (value) => value.ToString(yFormat);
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
                ScottPlot.Color color = ScottPlot.Color.FromHex(GridColorHex);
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
                ScottPlot.Color outlineColor = ScottPlot.Color.FromHex(OutlineColorHex);
                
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

        private void ApplyColorToAxis(IAxis axis, ScottPlot.Color color)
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
                ScottPlot.Color color = ScottPlot.Color.FromHex(BackgroundColorHex);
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

            var color = ScottPlot.Colors.Category10[Signals.Count % 10]; 
            var signal = new PlotSignal(name, color, useRightAxis, logFilePath);
            
            signal.PropertyChanged += OnSignalChanged;
            Signals.Add(signal);

            // Link to ScottPlot if available
            SyncSignalToPlot(signal);

            if (SelectedSignal == null)
            {
                SelectedSignal = signal;
            }

            UpdateHasRightAxisSignals();
            UpdateLegend();
            _needsRefresh = true;
        }

        private void UpdateHasRightAxisSignals()
        {
            HasRightAxisSignals = Signals.Any(s => s.UseRightAxis);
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
                 UpdateHasRightAxisSignals();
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

                UpdateHasRightAxisSignals();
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
            UpdateHasRightAxisSignals();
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
            var summary = string.Join("  ", Signals.Select(s => {
                s.PointCount = s.RawData.Count;
                return $"{s.Name}:{s.PointCount}";
            }));
            
            CurrentDisplayPoints = Signals.Sum(s => s.PointCount);
            PointCountSummary = $"Points: {summary}";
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

            var dpi = VisualTreeHelper.GetDpi(plotControl);
            _dpiScale = dpi.DpiScaleX;

            var pos = e.GetPosition(plotControl);
            _mouseDownPixel = new Pixel(pos.X * _dpiScale, pos.Y * _dpiScale);

            // 1. Double Click Detection
            if (HandleDoubleClick(e)) return;

            // 2. Cursor Dragging
            if (HandleCursorDragStart(e, pos, plotControl)) return;

            // 3. Pan or Zoom
            HandleInteractionStart(e, pos, plotControl);
        }

        private bool HandleDoubleClick(System.Windows.Input.MouseButtonEventArgs e)
        {
            var now = DateTime.Now;
            if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed &&
                (now - lastClickTime).TotalMilliseconds <= PlotConstants.CursorDoubleClickThresholdMs && 
                lastClickButton == e.ChangedButton)
            {
                _plot?.Axes.AutoScale();
                RequestRefresh();
                lastClickTime = DateTime.MinValue;
                lastClickButton = null;
                return true;
            }
            lastClickTime = now;
            lastClickButton = e.ChangedButton;
            return false;
        }

        private bool HandleCursorDragStart(System.Windows.Input.MouseButtonEventArgs e, Point pos, FrameworkElement plotControl)
        {
            var xAxis = SelectedSignal?.Scatter?.Axes.XAxis ?? _plot!.Axes.Bottom;
            var mousePhysical = new Pixel(pos.X * _dpiScale, pos.Y * _dpiScale);
            var lineUnderMouse = GetLineUnderMouse((float)mousePhysical.X, (float)mousePhysical.Y);
            if (lineUnderMouse == null) return false;

            _interactionMode = PlotInteractionMode.DraggingCursor;
            PlottableBeingDragged = lineUnderMouse;
            
            if (lineUnderMouse is VerticalLine vLine)
            {
                vLine.X = _plot!.GetCoordinates(mousePhysical, xAxis, _plot.Axes.Left).X;
                vLineBeingDragged = vLine;
                crosslineIndex = Array.FindIndex(crosslines, c => c.vLine == vLine);
                RequestRefresh();
            }
            
            plotControl.CaptureMouse();
            e.Handled = true;
            return true;
        }

        private void HandleInteractionStart(System.Windows.Input.MouseButtonEventArgs e, Point pos, FrameworkElement plotControl)
        {
            var mousePhysical = new Pixel(pos.X * _dpiScale, pos.Y * _dpiScale);
            
            // Rectangle zoom logic (non-cursor mode only):
            // - Non-cursor mode: Right mouse button for rectangle zoom
            bool shouldZoomRect = !IsShowCursor && e.ChangedButton == System.Windows.Input.MouseButton.Right;
            
            if (shouldZoomRect)
            {
                _interactionMode = PlotInteractionMode.ZoomingRect;
                _zoomStartPixel = mousePhysical;
                _zoomStartCoords = _plot!.GetCoordinates(_zoomStartPixel);
                plotControl.CaptureMouse();
                e.Handled = true;
                return;
            }
            
            // Panning logic based on mode:
            // - Non-cursor mode: Left mouse button for panning
            // - Cursor mode: Right mouse button for panning (left is for cursor operations)
            bool shouldPan = (!IsShowCursor && e.ChangedButton == System.Windows.Input.MouseButton.Left) ||
                            (IsShowCursor && e.ChangedButton == System.Windows.Input.MouseButton.Right);
            
            if (!shouldPan)
                return;
            
            _interactionMode = PlotInteractionMode.Panning;
            panStartPixel = mousePhysical;
            panStartCoords = _plot!.GetCoordinates(panStartPixel);
            var limits = _plot.Axes.GetLimits();
            origXmin = limits.Left;
            origXmax = limits.Right;
            origYmin = limits.Bottom;
            origYmax = limits.Top;
            
            plotControl.CaptureMouse();
            e.Handled = true;
        }

        private void HandleZoomingRect(Pixel mousePixel)
        {
            if (_zoomRect == null || _plot == null) return;
            
            var endCoords = _plot.GetCoordinates(mousePixel);
            
            // Update rectangle bounds
            _zoomRect.X1 = Math.Min(_zoomStartCoords.X, endCoords.X);
            _zoomRect.X2 = Math.Max(_zoomStartCoords.X, endCoords.X);
            _zoomRect.Y1 = Math.Min(_zoomStartCoords.Y, endCoords.Y);
            _zoomRect.Y2 = Math.Max(_zoomStartCoords.Y, endCoords.Y);
            _zoomRect.IsVisible = true;
            
            RequestRefresh();
        }

        private void ApplyZoomRect(Pixel mousePixel)
        {
            if (_plot == null) return;
            
            // Hide the rectangle
            if (_zoomRect != null)
                _zoomRect.IsVisible = false;
            
            var endCoords = _plot.GetCoordinates(mousePixel);
            double xmin = Math.Min(_zoomStartCoords.X, endCoords.X);
            double xmax = Math.Max(_zoomStartCoords.X, endCoords.X);
            double ymin = Math.Min(_zoomStartCoords.Y, endCoords.Y);
            double ymax = Math.Max(_zoomStartCoords.Y, endCoords.Y);
            
            // Only apply zoom if the rectangle is large enough (avoid accidental clicks)
            double xRange = Math.Abs(xmax - xmin);
            double yRange = Math.Abs(ymax - ymin);
            
            if (xRange > 1e-6 && yRange > 1e-6)
            {
                _plot.Axes.SetLimits(xmin, xmax, ymin, ymax);
                
                // Disable auto Y-axis and save the new ranges
                if (IsAutoYAxisEnabled)
                {
                    IsAutoYAxisEnabled = false;
                    _logger.Information("選框縮放：已自動關閉 Y 軸自動對齊模式");
                }
                
                // Update axis range properties
                LeftYAxisMin = ymin;
                LeftYAxisMax = ymax;
                RightYAxisMin = ymin;
                RightYAxisMax = ymax;
                
                RequestRefresh();
            }
        }



        public void OnChartMouseMove(object sender, System.Windows.Input.MouseEventArgs e, FrameworkElement plotControl)
        {
            if (_plot == null) return;
            var dpi = VisualTreeHelper.GetDpi(plotControl);
            _dpiScale = dpi.DpiScaleX;

            var pos = e.GetPosition(plotControl);
            var mousePhysical = new Pixel(pos.X * _dpiScale, pos.Y * _dpiScale);
            
            // 1. Primary coordinates for Panning / ZoomRect (Global)
            var primaryCoords = _plot.GetCoordinates(mousePhysical);

            // 2. Signal-specific coordinates for Cursor tracking (Local to Signal)
            var sigX = SelectedSignal?.Scatter?.Axes.XAxis ?? _plot.Axes.Bottom;
            var sigY = SelectedSignal?.Scatter?.Axes.YAxis ?? _plot.Axes.Left;
            var signalCoords = _plot.GetCoordinates(mousePhysical, sigX, sigY);

            if (_interactionMode == PlotInteractionMode.None && IsShowCursor && SelectedSignal != null)
                UpdateHoverCursor(signalCoords);

            switch (_interactionMode)
            {
                case PlotInteractionMode.DraggingCursor:
                    HandleCursorDragging(signalCoords);
                    break;
                case PlotInteractionMode.Panning:
                    HandlePanning(primaryCoords);
                    // Ensure tooltip moves with the plot while panning
                    if (IsShowCursor && SelectedSignal != null)
                    {
                        var nearest = GetNearestPoint(SelectedSignal, signalCoords);
                        if (nearest.HasValue) UpdateCursorDetails(nearest.Value);
                        else IsCursorTooltipVisible = false;
                    }
                    break;
                case PlotInteractionMode.ZoomingRect:
                    HandleZoomingRect(mousePhysical);
                    break;
            }
        }

        private void HandleCursorDragging(Coordinates mouseLocation)
        {
            if (PlottableBeingDragged is not VerticalLine || crosslineIndex < 0) return;

            var dp = new DataPoint(mouseLocation, 0);
            if (SelectedSignal != null)
            {
                var nearest = GetNearestPoint(SelectedSignal, mouseLocation);
                if (nearest.HasValue) dp = nearest.Value;
            }
            
            UpdateCrossLinesPosition(crosslines[crosslineIndex], dp);
            UpdateCrossLineText();
            UpdateCursorDetails(dp);
            RequestRefresh();
        }

        private void HandlePanning(Coordinates mouseLocation)
        {
            double dx = mouseLocation.X - panStartCoords.X;
            double dy = mouseLocation.Y - panStartCoords.Y;
            _plot!.Axes.SetLimits(origXmin - dx, origXmax - dx, origYmin - dy, origYmax - dy);
            RequestRefresh();
        }

        public void OnChartMouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e, FrameworkElement plotControl)
        {
            if (_plot == null) return;

            var pos = e.GetPosition(plotControl);
            var mousePhysical = new Pixel(pos.X * _dpiScale, pos.Y * _dpiScale);
            bool isClick = Math.Abs(mousePhysical.X - _mouseDownPixel.X) < 5 && Math.Abs(mousePhysical.Y - _mouseDownPixel.Y) < 5;



            if (_interactionMode == PlotInteractionMode.ZoomingRect)
            {
                ApplyZoomRect(mousePhysical);
                plotControl.ReleaseMouseCapture();
            }
            else if (_interactionMode is PlotInteractionMode.Panning or PlotInteractionMode.DraggingCursor)
            {
                plotControl.ReleaseMouseCapture();
            }

            bool shouldHandle = !(e.ChangedButton == System.Windows.Input.MouseButton.Right && isClick);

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

            var dpi = VisualTreeHelper.GetDpi(plotControl);
            _dpiScale = dpi.DpiScaleX;

            double zoomFactor = e.Delta > 0 ? PlotConstants.CursorZoomFactorIn : PlotConstants.CursorZoomFactorOut;
            var pos = e.GetPosition(plotControl);
            var mousePhysical = new Pixel(pos.X * _dpiScale, pos.Y * _dpiScale);
            bool isCtrlPressed = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control);

            if (!isCtrlPressed) ZoomHorizontal(mousePhysical, zoomFactor);
            else ZoomVertical(mousePhysical, zoomFactor);

            RequestRefresh();
            e.Handled = true; // Prevent ScottPlot from processing this event
        }

        private void ZoomHorizontal(Pixel pixel, double factor)
        {
            var axis = _plot!.Axes.Bottom;
            double mouseX = _plot.GetCoordinates(pixel, axis, _plot.Axes.Left).X;
            _plot.Axes.SetLimitsX(mouseX - (mouseX - axis.Min) * factor, mouseX + (axis.Max - mouseX) * factor, axis);
        }

        private void ZoomVertical(Pixel pixel, double factor)
        {
            // Disable auto Y-axis first to ensure stable axis limits during zoom calculation
            if (IsAutoYAxisEnabled)
            {
                IsAutoYAxisEnabled = false;
                _logger.Information("垂直手動縮放：已自動關閉 Y 軸自動對齊模式");
                
                // CRITICAL: When auto Y-axis was enabled, axis.Min/Max don't reflect actual displayed ranges
                // We need to calculate the actual ranges from visible signals
                var visibleSignals = Signals.Where(s => s.IsVisible && s.Scatter != null && s.DisplayData.Count > 0).ToList();
                
                if (visibleSignals.Any())
                {
                    // Calculate actual left axis range
                    var leftSignals = visibleSignals.Where(s => !s.UseRightAxis).ToList();
                    if (leftSignals.Any())
                    {
                        double leftMin = double.MaxValue;
                        double leftMax = double.MinValue;
                        foreach (var signal in leftSignals)
                        {
                            foreach (var coord in signal.DisplayData)
                            {
                                if (coord.Y < leftMin) leftMin = coord.Y;
                                if (coord.Y > leftMax) leftMax = coord.Y;
                            }
                        }
                        LeftYAxisMin = leftMin;
                        LeftYAxisMax = leftMax;
                    }
                    
                    // Calculate actual right axis range
                    var rightSignals = visibleSignals.Where(s => s.UseRightAxis).ToList();
                    if (rightSignals.Any())
                    {
                        double rightMin = double.MaxValue;
                        double rightMax = double.MinValue;
                        foreach (var signal in rightSignals)
                        {
                            foreach (var coord in signal.DisplayData)
                            {
                                if (coord.Y < rightMin) rightMin = coord.Y;
                                if (coord.Y > rightMax) rightMax = coord.Y;
                            }
                        }
                        RightYAxisMin = rightMin;
                        RightYAxisMax = rightMax;
                    }
                }
            }

            // Determine which axis to zoom based on selected signal or mouse position
            IYAxis targetAxis;
            bool isRightAxis;
            if (SelectedSignal != null)
            {
                // Zoom only the selected signal's Y-axis
                isRightAxis = SelectedSignal.UseRightAxis;
                targetAxis = isRightAxis ? _plot!.Axes.Right : _plot!.Axes.Left;
            }
            else
            {
                // No signal selected, use mouse position to determine which axis to zoom
                // If mouse is on the right half of the plot, zoom the right axis
                var plotWidth = _plot!.Axes.Bottom.Max - _plot.Axes.Bottom.Min;
                var mouseX = _plot.GetCoordinates(pixel).X;
                var plotCenter = _plot.Axes.Bottom.Min + plotWidth / 2;
                
                isRightAxis = mouseX > plotCenter;
                targetAxis = isRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
            }

            double mouseY = _plot.GetCoordinates(pixel, _plot.Axes.Bottom, targetAxis).Y;
            double newMin = mouseY - (mouseY - targetAxis.Min) * factor;
            double newMax = mouseY + (targetAxis.Max - mouseY) * factor;
            
            _plot.Axes.SetLimitsY(newMin, newMax, targetAxis);
            
            // Update the corresponding property to persist the zoom
            if (isRightAxis)
            {
                RightYAxisMin = newMin;
                RightYAxisMax = newMax;
            }
            else
            {
                LeftYAxisMin = newMin;
                LeftYAxisMax = newMax;
            }
        }

        private void UpdateHoverCursor(Coordinates mouseLocation)
        {
            if (SelectedSignal == null || SelectedSignal.DisplayData.Count == 0 || cursorMarker == null || _plot == null)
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
            if (_plot == null || cursorMarker == null) return;

            // 1. Update Marker (Visual on plot)
            // Fix: Move marker to the correct Y-Axis for the selected signal
            if (SelectedSignal != null)
            {
                cursorMarker.Axes.YAxis = SelectedSignal.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
            }
            cursorMarker.Location = new Coordinates(dp.X, dp.Y);
            cursorMarker.Color = SelectedSignal?.Color ?? ScottPlot.Colors.Yellow;

            // 2. Update Tooltip Content & Position
            CursorTooltipText = string.Format($"{{0:{_cursorXFormat}}}, {{1:{_cursorYFormat}}}", dp.X, dp.Y);
            
            // Fix: Re-calculate pixel position using current axes and limits
            var xAxis = SelectedSignal?.Scatter?.Axes.XAxis ?? _plot.Axes.Bottom;
            var yAxis = SelectedSignal?.Scatter?.Axes.YAxis ?? _plot.Axes.Left;
            var pixel = _plot.GetPixel(new Coordinates(dp.X, dp.Y), xAxis, yAxis);
            
            // Convert physical pixels to logical pixels for WPF Canvas
            CursorTooltipX = (pixel.X / _dpiScale) + 10;
            CursorTooltipY = (pixel.Y / _dpiScale) + 10;
            IsCursorTooltipVisible = IsShowCursor;

            // 3. Update Status Texts
            CursorStatusText = $"Cursor: {dp.X.ToString(_cursorXFormat)}, {dp.Y.ToString(_cursorYFormat)}";

            var cp0 = crosslines[0].point;
            var cp1 = crosslines[1].point;
            if (cp0.HasValue && cp1.HasValue)
            {
                var p0 = cp0.Value;
                var p1 = cp1.Value;
                MeasurementStatusText = $"C0: ({p0.X.ToString(_cursorXFormat)}, {p0.Y.ToString(_cursorYFormat)})  " +
                                        $"C1: ({p1.X.ToString(_cursorXFormat)}, {p1.Y.ToString(_cursorYFormat)})  " +
                                        $"\u0394X: {(p1.X - p0.X).ToString(_cursorXFormat)}  \u0394Y: {(p1.Y - p0.Y).ToString(_cursorYFormat)}";
            }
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
            lock (signal.SyncLock)
            {
                if (signal.DisplayData.Count == 0) return null;
                
                Coordinates bestPt = signal.DisplayData[0];
                double minDiff = double.MaxValue;
                
                foreach (var pt in signal.DisplayData)
                {
                    double diff = Math.Abs(pt.X - mouseLocation.X);
                    if (diff < minDiff)
                    {
                        minDiff = diff;
                        bestPt = pt;
                    }
                }
                return new DataPoint(bestPt, 0);
            }
        }

        private void UpdateCrossLinesPosition(CrosslineModel crossline, DataPoint dp)
        {
            if (dp.IsReal)
            {
                crossline.vLine.X = dp.X;
                crossline.hLine.Y = dp.Y;

                // Fix: Ensure the horizontal crosshair line uses the correct Y-axis for the current signal
                if (SelectedSignal != null && crossline.hLine != null && _plot != null)
                {
                    crossline.hLine.Axes.YAxis = SelectedSignal.UseRightAxis ? _plot.Axes.Right : _plot.Axes.Left;
                }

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