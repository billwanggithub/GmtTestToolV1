using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using System;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class ProgrammingModeViewModel : ObservableObject
    {
        private readonly IMxxxxProtocolService _mxxxxService;
        private readonly ILogger _logger;

        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _statusMessage = "Ready";

        // PGM Parameters
        [ObservableProperty] private string _pgmPattern = "modern";
        [ObservableProperty] private bool _pgmCascadable = false;
        [ObservableProperty] private uint _pgmBaud = 115200;
        [ObservableProperty] private int _pgmHigh = 1;
        [ObservableProperty] private int _pgmLow = 0;
        [ObservableProperty] private int _pgmRetry = 3;
        [ObservableProperty] private int _pgmTimeout = 1000;
        [ObservableProperty] private uint _pgmFreq = 1000;
        [ObservableProperty] private int _pgmDuty = 50;
        [ObservableProperty] private int _pgmDur = 100;
        [ObservableProperty] private int _pgmExitOnError = 0;

        public string[] AvailablePatterns => new[] { "legacy", "modern", "cascade" };

        public ProgrammingModeViewModel(IMxxxxProtocolService mxxxxService, ILogger logger)
        {
            _mxxxxService = mxxxxService;
            _logger = logger;
        }

        [RelayCommand]
        private async Task EnterPgmAsync()
        {
            if (!EnsureConnected()) return;

            IsBusy = true;
            StatusMessage = "Entering PGM Mode...";
            try
            {
                int modeInt = PgmPattern.ToLower() switch
                {
                    "legacy" => 0,
                    "modern" => 1,
                    "cascade" => 2,
                    _ => 1
                };

                bool success = await _mxxxxService.EnterProgrammingModeAsync(
                    modeInt, PgmBaud, PgmHigh, PgmLow, PgmRetry, 
                    PgmTimeout, PgmFreq, PgmDuty, PgmDur, PgmExitOnError);
                
                StatusMessage = success ? $"PGM Mode Success (ACK) - {PgmPattern.ToUpper()}" : $"PGM Mode Failed (NACK) - {PgmPattern.ToUpper()}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
                _logger.Error(StatusMessage);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task ExitPgmAsync()
        {
            IsBusy = true;
            try
            {
                await _mxxxxService.ExitProgrammingModeAsync();
                StatusMessage = "PGM Exit Command Sent";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task ExitModeAndInitPwmAsync()
        {
            IsBusy = true;
            try
            {
                await _mxxxxService.ExitModeAndInitPwmAsync();
                StatusMessage = "Exit Mode & Init PWM Command Sent";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private bool EnsureConnected()
        {
            if (!_mxxxxService.IsConnected)
            {
                StatusMessage = "Error: HID Device not connected!";
                CustomMessageBox.Show("HID Device not connected! Please connect and try again.", "Connection Error", MsgBoxButton.OK, MsgBoxImage.Warning);
                return false;
            }
            return true;
        }
    }
}
