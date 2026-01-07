using Serilog;
using Serilog.Formatting.Display;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;
using GmtTestTool.Services.Infrastructure;

namespace GmtTestTool.Services;

/// <summary>
/// 日誌服務實現
/// 整合 Serilog，支援多目標輸出：Console Window、加密檔案、Debug 視窗
/// </summary>
public class LoggerService : ILogger
{
    private readonly ConsoleViewModel _consoleViewModel;
    private readonly Serilog.ILogger _serilogLogger;
    private bool _isDebugEnabled = true; // Default to true for safety, will be updated by OperationModeService

    /// <summary>
    /// 建構函式：初始化 Serilog 並注入 ConsoleViewModel
    /// </summary>
    public LoggerService(ConsoleViewModel consoleViewModel)
    {
        _consoleViewModel = consoleViewModel;

        // 定義輸出格式
        var outputTemplate = "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff} {Level:u3}] {Message:lj}{NewLine}{Exception}";
        var formatter = new MessageTemplateTextFormatter(outputTemplate);

        // 設置 Serilog 輸出到加密檔案
        _serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.EncryptedFile(
                path: $"logs/app-{DateTime.Now:yyyy-MM-dd}.log",
                formatter: formatter
            )
            .CreateLogger();
    }

    /// <summary>
    /// 設定是否啟用 Debug 日誌
    /// </summary>
    public void SetDebugEnabled(bool enabled)
    {
        _isDebugEnabled = enabled;
    }

    /// <summary>
    /// 寫入資訊訊息（藍色）
    /// </summary>
    public void Information(string message)
    {
        _consoleViewModel.WriteLine(message, LogLevel.Information);
        _serilogLogger.Information(message);
    }

    /// <summary>
    /// 寫入通知訊息（綠色）
    /// </summary>
    public void Notice(string message)
    {
        _consoleViewModel.WriteLine(message, LogLevel.Notice);
        _serilogLogger.Information("[NOTICE] {Message}", message);
    }

    /// <summary>
    /// 寫入警告訊息（橙色）
    /// </summary>
    public void Warning(string message)
    {
        _consoleViewModel.WriteLine(message, LogLevel.Warning);
        _serilogLogger.Warning(message);
    }

    /// <summary>
    /// 寫入錯誤訊息（紅色）
    /// </summary>
    public void Error(string message)
    {
        _consoleViewModel.WriteLine(message, LogLevel.Error);
        _serilogLogger.Error(message);
    }

    /// <summary>
    /// 寫入例外訊息（紅色，包含堆疊追蹤）
    /// </summary>
    public void Exception(string message, System.Exception ex)
    {
        var fullMessage = $"{message}: {ex.Message}";
        _consoleViewModel.WriteLine(fullMessage, LogLevel.Error);
        _serilogLogger.Error(ex, message);
    }

    /// <summary>
    /// 寫入除錯訊息（僅在 DEBUG 模式且 _isDebugEnabled 為 true 時輸出）
    /// </summary>
    public void Debug(string message)
    {
#if DEBUG
        if (_isDebugEnabled)
        {
            _consoleViewModel.WriteLine($"[DEBUG] {message}", LogLevel.Information);
            _serilogLogger.Debug(message);
        }
#endif
    }
}
