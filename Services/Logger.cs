using WpfApp1.Models;
using WpfApp1.ViewModels;

namespace WpfApp1.Services;

/// <summary>
/// 全域日誌服務 (靜態橋接器)
/// 提供靜態存取點給無法使用 DI 的類別 (如 Model)
/// 橋接到 DI 容器中的 ILogger 服務
/// </summary>
public static class Logger
{
    private static ILogger? _loggerService;

    /// <summary>
    /// 設定日誌服務實例（由 App 啟動時呼叫）
    /// </summary>
    public static void SetLoggerService(ILogger loggerService)
    {
        _loggerService = loggerService;
    }

    /// <summary>
    /// 檢查日誌服務是否已設定
    /// </summary>
    public static bool IsConsoleRegistered => _loggerService?.IsConsoleRegistered ?? false;

    /// <summary>
    /// 寫入資訊訊息（藍色）
    /// </summary>
    public static void Information(string message)
    {
        _loggerService?.Information(message);
    }

    /// <summary>
    /// 寫入通知訊息（綠色）
    /// </summary>
    public static void Notice(string message)
    {
        _loggerService?.Notice(message);
    }

    /// <summary>
    /// 寫入警告訊息（橙色）
    /// </summary>
    public static void Warning(string message)
    {
        _loggerService?.Warning(message);
    }

    /// <summary>
    /// 寫入錯誤訊息（紅色）
    /// </summary>
    public static void Error(string message)
    {
        _loggerService?.Error(message);
    }

    /// <summary>
    /// 寫入例外訊息（紅色，包含堆疊追蹤）
    /// </summary>
    public static void Exception(string message, System.Exception ex)
    {
        _loggerService?.Exception(message, ex);
    }

    /// <summary>
    /// 寫入除錯訊息（僅在 DEBUG 模式下輸出）
    /// </summary>
    public static void Debug(string message)
    {
        _loggerService?.Debug(message);
    }
}
