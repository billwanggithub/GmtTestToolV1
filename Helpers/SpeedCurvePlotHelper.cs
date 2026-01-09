using GmtTestTool.ViewModels;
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
        private M8322caViewModel? _viewModel;
        private Scatter? _currentSignal;
        private Marker? _cursorMarker;
        private Text? _cursorText;

        public SpeedCurvePlotHelper(ScottPlot.WPF.WpfPlot wpfPlot)
        {
            _wpfPlot = wpfPlot ?? throw new ArgumentNullException(nameof(wpfPlot));
            
            // 初始化游標元件
            _cursorMarker = _wpfPlot.Plot.Add.Marker(0, 0);
            _cursorMarker.IsVisible = false;
            _cursorMarker.Color = Colors.Red;
            _cursorMarker.Size = 10;
            _cursorMarker.Shape = MarkerShape.OpenCircle;

            _cursorText = _wpfPlot.Plot.Add.Text("", 0, 0);
            _cursorText.IsVisible = false;
            _cursorText.LabelFontColor = Colors.Black;
            _cursorText.LabelFontSize = 14;
            _cursorText.LabelBold = true;
            _cursorText.LabelBackgroundColor = Colors.Yellow.WithAlpha(0.8);
            _cursorText.LabelBorderColor = Colors.Black;
            _cursorText.LabelBorderWidth = 1;
            _cursorText.LabelPadding = 2;

            // 訂閱事件
            _wpfPlot.MouseMove += OnMouseMove;
            _wpfPlot.MouseEnter += OnMouseEnter;
            _wpfPlot.MouseLeave += OnMouseLeave;
        }

        /// <summary>
        /// 設定 ViewModel (用於資料綁定)
        /// </summary>
        public void SetViewModel(M8322caViewModel? vm)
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
            
            // 確保游標層級在最上層
            if (_cursorMarker != null) _wpfPlot.Plot.MoveToFront(_cursorMarker);
            if (_cursorText != null) _wpfPlot.Plot.MoveToFront(_cursorText);

            UpdateVisibility();
        }

        private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(M8322caViewModel.IsShowCursor))
            {
                UpdateVisibility();
                _wpfPlot.Refresh();
            }
        }

        private void UpdateVisibility()
        {
            bool isVisible = _viewModel?.IsShowCursor == true && _currentSignal != null;
            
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
                // 更新游標位置
                if (_cursorMarker != null)
                {
                    _cursorMarker.Location = point.Value;
                }

                // 更新文字標籤
                if (_cursorText != null)
                {
                    _cursorText.Location = point.Value;
                    // 將文字稍微偏移，避免擋住點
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
                // 為了更好的吸附效果，我們主要依據 X 軸距離來判斷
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
                UpdateVisibility();
                _wpfPlot.Refresh();
            }
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            // 離開控制項時隱藏游標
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
