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
        private readonly ILogger _logger;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private string _statusMessage = "Ready";

        // PGM Parameters
        [ObservableProperty] private int _pgmMode = 1; // 1: New
        [ObservableProperty] private uint _pgmBaud = 9600;
        [ObservableProperty] private int _pgmHigh = 10;
        [ObservableProperty] private int _pgmLow = 10;
        [ObservableProperty] private int _pgmRetry = 3;
        [ObservableProperty] private int _pgmTimeout = 100;
        [ObservableProperty] private uint _pgmFreq = 1000;
        [ObservableProperty] private int _pgmDuty = 50;
        [ObservableProperty] private int _pgmDur = 20;
        [ObservableProperty] private int _pgmExitOnError = 1;

        // Register Parameters
        [ObservableProperty] private string _regAddr = "00";
        [ObservableProperty] private string _regData = "00";
        [ObservableProperty] private string _blindByte = "00";

        // WDT
        [ObservableProperty] private string _wdtTimeout = "FF";

        public MxxxxApiTestViewModel(IMxxxxProtocolService mxxxxService, ILogger logger)
        {
            _mxxxxService = mxxxxService;
            _logger = logger;
        }

        [RelayCommand]
        private async Task EnterPgmAsync()
        {
            IsBusy = true;
            StatusMessage = "Entering PGM Mode...";
            try
            {
                bool success = await _mxxxxService.EnterProgrammingModeAsync(
                    PgmMode, PgmBaud, PgmHigh, PgmLow, PgmRetry, 
                    PgmTimeout, PgmFreq, PgmDuty, PgmDur, PgmExitOnError);
                
                StatusMessage = success ? "PGM Mode Success (ACK)" : "PGM Mode Failed (NACK)";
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
    }
}
