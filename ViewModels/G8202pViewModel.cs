using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Helpers;
// using GmtTestTool.Services; // Removed duplicate
using System;
using System.Threading.Tasks;
using System.Windows.Media;

namespace GmtTestTool.ViewModels
{
    public partial class G8202pViewModel : SpecificChipViewModelBase, IDisposable
    {
        public override string ChipName => "G8202P";
        private readonly ILogger _logger;
        private readonly II2cService _i2cService;

        [ObservableProperty]
        private string _backDoorStatus = "Unknown";

        [ObservableProperty]
        private Brush _backDoorStatusColor = Brushes.Gray;

        public G8202pViewModel(ILogger logger, II2cService i2cService)
        {
            _logger = logger;
            _i2cService = i2cService;
            _logger.Information("[G8202P] ViewModel initialized.");
        }

        [RelayCommand]
        private async Task EnterBackDoor()
        {
            try
            {
                _logger.Information("[G8202P] Entering BackDoor Mode...");
                
                // Address logic: Dynamic from Loaded Chip, fallback to 0x48 (7-bit) -> 0x90 (8-bit)
                byte deviceAddress = GetI2cAddress(0x48);
                byte targetRegister = 0xF0;

                // Step 1: Write 0xAB to 0xF0
                bool step1 = await _i2cService.WriteBytesAsync(deviceAddress, targetRegister, new byte[] { 0xAB });
                if (!step1)
                {
                    UpdateStatus("NACK (Step 1)", Brushes.Red);
                    _logger.Error("[G8202P] Enter BackDoor Failed at Step 1 (Write 0xAB)");
                    return;
                }

                await Task.Delay(50);

                // Step 2: Write 0xBA to 0xF0
                bool step2 = await _i2cService.WriteBytesAsync(deviceAddress, targetRegister, new byte[] { 0xBA });
                if (!step2)
                {
                    UpdateStatus("NACK (Step 2)", Brushes.Red);
                    _logger.Error("[G8202P] Enter BackDoor Failed at Step 2 (Write 0xBA)");
                    return;
                }

                UpdateStatus("BackDoor", Brushes.Blue);
                _logger.Information("[G8202P] Enter BackDoor Mode Success");
            }
            catch (Exception ex)
            {
                _logger.Error($"[G8202P] Enter BackDoor Exception: {ex.Message}");
                UpdateStatus("Error", Brushes.Red);
            }
        }

        [RelayCommand]
        private async Task ExitBackDoor()
        {
            try
            {
                _logger.Information("[G8202P] Exiting BackDoor Mode...");

                byte deviceAddress = GetI2cAddress(0x48);
                byte targetRegister = 0xF0;

                // Step 1: Write 0x00 to 0xF0
                bool step1 = await _i2cService.WriteBytesAsync(deviceAddress, targetRegister, new byte[] { 0x00 });
                if (!step1)
                {
                    UpdateStatus("NACK", Brushes.Red);
                    _logger.Error("[G8202P] Exit BackDoor Failed");
                    return;
                }

                UpdateStatus("General", Brushes.Green);
                _logger.Information("[G8202P] Exit BackDoor Mode Success");
            }
            catch (Exception ex)
            {
                _logger.Error($"[G8202P] Exit BackDoor Exception: {ex.Message}");
                UpdateStatus("Error", Brushes.Red);
            }
        }

        private byte GetI2cAddress(byte defaultAddress7Bit)
        {
            if (RegisterView?.SelectedChip != null && !string.IsNullOrEmpty(RegisterView.SelectedChip.Address))
            {
                try
                {
                    string addrStr = RegisterView.SelectedChip.Address.Replace("0x", "", StringComparison.OrdinalIgnoreCase);
                    byte addr = Convert.ToByte(addrStr, 16);
                    if (!RegisterView.SelectedChip.Is8BitAddress)
                    {
                        return (byte)(addr << 1);
                    }
                    return addr;
                }
                catch (Exception ex)
                {
                    _logger.Warning($"[G8202P] Failed to parse chip address '{RegisterView.SelectedChip.Address}': {ex.Message}. Using default.");
                }
            }
            return (byte)(defaultAddress7Bit << 1);
        }

        private void UpdateStatus(string status, Brush color)
        {
            BackDoorStatus = status;
            BackDoorStatusColor = color;
        }

        public void Dispose() => _logger.Information("[G8202P] Disposing...");
    }
}
