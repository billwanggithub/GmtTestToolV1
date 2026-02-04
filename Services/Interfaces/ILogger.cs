using GmtTestTool.ViewModels;

namespace GmtTestTool.Services;

/// <summary>
/// 日誌服務接口
/// 提供統一的日誌輸出抽象，支援多種輸出目標（Console Window、檔案、Debug 視窗等）
/// </summary>
    public interface ILogger
    {
        bool IsEncryptionEnabled { get; set; }
        void Information(string message, bool toFile = true);
        void Notice(string message, bool toFile = true);
        void Warning(string message, bool toFile = true);
        void Error(string message, bool toFile = true);
        void Exception(string message, Exception ex, bool toFile = true);
        void Debug(string message, bool toFile = true);
        void SetDebugEnabled(bool enabled);
        void InitializeModeSubscription();
    }
