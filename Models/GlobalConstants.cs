namespace GmtTestTool.Models
{
    public static class GlobalConstants
    {
        public const string RegistryAppName = "GmtTestTool260101";
        public const string RegistryPath = @"Software\" + RegistryAppName;

        // Plot Constants
        public const int DefaultPlotWidth = 800;
        public const int DefaultPlotHeight = 600;
        public const int MaxPlotDataPoints = 100000;

        // Error Messages
        public const string ERR_PLOT_SIGNAL_NOT_FOUND = "找不到指定的信號名稱: {0}";
        public const string ERR_PLOT_LOG_PATH_INVALID = "日誌儲存路徑無效。";
        public const string MSG_PLOT_EXPORT_SUCCESS = "繪圖資料已成功匯出至 {0}";
    }
}

