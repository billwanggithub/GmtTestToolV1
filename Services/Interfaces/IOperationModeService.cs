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
                    _logger.Information($"Operation Mode changed to: {value}");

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
