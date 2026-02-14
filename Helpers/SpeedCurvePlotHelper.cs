using GmtTestTool.Interfaces;
using ScottPlot;
using ScottPlot.Plottables;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace GmtTestTool.Helpers
{
    /// <summary>
    /// 封裝 Speed Curve圖表的游標互動邏輯
    /// </summary>
    public class SpeedCurvePlotHelper
    {
        private readonly ScottPlot.WPF.WpfPlot _wpfPlot;
        private ISpeedCurveViewModel? _viewModel;
        private Scatter? _currentSignal;
        private Marker? _cursorMarker;
        private Text? _cursorText;
        private VerticalLine? _vLine;
        private HorizontalLine? _hLine;

        public SpeedCurvePlotHelper(ScottPlot.WPF.WpfPlot wpfPlot)
        {
            _wpfPlot = wpfPlot ?? throw new ArgumentNullException(nameof(wpfPlot));
            
            // 初始化元件 (但不立即加入，由 EnsurePlottablesCreated 處理)
            InitPlottables();

            // 訂閱事件
            _wpfPlot.MouseMove += OnMouseMove;
            _wpfPlot.MouseEnter += OnMouseEnter;
            _wpfPlot.MouseLeave += OnMouseLeave;
        }

        private void InitPlottables()
        {
            // 十字線
            _vLine = new VerticalLine { X = 0, IsVisible = false };
            _vLine.LineColor = ScottPlot.Colors.DarkCyan.WithAlpha(0.6);
            _vLine.LineWidth = 2; // 增加粗細
            _vLine.LinePattern = LinePattern.Dashed;

            _hLine = new HorizontalLine { Y = 0, IsVisible = false };
            _hLine.LineColor = ScottPlot.Colors.DarkCyan.WithAlpha(0.6);
            _hLine.LineWidth = 2; // 增加粗細
            _hLine.LinePattern = LinePattern.Dashed;

            // 游標點
            _cursorMarker = new Marker { Location = Coordinates.Origin, IsVisible = false };
            _cursorMarker.Color = ScottPlot.Colors.Red;
            _cursorMarker.Size = 10;
            _cursorMarker.Shape = MarkerShape.OpenCircle;

            // 文字標籤
            _cursorText = new Text { LabelText = "", Location = Coordinates.Origin, IsVisible = false };
            _cursorText.LabelFontColor = ScottPlot.Colors.Black;
            _cursorText.LabelFontSize = 14;
            _cursorText.LabelBold = true;
            _cursorText.LabelBackgroundColor = ScottPlot.Colors.Yellow.WithAlpha(0.8);
            _cursorText.LabelBorderColor = ScottPlot.Colors.Black;
            _cursorText.LabelBorderWidth = 1;
            _cursorText.LabelPadding = 2;
        }

        /// <summary>
        /// 確保所有元件都存在於圖表中 (處理 Plot.Clear 之後的情況)
        /// </summary>
        private void EnsurePlottablesAdded()
        {
            var currentPlottables = _wpfPlot.Plot.PlottableList;
            
            if (_vLine != null && !currentPlottables.Contains(_vLine)) _wpfPlot.Plot.Add.Plottable(_vLine);
            if (_hLine != null && !currentPlottables.Contains(_hLine)) _wpfPlot.Plot.Add.Plottable(_hLine);
            if (_cursorMarker != null && !currentPlottables.Contains(_cursorMarker)) _wpfPlot.Plot.Add.Plottable(_cursorMarker);
            if (_cursorText != null && !currentPlottables.Contains(_cursorText)) _wpfPlot.Plot.Add.Plottable(_cursorText);

            // 確保游標層級在最上層
            if (_vLine != null) _wpfPlot.Plot.MoveToFront(_vLine);
            if (_hLine != null) _wpfPlot.Plot.MoveToFront(_hLine);
            if (_cursorMarker != null) _wpfPlot.Plot.MoveToFront(_cursorMarker);
            if (_cursorText != null) _wpfPlot.Plot.MoveToFront(_cursorText);
        }

        /// <summary>
        /// 設定 ViewModel (用於資料綁定)
        /// </summary>
        public void SetViewModel(ISpeedCurveViewModel? vm)
        {
            if (_viewModel != null)
            {
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            }

            _viewModel = vm;

            if (_viewModel != null)
            {
                _viewModel.PropertyChanged += OnViewModelPropertyChanged;
                UpdateVisibility();
            }
        }

        /// <summary>
        /// 註冊當前的訊號線 (每次重繪時呼叫)
        /// </summary>
        public void RegisterSignal(Scatter? signal)
        {
            _currentSignal = signal;
            EnsurePlottablesAdded();
            UpdateVisibility();
        }

        private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ISpeedCurveViewModel.IsShowCursor))
            {
                UpdateVisibility();
                _wpfPlot.Refresh();
            }
        }

        private void UpdateVisibility()
        {
            bool isVisible = _viewModel?.IsShowCursor == true && _currentSignal != null;
            
            if (_vLine != null) _vLine.IsVisible = isVisible;
            if (_hLine != null) _hLine.IsVisible = isVisible;
            if (_cursorMarker != null) _cursorMarker.IsVisible = isVisible;
            if (_cursorText != null) _cursorText.IsVisible = isVisible;
            
            if (!isVisible && _viewModel != null)
            {
                _viewModel.CursorStatusText = "";
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_viewModel == null || !_viewModel.IsShowCursor || _currentSignal == null) return;

            // 取得滑鼠在圖表上的座標
            var pos = e.GetPosition(_wpfPlot);
            Pixel mousePixel = new Pixel((float)pos.X, (float)pos.Y);
            Coordinates mouseLocation = _wpfPlot.Plot.GetCoordinates(mousePixel);

            // 尋找最近的數據點
            var (point, index) = GetNearestPoint(_currentSignal, mouseLocation);

            if (point.HasValue)
            {
                // 更新十字線位置
                if (_vLine != null) _vLine.X = point.Value.X;
                if (_hLine != null) _hLine.Y = point.Value.Y;

                // 更新游標位置
                if (_cursorMarker != null)
                {
                    _cursorMarker.Location = point.Value;
                }

                // 更新文字標籤
                if (_cursorText != null)
                {
                    _cursorText.Location = point.Value;
                    _cursorText.OffsetX = 10;
                    _cursorText.OffsetY = -10;
                    _cursorText.LabelText = $"XP: {point.Value.X:F1}%\nYP: {point.Value.Y:F1}%";
                }

                // 更新 ViewModel 狀態文字
                _viewModel.CursorStatusText = $"XP: {point.Value.X:F1}%, YP: {point.Value.Y:F1}%";

                _wpfPlot.Refresh();
            }
        }

        private (Coordinates?, int) GetNearestPoint(Scatter signal, Coordinates mouseLocation)
        {
            var points = signal.Data.GetScatterPoints();
            if (points.Count == 0) return (null, -1);

            double minDistanceX = double.MaxValue;
            Coordinates? nearestPoint = null;
            int nearestIndex = -1;
            
            for (int i = 0; i < points.Count; i++)
            {
                double diffX = Math.Abs(points[i].X - mouseLocation.X);

                if (diffX < minDistanceX)
                {
                    minDistanceX = diffX;
                    nearestPoint = points[i];
                    nearestIndex = i;
                }
            }

            return (nearestPoint, nearestIndex);
        }

        private void OnMouseEnter(object sender, MouseEventArgs e)
        {
            if (_viewModel != null && _viewModel.IsShowCursor)
            {
                EnsurePlottablesAdded();
                UpdateVisibility();
                _wpfPlot.Refresh();
            }
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            if (_vLine != null) _vLine.IsVisible = false;
            if (_hLine != null) _hLine.IsVisible = false;
            if (_cursorMarker != null) _cursorMarker.IsVisible = false;
            if (_cursorText != null) _cursorText.IsVisible = false;
            
            if (_viewModel != null)
            {
                _viewModel.CursorStatusText = "";
            }
            
            _wpfPlot.Refresh();
        }
    }
}
