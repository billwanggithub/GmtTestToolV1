namespace GmtTestTool.Models
{
    /// <summary>
    /// 加密演算法模式
    /// </summary>
    public enum EncryptionMethod
    {
        AES,
        XOR
    }

    public static class GlobalConstants
    {
        public const string RegistryAppName = "GmtTestTool260101";
        public const string RegistryPath = @"Software\" + RegistryAppName;

        /// <summary>
        /// 安全與加密相關常數
        /// </summary>
        public static class Security
        {
            /// <summary>預設 AES 金鑰 (與參考專案一致)</summary>
            public const string DefaultAESKey = "gmtbillwang";

            /// <summary>預設 AES IV (與參考專案一致)</summary>
            public const string DefaultAESIV = "1234567890123456";

            /// <summary>UI 日誌過濾關鍵字 (UserMode 下不顯示)</summary>
            public const string BackdoorTag = "backdoor";

            /// <summary>Registry 鍵名：是否啟用日誌加密</summary>
            public const string RegValue_EnableLogEncryption = "EnableLogEncryption";
        }

        // UI Constants
        public static class UI
        {
            public const string LogFileFilter = "Log Files (*.log)|*.log|All Files (*.*)|*.*";
            public const string EncryptedFileFilter = "Encrypted Files (*.enc;*.log)|*.enc;*.log|All Files (*.*)|*.*";
            public const string EncryptDecryptFileFilter = "Encryptable Files (*.log;*.json)|*.log;*.json|Log Files (*.log)|*.log|JSON Files (*.json)|*.json|All Files (*.*)|*.*";
            public const string CheckBox_AesEncryption = "AES 加密";
        }

        // Plot Constants
        public const int DefaultPlotWidth = 800;
        public const int DefaultPlotHeight = 600;
        public const int MaxPlotDataPoints = 100000;

        // Error Messages
        public const string ERR_PLOT_SIGNAL_NOT_FOUND = "找不到指定的信號名稱: {0}";
        public const string ERR_PLOT_LOG_PATH_INVALID = "日誌儲存路徑無效。";
        public const string MSG_PLOT_EXPORT_SUCCESS = "繪圖資料已成功匯出至 {0}";

        // Register Config (formerly Snapshot) Messages
        public const string ERR_CONFIG_MODE_MISMATCH = "不允許載入不同的晶片配置。";
        public const string ERR_CONFIG_USER_MODE_ENCRYPTED_REQUIRED = "配置檔格式錯誤";
        public const string ERR_CONFIG_CRC_MISMATCH = "載入完成，但暫存器 CRC 校驗不符。";
        public const string MSG_CONFIG_AUTO_SWITCHING = "偵測到晶片標籤不符，正在自動切換至：{0}";
        public const string CONFIG_FILE_FILTER = "Register Config (*.json;*.enc;*.csv)|*.json;*.enc;*.csv";

        // System Constants
        public static class System
        {
            /// <summary>全域唯一的 Mutex 名稱</summary>
            public const string AppMutexName = "Global\\GmtTestTool_9B2E1D3C-4F5A-4B2E-8A1C-5C6D7E8F9A0B";

            /// <summary>資源釋放超時時間 (毫秒)</summary>
            public const int ResourceReleaseTimeoutMs = 2000;
        }
    }
}

