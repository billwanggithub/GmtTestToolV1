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
        // private const string RegistryPath = @"Software\GmtTestTool"; // Use GlobalConstants.RegistryPath instead

        private OperationMode _currentMode;
        public OperationMode CurrentMode
        {
            get => _currentMode;
            set
            {
                if (SetProperty(ref _currentMode, value))
                {
                    // 原 OnCurrentModeChanged 钩子逻辑
                    SaveToRegistry(value);
                    _logger.Information($"Operation Mode changed to: {value}");

                    // 通知 ModeStatusText 也需要更新
                    OnPropertyChanged(nameof(ModeStatusText));
                }
            }
        }

        public OperationModeService(ILogger logger)
        {
            _logger = logger;
            LoadFromRegistry();
        }

        public string ModeStatusText => CurrentMode switch
        {
            OperationMode.BackDoorMode => "BackDoor Mode",
            OperationMode.EngineeringMode => "Engineering Mode",
            _ => string.Empty
        };

        private void LoadFromRegistry()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath);
                if (key?.GetValue("OperationMode") is int modeInt && System.Enum.IsDefined(typeof(OperationMode), modeInt))
                {
                    CurrentMode = (OperationMode)modeInt;
                }
                else
                {
                    CurrentMode = OperationMode.UserMode;
                }
            }
            catch (System.Exception ex)
            {
                _logger.Error($"Failed to load OperationMode: {ex.Message}");
                CurrentMode = OperationMode.UserMode;
            }
        }

        private void SaveToRegistry(OperationMode mode)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath);
                key?.SetValue("OperationMode", (int)mode);
            }
            catch (System.Exception ex)
            {
                _logger.Error($"Failed to save OperationMode: {ex.Message}");
            }
        }
    }
}
