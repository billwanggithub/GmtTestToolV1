using WpfApp1.Models;
using WpfApp1.ViewModels;

namespace WpfApp1.Services;

/// <summary>
/// 全域日誌服務
/// 提供統一的日誌輸出介面，可輸出到控制台視窗
/// </summary>
public static class Logger
{
    private static ConsoleViewModel? _consoleViewModel;

    /// <summary>
    /// 註冊控制台 ViewModel
    /// </summary>
    public static void RegisterConsole(ConsoleViewModel console)
    {
        _consoleViewModel = console;
        Information("日誌服務已啟動");
    }

    /// <summary>
    /// 取消註冊控制台
    /// </summary>
    public static void UnregisterConsole()
    {
        _consoleViewModel = null;
    }

    /// <summary>
    /// 檢查是否已註冊控制台
    /// </summary>
    public static bool IsConsoleRegistered => _consoleViewModel != null;

    /// <summary>
    /// 寫入資訊訊息（藍色）
    /// </summary>
    public static void Information(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Information);
        // 同時輸出到 Debug
        System.Diagnostics.Debug.WriteLine($"[INFO] {message}");
    }

    /// <summary>
    /// 寫入通知訊息（綠色）
    /// </summary>
    public static void Notice(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Notice);
        System.Diagnostics.Debug.WriteLine($"[NOTICE] {message}");
    }

    /// <summary>
    /// 寫入警告訊息（橙色）
    /// </summary>
    public static void Warning(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Warning);
        System.Diagnostics.Debug.WriteLine($"[WARNING] {message}");
    }

    /// <summary>
    /// 寫入錯誤訊息（紅色）
    /// </summary>
    public static void Error(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Error);
        System.Diagnostics.Debug.WriteLine($"[ERROR] {message}");
    }

    /// <summary>
    /// 寫入例外訊息（紅色，包含堆疊追蹤）
    /// </summary>
    public static void Exception(string message, System.Exception ex)
    {
        var fullMessage = $"{message}: {ex.Message}";
        _consoleViewModel?.WriteLine(fullMessage, LogLevel.Error);
        System.Diagnostics.Debug.WriteLine($"[EXCEPTION] {fullMessage}");
        System.Diagnostics.Debug.WriteLine($"堆疊追蹤: {ex.StackTrace}");
    }

    /// <summary>
    /// 寫入除錯訊息（僅在 DEBUG 模式下輸出）
    /// </summary>
    public static void Debug(string message)
    {
#if DEBUG
        _consoleViewModel?.WriteLine($"[DEBUG] {message}", LogLevel.Information);
        System.Diagnostics.Debug.WriteLine($"[DEBUG] {message}");
#endif
    }
}
