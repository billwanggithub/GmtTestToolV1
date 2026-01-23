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
    public partial class G8202lViewModel : SpecificChipViewModelBase, IDisposable
    {
        public override string ChipName => "G8202L";
        private readonly ILogger _logger;
        private readonly II2cService _i2cService;
        private readonly IMcuService _mcuService;
        private readonly IOperationModeService _operationModeService;

        [ObservableProperty]
        private bool _isBackdoorControlsVisible;

        [ObservableProperty]
        private string _backDoorStatus = "Unknown";

        [ObservableProperty]
        private Brush _backDoorStatusColor = Brushes.Gray;

        /// <summary>
        /// Pattern Generator 的 ViewModel (只在 BackDoor 模式下可見)
        /// </summary>
        public PatternGeneratorViewModel PatternGenerator { get; }

        public G8202lViewModel(
            ILogger logger,
            II2cService i2cService,
            IMcuService mcuService,
            PatternGeneratorViewModel patternGeneratorViewModel,
            IOperationModeService operationModeService)
        {
            _logger = logger;
            _i2cService = i2cService;
            _mcuService = mcuService;
            PatternGenerator = patternGeneratorViewModel;
            _operationModeService = operationModeService;

            // Initial state
            IsBackdoorControlsVisible = _operationModeService.CurrentMode != Models.OperationMode.UserMode;
            _operationModeService.PropertyChanged += OnOperationModeChanged;

            _logger.Information($"[G8202L] ViewModel initialized. Mode: {_operationModeService.CurrentMode}, IsBackdoorControlsVisible: {IsBackdoorControlsVisible}");
        }

        private void OnOperationModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
            {
                IsBackdoorControlsVisible = _operationModeService.CurrentMode != Models.OperationMode.UserMode;
            }
        }

        [RelayCommand]
        private async Task EnterBackDoor()
        {
            try
            {
                _logger.Information("[G8202L] Entering BackDoor Mode...");

                // G8202L: Enable EN_PWR (GPIO Port 1, Pin 2)
                _logger.Information("[G8202L] Setting EN_PWR = High");
                await _mcuService.SetGpioPinAsync(1, 2, 1);
                await Task.Delay(100); // 延遲確保電源穩定

                // Address logic: Dynamic from Loaded Chip, fallback to 0x72 (7-bit) -> 0xE4 (8-bit)
                byte deviceAddress = GetI2cAddress(0x72);

                // Step 1: Write 0x0A to 0x80
                // G8202L specific sequence from doc:
                // Write 0x0A to Register 0x80
                bool step1 = await _i2cService.WriteBytesAsync(deviceAddress, 0x80, new byte[] { 0x0A });
                if (!step1)
                {
                    UpdateStatus("NACK (Step 1)", Brushes.Red);
                    _logger.Error("[G8202L] Enter BackDoor Failed (Write 0x80 = 0x0A)");
                    return;
                }

                await Task.Delay(50);

                // Step 2: Write 0xCE to 0x81
                bool step2 = await _i2cService.WriteBytesAsync(deviceAddress, 0x81, new byte[] { 0xCE });
                if (!step2)
                {
                    UpdateStatus("NACK (Step 2)", Brushes.Red);
                    _logger.Error("[G8202L] Enter BackDoor Failed (Write 0x81 = 0xCE)");
                    return;
                }

                await Task.Delay(50);

                // Step 4: Verify Backdoor Register Read/Write Functionality
                // Step 4a: Read Original Value of Register 0x83
                byte[] originalData = await _i2cService.ReadBytesAsync(deviceAddress, 0x83, 1);
                if (originalData == null || originalData.Length == 0)
                {
                    UpdateStatus("Read Failed (Step 4a)", Brushes.Red);
                    _logger.Error("[G8202L] Verification Failed (Could not read 0x83)");
                    return;
                }
                byte originalValue = originalData[0];

                // Step 4b: Write 0xFF to Register 0x83
                bool step4b = await _i2cService.WriteBytesAsync(deviceAddress, 0x83, new byte[] { 0xFF });
                if (!step4b)
                {
                    UpdateStatus("NACK (Step 4b)", Brushes.Red);
                    _logger.Error("[G8202L] Verification Failed (Write 0x83 = 0xFF)");
                    return;
                }

                // Step 4c: Read back and verify 0xFF
                byte[] verifyData = await _i2cService.ReadBytesAsync(deviceAddress, 0x83, 1);
                bool verified = verifyData != null && verifyData.Length > 0 && verifyData[0] == 0xFF;

                // Step 4d: Restore original value
                bool restored = await _i2cService.WriteBytesAsync(deviceAddress, 0x83, new byte[] { originalValue });

                if (!verified)
                {
                    UpdateStatus("Verify Failed", Brushes.Red);
                    _logger.Error($"[G8202L] Verification Failed (Expected 0xFF, Got 0x{(verifyData?.FirstOrDefault() ?? 0):X2})");
                    return;
                }

                if (!restored)
                {
                    _logger.Warning("[G8202L] Could not restore original value of 0x83.");
                }

                UpdateStatus("BackDoor", Brushes.Blue);
                _logger.Information("[G8202L] Enter BackDoor Mode Success");
            }
            catch (Exception ex)
            {
                _logger.Error($"[G8202L] Enter BackDoor Exception: {ex.Message}");
                UpdateStatus("Error", Brushes.Red);
            }
            finally
            {
                // Ensure EN_PWR is set back to Low at the end
                _logger.Information("[G8202L] Setting EN_PWR = Low");
                await _mcuService.SetGpioPinAsync(1, 2, 0);
            }
        }

        [RelayCommand]
        private async Task ExitBackDoor()
        {
            try
            {
                _logger.Information("[G8202L] Exiting BackDoor Mode...");

                byte deviceAddress = GetI2cAddress(0x72);

                // Exit: Write 0x00 to 0x80
                bool result = await _i2cService.WriteBytesAsync(deviceAddress, 0x80, new byte[] { 0x00 });

                // Disable EN_PWR (GPIO Port 1, Pin 2)
                _logger.Information("[G8202L] Setting EN_PWR = Low");
                await _mcuService.SetGpioPinAsync(1, 2, 0);
                if (!result)
                {
                    UpdateStatus("NACK", Brushes.Red);
                    _logger.Error("[G8202L] Exit BackDoor Failed");
                    return;
                }

                UpdateStatus("General", Brushes.Green);
                _logger.Information("[G8202L] Exit BackDoor Mode Success");
            }
            catch (Exception ex)
            {
                _logger.Error($"[G8202L] Exit BackDoor Exception: {ex.Message}");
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
                    _logger.Warning($"[G8202L] Failed to parse chip address '{RegisterView.SelectedChip.Address}': {ex.Message}. Using default.");
                }
            }
            return (byte)(defaultAddress7Bit << 1);
        }

        private void UpdateStatus(string status, Brush color)
        {
            BackDoorStatus = status;
            BackDoorStatusColor = color;
        }

        public void Dispose()
        {
            if (_operationModeService != null)
                _operationModeService.PropertyChanged -= OnOperationModeChanged;
            _logger.Information("[G8202L] Disposing...");
        }
    }
}
