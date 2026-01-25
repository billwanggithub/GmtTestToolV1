using Serilog;
using Serilog.Formatting.Display;
using GmtTestTool.Models;
using GmtTestTool.ViewModels;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.Helpers;
using System.IO;

namespace GmtTestTool.Services;

/// <summary>
/// 日誌服務實現
/// 整合 Serilog，支援多目標輸出：Console Window、加密檔案、Debug 視窗
/// 自動根據操作模式切換日誌加密（User/BackDoor Mode：加密，Engineering Mode：明文）
/// </summary>
public class LoggerService : ILogger
{
    private readonly ConsoleViewModel _consoleViewModel;
    private readonly IServiceProvider _serviceProvider;
    private readonly IRegistryCacheService _registryCache;
    private IOperationModeService? _operationModeService;
    private bool _isDebugEnabled = true;
    private bool _isEncryptionEnabled = true;
    private Serilog.ILogger? _serilogLogger;
    private IDisposable? _currentLoggerDisposable;

    /// <summary>
    /// 是否啟用日誌加密（僅供 UI 顯示，實際加密由操作模式決定）
    /// </summary>
    public bool IsEncryptionEnabled
    {
        get => _isEncryptionEnabled;
        set
        {
            _isEncryptionEnabled = value;
            _registryCache.SetValue(GlobalConstants.Security.RegValue_EnableLogEncryption, value);
        }
    }

    /// <summary>
    /// 建構函式
    /// </summary>
    public LoggerService(ConsoleViewModel consoleViewModel, IServiceProvider serviceProvider, IRegistryCacheService registryCache)
    {
        _consoleViewModel = consoleViewModel;
        _serviceProvider = serviceProvider;
        _registryCache = registryCache;

        // 從快取讀取初始加密設定
        _isEncryptionEnabled = _registryCache.GetValue(GlobalConstants.Security.RegValue_EnableLogEncryption, true);

        // 初始化日誌（預設加密模式，因為啟動時尚未知操作模式）
        InitializeLogger(shouldEncrypt: true);
        
        // 延遲訂閱操作模式變更事件
        Task.Run(async () =>
        {
            await Task.Delay(1000); // 等待 DI 容器完全初始化
            SubscribeToModeChanges();
        });
    }

    /// <summary>
    /// 訂閱操作模式變更事件
    /// </summary>
    private void SubscribeToModeChanges()
    {
        var modeService = GetOperationModeService();
        if (modeService != null)
        {
            modeService.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
                {
                    // Engineering Mode → 明文，其他模式 → 加密
                    bool shouldEncrypt = modeService.CurrentMode != OperationMode.EngineeringMode;
                    SwitchLogger(shouldEncrypt);
                }
            };
            
            // 初始化時根據當前模式決定加密
            bool shouldEncrypt = modeService.CurrentMode != OperationMode.EngineeringMode;
            SwitchLogger(shouldEncrypt);
        }
    }

    /// <summary>
    /// 初始化或重新建立 Serilog Logger
    /// </summary>
    /// <param name="shouldEncrypt">是否加密日誌</param>
    private void InitializeLogger(bool shouldEncrypt)
    {
        var outputTemplate = "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff} {Level:u3}] {Message:lj}{NewLine}{Exception}";
        var formatter = new MessageTemplateTextFormatter(outputTemplate);

        // 確保 logs 目錄存在
        string logsDirectory = "logs";
        if (!Directory.Exists(logsDirectory))
        {
            Directory.CreateDirectory(logsDirectory);
        }

        string logFileName = Path.Combine(logsDirectory, $"app-{DateTime.Now:yyyyMMdd_HHmmss}{(shouldEncrypt ? "_encrypted" : "")}.log");

        if (shouldEncrypt)
        {
            // 加密日誌：使用自訂 XorEncryptedFileSink（XOR 加密）
            // 適用於 User Mode 和 BackDoor Mode
            var encryptedSink = new XorEncryptedFileSink(logFileName, formatter);

            _serilogLogger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.Sink(encryptedSink)
                .CreateLogger();

            // 儲存 Disposable 引用以便關閉時清理
            _currentLoggerDisposable = encryptedSink;
        }
        else
        {
            // 明文日誌：適用於 Engineering Mode（方便除錯）
            _serilogLogger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File(
                    path: logFileName,
                    outputTemplate: outputTemplate
                )
                .CreateLogger();
        }
    }

    /// <summary>
    /// 切換日誌加密模式
    /// </summary>
    /// <param name="shouldEncrypt">是否加密</param>
    private void SwitchLogger(bool shouldEncrypt)
    {
        // 關閉舊 Logger
        (_serilogLogger as IDisposable)?.Dispose();
        _currentLoggerDisposable?.Dispose();

        // 建立新 Logger
        InitializeLogger(shouldEncrypt);

        // 記錄切換訊息
        string mode = shouldEncrypt ? "Encrypted (XOR)" : "Plaintext";
        Information($"[SYSTEM] Log encryption mode switched to: {mode}", toFile: true);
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
        
        if (toFile && _serilogLogger != null)
            _serilogLogger.Information(message);
    }

    public void Notice(string message, bool toFile = true)
    {
        if (ShouldShowOnUI(message))
            _consoleViewModel.WriteLine(message, LogLevel.Notice);
        
        if (toFile && _serilogLogger != null)
            _serilogLogger.Information("[NOTICE] {Message}", message);
    }

    public void Warning(string message, bool toFile = true)
    {
        if (ShouldShowOnUI(message))
            _consoleViewModel.WriteLine(message, LogLevel.Warning);
        
        if (toFile && _serilogLogger != null)
            _serilogLogger.Warning(message);
    }

    public void Error(string message, bool toFile = true)
    {
        if (ShouldShowOnUI(message))
            _consoleViewModel.WriteLine(message, LogLevel.Error);
        
        if (toFile && _serilogLogger != null)
            _serilogLogger.Error(message);
    }

    public void Exception(string message, System.Exception ex, bool toFile = true)
    {
        var fullMessage = $"{message}: {ex.Message}";
        if (ShouldShowOnUI(fullMessage))
            _consoleViewModel.WriteLine(fullMessage, LogLevel.Error);
        
        if (toFile && _serilogLogger != null)
            _serilogLogger.Error(ex, message);
    }

    public void Debug(string message, bool toFile = true)
    {
#if DEBUG
        if (_isDebugEnabled)
        {
            if (ShouldShowOnUI(message))
                _consoleViewModel.WriteLine($"[DEBUG] {message}", LogLevel.Information);
            
            if (toFile && _serilogLogger != null)
                _serilogLogger.Debug(message);
        }
#endif
    }
}

/// <summary>
/// 複合 Disposable，用於同時釋放多個資源
/// </summary>
internal class CompositeDisposable : IDisposable
{
    private readonly IDisposable[] _disposables;
    private bool _disposed;

    public CompositeDisposable(params IDisposable[] disposables)
    {
        _disposables = disposables;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            foreach (var disposable in _disposables)
            {
                disposable?.Dispose();
            }
            _disposed = true;
        }
    }
}
