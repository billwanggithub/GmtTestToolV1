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
    private readonly IServiceProvider _serviceProvider;
    private IOperationModeService? _operationModeService;
    private readonly Serilog.ILogger _serilogLogger;
    private bool _isDebugEnabled = true;
    private bool _isEncryptionEnabled = true;

    /// <summary>
    /// 是否啟用日誌加密
    /// </summary>
    public bool IsEncryptionEnabled
    {
        get => _isEncryptionEnabled;
        set => _isEncryptionEnabled = value;
    }

    /// <summary>
    /// 建構函式
    /// </summary>
    public LoggerService(ConsoleViewModel consoleViewModel, IServiceProvider serviceProvider)
    {
        _consoleViewModel = consoleViewModel;
        _serviceProvider = serviceProvider;

        // 從 Registry 讀取初始加密設定 (預設為 true)
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath))
            {
                var val = key?.GetValue(GlobalConstants.Security.RegValue_EnableLogEncryption);
                _isEncryptionEnabled = val == null || (int)val != 0;
            }
        }
        catch
        {
            _isEncryptionEnabled = true;
        }

        var outputTemplate = "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff} {Level:u3}] {Message:lj}{NewLine}{Exception}";
        var formatter = new MessageTemplateTextFormatter(outputTemplate);

        // 設置 Serilog 輸出到加密檔案 (包含完整時間戳記)
        _serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.EncryptedFile(
                path: $"logs/app-{DateTime.Now:yyyyMMdd_HHmmss}.log",
                formatter: formatter
            )
            .CreateLogger();
    }

    /// <summary>
    /// 延遲獲取操作模式服務，打破循環相依
    /// </summary>
    private IOperationModeService? GetOperationModeService()
    {
        if (_operationModeService == null)
        {
            _operationModeService = _serviceProvider.GetService(typeof(IOperationModeService)) as IOperationModeService;
        }
        return _operationModeService;
    }

    /// <summary>
    /// 檢查是否應在 UI 顯示該訊息
    /// </summary>
    private bool ShouldShowOnUI(string message)
    {
        var modeService = GetOperationModeService();
        
        // 如果服務尚未準備好或不是 UserMode，則全部顯示
        if (modeService == null || modeService.CurrentMode != OperationMode.UserMode)
            return true;

        // UserMode 下，隱藏包含 backdoor 標籤的訊息
        return !message.Contains(GlobalConstants.Security.BackdoorTag, StringComparison.OrdinalIgnoreCase);
    }

    public void SetDebugEnabled(bool enabled)
    {
        _isDebugEnabled = enabled;
    }

    public void Information(string message, bool toFile = true)
    {
        if (ShouldShowOnUI(message))
            _consoleViewModel.WriteLine(message, LogLevel.Information);
        
        if (toFile && _isEncryptionEnabled)
            _serilogLogger.Information(message);
    }

    public void Notice(string message, bool toFile = true)
    {
        if (ShouldShowOnUI(message))
            _consoleViewModel.WriteLine(message, LogLevel.Notice);
        
        if (toFile && _isEncryptionEnabled)
            _serilogLogger.Information("[NOTICE] {Message}", message);
    }

    public void Warning(string message, bool toFile = true)
    {
        if (ShouldShowOnUI(message))
            _consoleViewModel.WriteLine(message, LogLevel.Warning);
        
        if (toFile && _isEncryptionEnabled)
            _serilogLogger.Warning(message);
    }

    public void Error(string message, bool toFile = true)
    {
        if (ShouldShowOnUI(message))
            _consoleViewModel.WriteLine(message, LogLevel.Error);
        
        if (toFile && _isEncryptionEnabled)
            _serilogLogger.Error(message);
    }

    public void Exception(string message, System.Exception ex, bool toFile = true)
    {
        var fullMessage = $"{message}: {ex.Message}";
        if (ShouldShowOnUI(fullMessage))
            _consoleViewModel.WriteLine(fullMessage, LogLevel.Error);
        
        if (toFile && _isEncryptionEnabled)
            _serilogLogger.Error(ex, message);
    }

    public void Debug(string message, bool toFile = true)
    {
#if DEBUG
        if (_isDebugEnabled)
        {
            if (ShouldShowOnUI(message))
                _consoleViewModel.WriteLine($"[DEBUG] {message}", LogLevel.Information);
            
            if (toFile && _isEncryptionEnabled)
                _serilogLogger.Debug(message);
        }
#endif
    }
}
