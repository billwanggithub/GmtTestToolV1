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

    public partial class OperationModeService : ObservableObject, IOperationModeService
    {
        private readonly ILogger _logger;
        private const string RegistryPath = @"Software\GmtTestTool";

        [ObservableProperty]
        private OperationMode _currentMode;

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

        partial void OnCurrentModeChanged(OperationMode value)
        {
            SaveToRegistry(value);
            _logger.Information($"Operation Mode changed to: {value}");
        }

        private void LoadFromRegistry()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegistryPath);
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
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RegistryPath);
                key?.SetValue("OperationMode", (int)mode);
            }
            catch (System.Exception ex)
            {
                _logger.Error($"Failed to save OperationMode: {ex.Message}");
            }
        }
    }
}
