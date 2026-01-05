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
        public const double CursorGrabPadding = 15.0; // 像素感應範圍
    }
}
