using GmtTestTool.ViewModels;

namespace GmtTestTool.Services;

/// <summary>
/// 日誌服務接口
/// 提供統一的日誌輸出抽象，支援多種輸出目標（Console Window、檔案、Debug 視窗等）
/// </summary>
public interface ILogger
{
    /// <summary>
    /// 檢查控制台是否已註冊
    /// </summary>
    bool IsConsoleRegistered { get; }

    /// <summary>
    /// 註冊控制台 ViewModel（內部使用）
    /// </summary>
    void RegisterConsole(ConsoleViewModel console);

    /// <summary>
    /// 取消註冊控制台
    /// </summary>
    void UnregisterConsole();

    /// <summary>
    /// 寫入資訊訊息（藍色）
    /// </summary>
    void Information(string message);

    /// <summary>
    /// 寫入通知訊息（綠色）
    /// </summary>
    void Notice(string message);

    /// <summary>
    /// 寫入警告訊息（橙色）
    /// </summary>
    void Warning(string message);

    /// <summary>
    /// 寫入錯誤訊息（紅色）
    /// </summary>
    void Error(string message);

    /// <summary>
    /// 寫入例外訊息（紅色，包含堆疊追蹤）
    /// </summary>
    void Exception(string message, System.Exception ex);

    /// <summary>
    /// 寫入除錯訊息（僅在 DEBUG 模式下輸出）
    /// </summary>
    void Debug(string message);
}
