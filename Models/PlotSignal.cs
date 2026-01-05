using CommunityToolkit.Mvvm.ComponentModel;
using ScottPlot;
using ScottPlot.Plottables;
using System.Collections.Generic;

namespace GmtTestTool.Models
{
    public partial class PlotSignal : ObservableObject
    {
        [ObservableProperty]
        private string _name;

        [ObservableProperty]
        private Color _color;

        [ObservableProperty]
        private bool _isVisible = true;

        [ObservableProperty]
        private bool _useRightAxis;

        [ObservableProperty]
        private float _lineWidth = 1.5f;

        [ObservableProperty]
        private float _markerSize = 5f;

        [ObservableProperty]
        private Color _markerColor;

        [ObservableProperty]
        private bool _isMarkerVisible = true;

        // Persistent Cursor Positions for this signal
        public double Cursor1X { get; set; }
        public double Cursor1Y { get; set; }
        public double Cursor2X { get; set; }
        public double Cursor2Y { get; set; }

        // Helpers for WPF Binding
        public string ColorHex
        {
            get => Color.ToString();
            set
            {
                try
                {
                    Color = Color.FromHex(value);
                    OnPropertyChanged(nameof(ColorHex));
                }
                catch { }
            }
        }

        public string MarkerColorHex
        {
            get => MarkerColor.ToString();
            set
            {
                try
                {
                    MarkerColor = Color.FromHex(value);
                    OnPropertyChanged(nameof(MarkerColorHex));
                }
                catch { }
            }
        }

        [ObservableProperty]
        private int _pointCount;

        public string? LogFilePath { get; set; }

        // ScottPlot 5 specific references
        public DataLogger? Logger { get; set; }
        public Scatter? Scatter { get; set; }
        
        /// <summary>
        /// 儲存所有原始數據點 (背景緩衝)
        /// </summary>
        public List<Coordinates> RawData { get; } = new();

        /// <summary>
        /// 實際交給 ScottPlot 渲染的數據點 (可能經過抽取優化)
        /// </summary>
        public List<Coordinates> DisplayData { get; } = new();
        
        // We use DataLogger for high performance live data
        // It manages its own List<Coordinates> internally usually, or we manage a stream.
        // ScottPlot 5 DataLogger is designed for this.

        public PlotSignal(string name, Color color, bool useRightAxis, string? logFilePath = null)
        {
            Name = name;
            Color = color;
            MarkerColor = color; // Default marker color to line color
            UseRightAxis = useRightAxis;
            LogFilePath = logFilePath;
        }

        partial void OnColorChanged(Color value)
        {
             OnPropertyChanged(nameof(ColorHex));
             // If MarkerColor was same as old Color, maybe update it? 
             // For now, keep them independent after init.
             if (Scatter != null)
             {
                 Scatter.Color = value;
                 Scatter.LineStyle.Color = value;
             }
        }

        partial void OnMarkerColorChanged(Color value)
        {
            OnPropertyChanged(nameof(MarkerColorHex));
            if (Scatter != null)
            {
                Scatter.MarkerStyle.FillColor = value;
                Scatter.MarkerStyle.LineColor = value; // Border of marker
            }
        }

        partial void OnLineWidthChanged(float value)
        {
            if (Scatter != null) Scatter.LineWidth = value;
        }

        partial void OnMarkerSizeChanged(float value)
        {
             if (Scatter != null) Scatter.MarkerStyle.Size = value;
        }

        partial void OnIsMarkerVisibleChanged(bool value)
        {
            if (Scatter != null)
            {
                Scatter.MarkerStyle.Shape = value ? MarkerShape.FilledCircle : MarkerShape.None;
            }
        }

        partial void OnIsVisibleChanged(bool value)
        {
            if (Scatter != null) Scatter.IsVisible = value;
        }

        partial void OnNameChanged(string value)
        {
            if (Scatter != null) Scatter.LegendText = value;
        }
    }
}
