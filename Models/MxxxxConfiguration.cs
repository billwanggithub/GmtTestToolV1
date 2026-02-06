namespace GmtTestTool.Models
{
    /// <summary>
    /// MXXXX 系列晶片的通用編程模式配置參數
    /// </summary>
    public class MxxxxConfiguration
    {
        // ==================== 現有 UI 參數 ====================

        /// <summary>
        /// UART 鮑率 (預設: 115200)
        /// </summary>
        public int BaudRate { get; set; } = 115200;

        /// <summary>
        /// 錯誤時退出 (0=否, 1=是)
        /// </summary>
        public int ExitOnError { get; set; } = 0;

        /// <summary>
        /// 高電平時間 (毫秒)
        /// </summary>
        public int HighTimeMs { get; set; } = 100;

        /// <summary>
        /// 低電平時間 (毫秒)
        /// </summary>
        public int LowTimeMs { get; set; } = 100;

        /// <summary>
        /// 重試次數
        /// </summary>
        public int RetryCount { get; set; } = 3;

        /// <summary>
        /// 接收超時 (毫秒)
        /// </summary>
        public int RxTimeout { get; set; } = 1000;

        /// <summary>
        /// PWM 頻率 (Hz)
        /// </summary>
        public int PwmFreqHz { get; set; } = 1000;

        /// <summary>
        /// PWM 佔空比 (%)
        /// </summary>
        public int PwmDutyPercent { get; set; } = 50;

        /// <summary>
        /// PWM 持續時間 (毫秒)
        /// </summary>
        public int PwmDurationMs { get; set; } = 1000;

        /// <summary>
        /// Watchdog 重置間隔 (毫秒)
        /// </summary>
        public int WdtIntervalMs { get; set; } = 500;

        /// <summary>
        /// Watchdog 詳細日誌
        /// </summary>
        public bool IsWdtVerbose { get; set; } = true;

        // ==================== 新增參數 ====================

        /// <summary>
        /// Watchdog Timer 值 (單位: 125ms, 寫入 0x84 暫存器)
        /// 預設值 10 = 1250ms
        /// </summary>
        public int WatchdogTimerValue { get; set; } = 10;

        /// <summary>
        /// RPM 比例係數 (最終 RPM = 原始 RPM × 比例)
        /// </summary>
        public double RpmRatio { get; set; } = 1.0;

        /// <summary>
        /// 啟用暫存器輪詢
        /// </summary>
        public bool RegisterPollingEnabled { get; set; } = true;

        /// <summary>
        /// 暫存器輪詢間隔 (毫秒, 用於 CRC 計算)
        /// </summary>
        public int RegisterPollingIntervalMs { get; set; } = 1000;
    }
}
