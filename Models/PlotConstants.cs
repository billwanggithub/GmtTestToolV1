namespace GmtTestTool.Models
{
    /// <summary>
    /// 繪圖模組專用的常數與預設值
    /// </summary>
    public static class PlotConstants
    {
        // 訊號名稱 (Signal Names)
        public const string SignalSine = "Sine Wave";
        public const string SignalCosine = "Cosine Wave";
        public const string SignalNoise = "Random Noise";

        // 模擬設定 (Simulation Settings)
        public const int DefaultSimulationIntervalMs = 10;
        public const double DefaultPhaseStep = 0.1;
        
        // 訊號振幅與偏移
        public const double SineAmplitude = 10.0;
        public const double CosineAmplitude = 8.0;
        public const double NoiseScale = 50.0;

        // 互動設定

        // 優化設定
        public const int DecimationThreshold = 5000; // 超過此點數觸發抽取
        public const int DefaultDecimatedPoints = 2000; // 抽取後的目標點數 (對應螢幕解析度)

        // 批次更新示範常數
        public const string BatchUpdateDemoSignal = "Batch Update Demo";
        public const int BatchDemoUpdateIntervalMs = 100;
        public const int BatchDemoPointsPerTick = 250;

        // 游標與互動常數 (Cursor & Interaction Constants)
        public const int CursorDoubleClickThresholdMs = 500;
        public const double CursorZoomFactorIn = 0.9;
        public const double CursorZoomFactorOut = 1.1;
        
        // 游標顏色設定 (Cursor Colors)
        public static readonly ScottPlot.Color CursorMarkerColor = ScottPlot.Colors.Red; // 追蹤點顏色
        public static readonly ScottPlot.Color CursorLabelBgColor = ScottPlot.Colors.Yellow; // 追蹤標籤背景
        public static readonly ScottPlot.Color CursorCrossLineColor = ScottPlot.Colors.DarkCyan; // 交叉線顏色

        // 預設精度設定 (Default Precision)
        public const int DefaultAxisXDecimalPlaces = 1;
        public const int DefaultAxisYDecimalPlaces = 1;
        public const int DefaultCursorXDecimalPlaces = 3;
        public const int DefaultCursorYDecimalPlaces = 1;
    }
}
