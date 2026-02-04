using GmtTestTool.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;

namespace GmtTestTool.Services
{
    public interface IOperationModeService : INotifyPropertyChanged
    {
        OperationMode CurrentMode { get; set; }
        string ModeStatusText { get; }
    }

    public class OperationModeService : ObservableObject, IOperationModeService
    {
        private readonly ILogger _logger;
        private readonly IRegistryCacheService _registryCache;

        private OperationMode _currentMode;
        public OperationMode CurrentMode
        {
            get => _currentMode;
            set
            {
                if (SetProperty(ref _currentMode, value))
                {
                    _registryCache.SetValue("OperationMode", (int)value);

                    // 使用 try-catch 避免 Logger 循環相依問題
                    try
                    {
                        _logger.Debug($"[OperationModeService] CurrentMode 變更: {value} (儲存到 Registry)");
                        _logger.Information($"[OperationModeService] Operation Mode changed to: {value}");
                    }
                    catch
                    {
                        _logger.Debug($"[OperationModeService] Logger 不可用，跳過日誌記錄");
                    }

                    if (_logger is LoggerService loggerService)
                    {
                        loggerService.SetDebugEnabled(value == OperationMode.EngineeringMode);
                    }

                    OnPropertyChanged(nameof(ModeStatusText));
                }
            }
        }

        public OperationModeService(ILogger logger, IRegistryCacheService registryCache)
        {
            _logger = logger;
            _registryCache = registryCache;

            // 從快取載入模式
            int modeInt = _registryCache.GetValue("OperationMode", (int)OperationMode.UserMode);
            _currentMode = System.Enum.IsDefined(typeof(OperationMode), modeInt)
                ? (OperationMode)modeInt
                : OperationMode.UserMode;

            // 記錄載入的模式（使用 try-catch 避免循環相依）
            try
            {
                _logger.Debug($"[OperationModeService] 從 Registry 載入模式: modeInt={modeInt}, CurrentMode={_currentMode}");
            }
            catch
            {
                // Logger 可能還未完全初始化，靜默失敗
            }

            if (_logger is LoggerService loggerService)
            {
                loggerService.SetDebugEnabled(CurrentMode == OperationMode.EngineeringMode);
            }
        }

        public string ModeStatusText => CurrentMode switch
        {
            OperationMode.BackDoorMode => "BackDoor Mode",
            OperationMode.EngineeringMode => "Engineering Mode",
            _ => string.Empty
        };
    }
}
