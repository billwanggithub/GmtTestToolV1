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
        public const double CursorGrabPadding = 50.0; // 中心點感應範圍 (像素)
        public const double CursorLineGrabPadding = 50.0; // 線條全線感應範圍 (像素)
        public const bool CursorInterpolationEnabled = false; // 禁用插值，強制吸附至真實數據點

        // 優化設定
        public const int DecimationThreshold = 5000; // 超過此點數觸發抽取
        public const int DefaultDecimatedPoints = 2000; // 抽取後的目標點數 (對應螢幕解析度)

        // 批次更新示範常數
        public const string BatchUpdateDemoSignal = "Batch Update Demo";
        public const int BatchDemoUpdateIntervalMs = 100;
        public const int BatchDemoPointsPerTick = 250;
    }
}
