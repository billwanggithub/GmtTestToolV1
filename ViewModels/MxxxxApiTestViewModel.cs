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

        [ObservableProperty]
        private ProgrammingModeViewModel _pgmViewModel;

        // PWM Parameters
        [ObservableProperty] private int _pwmIndex = 0;
        [ObservableProperty] private int _pwmChannel = 0;
        [ObservableProperty] private decimal _pwmFreq = 1000;
        [ObservableProperty] private decimal _pwmDuty = 50;
        [ObservableProperty] private bool _useFullInit = true;

        // Register Parameters (DEPRECATED - for reference only)
        [ObservableProperty] private string _regAddr = "00";
        [ObservableProperty] private string _regData = "00";
        // [ObservableProperty] private string _blindByte = "00";  // REMOVED: Blind write API deprecated

        // WDT (DEPRECATED - for reference only)
        [ObservableProperty] private string _wdtTimeout = "FF";

        public MxxxxApiTestViewModel(
            IMxxxxProtocolService mxxxxService, 
            IMcuService mcuService, 
            ILogger logger,
            ProgrammingModeViewModel pgmViewModel)
        {
            _mxxxxService = mxxxxService;
            _mcuService = mcuService;
            _logger = logger;
            PgmViewModel = pgmViewModel;

            // Optional: Link busy/status if needed, or let them be independent
            // For now, let's keep them independent or have the sub-VM manage its own.
        }

        // DEPRECATED: M8XXX:write command removed - use A0 command via UART instead
        // [RelayCommand]
        // private Task WriteRegAsync() => RunAsync(async () =>
        // {
        //     byte addr = Convert.ToByte(RegAddr, 16);
        //     byte data = Convert.ToByte(RegData, 16);
        //     // Use UartOverHidService.WriteRegisterAsync (A0 command) instead
        //     StatusMessage = $"DEPRECATED: Use A0 command";
        // });

        // DEPRECATED: M8XXX:read command removed - use A2 command via UART instead
        // [RelayCommand]
        // private Task ReadRegAsync() => RunAsync(async () =>
        // {
        //     byte addr = Convert.ToByte(RegAddr, 16);
        //     // Use UartOverHidService.ReadRegisterAsync (A2 command) instead
        //     StatusMessage = $"DEPRECATED: Use A2 command";
        // });

        // DEPRECATED: M8XXX:bwrite command removed - use A0 command via UART instead
        // [RelayCommand]
        // private Task BlindWriteAsync() => RunAsync(async () =>
        // {
        //     byte data = Convert.ToByte(BlindByte, 16);
        //     // Use direct UART command instead
        //     StatusMessage = $"DEPRECATED: Use direct UART command";
        // });

        [RelayCommand]
        private Task GetConfigAsync() => RunAsync(async () =>
        {
            var data = await _mxxxxService.GetConfigAsync();
            StatusMessage = $"Config received: {data.Length} bytes. Check logs for details.";
            _logger.Information($"Received config data: {BitConverter.ToString(data)}");
        });

        [RelayCommand]
        private Task SaveConfigAsync() => RunAsync(async () =>
        {
            bool success = await _mxxxxService.SaveConfigAsync();
            StatusMessage = success ? "Save Config Success (ACK)" : "Save Config Failed (NACK)";
        });

        // DEPRECATED: M8XXX:wdt:set command removed - use A4 command via UART instead
        // [RelayCommand]
        // private Task SetWdtAsync() => RunAsync(async () =>
        // {
        //     int timeout = Convert.ToInt32(WdtTimeout, 16);
        //     // Use A4 watchdog reset command via UART:setb instead
        //     StatusMessage = $"DEPRECATED: Use A4 command";
        // });

        [RelayCommand]
        private Task CreateTaskAsync() => RunAsync(() => _mxxxxService.CreateTaskAsync());

        [RelayCommand]
        private Task DeleteTaskAsync() => RunAsync(() => _mxxxxService.DeleteTaskAsync());

        [RelayCommand]
        private Task InitTaskAsync() => RunAsync(() => _mxxxxService.InitializeTaskAsync());

        [RelayCommand]
        private Task InitGpioAsync() => RunAsync(() => _mxxxxService.InitializeGpioAsync());

        [RelayCommand]
        private Task InitPwmAsync() => RunAsync(async () =>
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
        });

        [RelayCommand]
        private Task SetPwmAsync() => RunAsync(async () =>
        {
            await _mcuService.SetPwmAsync(PwmIndex, 0, PwmFreq, PwmDuty);
            StatusMessage = $"PWM:set:{PwmIndex}:{PwmDuty}:{PwmFreq} sent";
        });

        private async Task RunAsync(Func<Task> action)
        {
            if (!_mxxxxService.IsConnected)
            {
                StatusMessage = "Error: HID Device not connected!";
                return;
            }

            IsBusy = true;
            try
            {
                await action();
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
    }
}
