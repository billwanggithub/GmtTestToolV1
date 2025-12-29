using Serilog;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Services;

/// <summary>
/// 日誌服務實現
/// 整合 Serilog，支援多目標輸出：Console Window、檔案、Debug 視窗
/// </summary>
public class LoggerService : ILogger
{
    private ConsoleViewModel? _consoleViewModel;
    private readonly Serilog.ILogger _serilogLogger;

    /// <summary>
    /// 建構函式：初始化 Serilog
    /// </summary>
    public LoggerService()
    {
        // 設置 Serilog 輸出到檔案（停用 Debug 視窗輸出）
        _serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                path: "logs/app-.log",
                rollingInterval: RollingInterval.Day,
                outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff} {Level:u3}] {Message:lj}{NewLine}{Exception}"
            )
            // 停用輸出到 Visual Studio Debug 視窗（避免大量調試訊息）
            // .WriteTo.Debug(outputTemplate: "[{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    /// <summary>
    /// 檢查控制台是否已註冊
    /// </summary>
    public bool IsConsoleRegistered => _consoleViewModel != null;

    /// <summary>
    /// 註冊控制台 ViewModel
    /// </summary>
    public void RegisterConsole(ConsoleViewModel console)
    {
        _consoleViewModel = console;
        Information("日誌服務已啟動");
    }

    /// <summary>
    /// 取消註冊控制台
    /// </summary>
    public void UnregisterConsole()
    {
        _consoleViewModel = null;
    }

    /// <summary>
    /// 寫入資訊訊息（藍色）
    /// </summary>
    public void Information(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Information);
        _serilogLogger.Information(message);
    }

    /// <summary>
    /// 寫入通知訊息（綠色）
    /// </summary>
    public void Notice(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Notice);
        _serilogLogger.Information("[NOTICE] {Message}", message);
    }

    /// <summary>
    /// 寫入警告訊息（橙色）
    /// </summary>
    public void Warning(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Warning);
        _serilogLogger.Warning(message);
    }

    /// <summary>
    /// 寫入錯誤訊息（紅色）
    /// </summary>
    public void Error(string message)
    {
        _consoleViewModel?.WriteLine(message, LogLevel.Error);
        _serilogLogger.Error(message);
    }

    /// <summary>
    /// 寫入例外訊息（紅色，包含堆疊追蹤）
    /// </summary>
    public void Exception(string message, System.Exception ex)
    {
        var fullMessage = $"{message}: {ex.Message}";
        _consoleViewModel?.WriteLine(fullMessage, LogLevel.Error);
        _serilogLogger.Error(ex, message);
    }

    /// <summary>
    /// 寫入除錯訊息（僅在 DEBUG 模式下輸出）
    /// </summary>
    public void Debug(string message)
    {
#if DEBUG
        _consoleViewModel?.WriteLine($"[DEBUG] {message}", LogLevel.Information);
        _serilogLogger.Debug(message);
#endif
    }
}
