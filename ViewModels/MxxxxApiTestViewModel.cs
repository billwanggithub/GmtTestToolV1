using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class MxxxxApiTestViewModel : ObservableObject
    {
        private readonly IMxxxxProtocolService _mxxxxService;
        private readonly IMcuService _mcuService;
        private readonly ILogger _logger;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private string _statusMessage = "Ready";

        // PWM Parameters
        [ObservableProperty] private int _pwmIndex = 0;
        [ObservableProperty] private int _pwmChannel = 0;
        [ObservableProperty] private decimal _pwmFreq = 1000;
        [ObservableProperty] private decimal _pwmDuty = 50;
        [ObservableProperty] private bool _useFullInit = true;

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

        // Register Parameters
        [ObservableProperty] private string _regAddr = "00";
        [ObservableProperty] private string _regData = "00";
        [ObservableProperty] private string _blindByte = "00";

        // WDT
        [ObservableProperty] private string _wdtTimeout = "FF";

        public MxxxxApiTestViewModel(IMxxxxProtocolService mxxxxService, IMcuService mcuService, ILogger logger)
        {
            _mxxxxService = mxxxxService;
            _mcuService = mcuService;
            _logger = logger;
        }

        [RelayCommand]
        private async Task EnterPgmAsync()
        {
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

        [RelayCommand]
        private async Task WriteRegAsync()
        {
            try
            {
                byte addr = Convert.ToByte(RegAddr, 16);
                byte data = Convert.ToByte(RegData, 16);
                await _mxxxxService.WriteByteAsync(addr, data);
                StatusMessage = $"Write 0x{addr:X2} = 0x{data:X2} sent";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Write Error: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ReadRegAsync()
        {
            try
            {
                byte addr = Convert.ToByte(RegAddr, 16);
                await _mxxxxService.ReadByteAsync(addr);
                StatusMessage = $"Read 0x{addr:X2} command sent (Check Console for value)";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Read Error: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task BlindWriteAsync()
        {
            try
            {
                byte data = Convert.ToByte(BlindByte, 16);
                await _mxxxxService.BlindWriteAsync(data);
                StatusMessage = $"Blind Write 0x{data:X2} sent";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Blind Write Error: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task GetConfigAsync()
        {
            IsBusy = true;
            try
            {
                var data = await _mxxxxService.GetConfigAsync();
                StatusMessage = $"Config received: {data.Length} bytes. Check logs for details.";
                _logger.Information($"Received config data: {BitConverter.ToString(data)}");
            }
            catch (Exception ex)
            {
                StatusMessage = $"GetConfig Error: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task SaveConfigAsync()
        {
            IsBusy = true;
            try
            {
                bool success = await _mxxxxService.SaveConfigAsync();
                StatusMessage = success ? "Save Config Success (ACK)" : "Save Config Failed (NACK)";
            }
            catch (Exception ex)
            {
                StatusMessage = $"SaveConfig Error: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task SetWdtAsync()
        {
            try
            {
                int timeout = Convert.ToInt32(WdtTimeout, 16);
                await _mxxxxService.SetWatchdogTimerAsync(timeout);
                StatusMessage = $"WDT set to 0x{timeout:X2}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"WDT Error: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task CreateTaskAsync() => await _mxxxxService.CreateTaskAsync();

        [RelayCommand]
        private async Task DeleteTaskAsync() => await _mxxxxService.DeleteTaskAsync();

        [RelayCommand]
        private async Task InitTaskAsync() => await _mxxxxService.InitializeTaskAsync();

        [RelayCommand]
        private async Task InitGpioAsync() => await _mxxxxService.InitializeGpioAsync();

        [RelayCommand]
        private async Task InitPwmAsync()
        {
            try
            {
                if (UseFullInit)
                {
                    await _mcuService.InitPwmAsync(PwmIndex, PwmChannel, PwmFreq, PwmDuty);
                    StatusMessage = $"PWM:init:{PwmIndex}:{PwmChannel}:{PwmDuty}:{PwmFreq} sent";
                }
                else
                {
                    await _mcuService.InitPwmAsync(PwmIndex);
                    StatusMessage = $"PWM:init:{PwmIndex} sent (Default)";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"PWM Init Error: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task SetPwmAsync()
        {
            try
            {
                // SetPwm uses Channel=0 internally as the command format is PWM:set:index:duty:freq
                await _mcuService.SetPwmAsync(PwmIndex, 0, PwmFreq, PwmDuty);
                StatusMessage = $"PWM:set:{PwmIndex}:{PwmDuty}:{PwmFreq} sent";
            }
            catch (Exception ex)
            {
                StatusMessage = $"PWM Set Error: {ex.Message}";
            }
        }
    }
}
