using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using System;
using System.Threading.Tasks;
using System.Windows.Media;

namespace GmtTestTool.ViewModels
{
    public partial class GpioPinViewModel : ObservableObject
    {
        private readonly IMcuService? _mcuService;
        private readonly ILogger? _logger;
        private bool _isUpdatingFromRead = false;
        internal bool _isSettingProgrammatically = false;

        // Port map for display
        public static readonly string[] PortMap = new[] { "PA", "PB", "PC", "PD", "PE", "PF", "PG", "PH" };
        public static readonly string[] ModeMap = new[] { "Input Floating", "Input Pull-Up", "Input Pull-Down", "Output Push-Pull", "Output Open-Drain", "AF Push-Pull", "AF Open-Drain" };

        public GpioPinViewModel(IMcuService? mcuService = null, ILogger? logger = null)
        {
            _mcuService = mcuService;
            _logger = logger;
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PinName))]
        private int _port;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PinName))]
        private int _pin;

        [ObservableProperty]
        private int _index;

        [ObservableProperty]
        private string _name = "";

        [ObservableProperty]
        private string _tag = "";

        [ObservableProperty]
        private int _mode = 0;

        [ObservableProperty]
        private bool _isInput = true;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StatusColor))]
        private bool? _value = false;

        public string PinName => $"[{PortMap[Port]}{Pin:D2}]";

        public Brush StatusColor => Value == true ? Brushes.LightGreen : Brushes.LightGray;

        partial void OnModeChanged(int value)
        {
            if (value < 3)
            {
                IsInput = true;
                Value = null;
            }
            else
            {
                IsInput = false;
                Value = false;
            }
        }

        partial void OnValueChanged(bool? value)
        {
            if (_isUpdatingFromRead || _isSettingProgrammatically || IsInput) return;

            // Fire and forget write to keep UI responsive
            WriteAsync().ConfigureAwait(false);
        }

        [RelayCommand]
        public async Task ReadAsync()
        {
            if (_mcuService == null) return;

            try
            {
                bool? result = await _mcuService.ReadGpioPinAsync(Port, Pin);
                if (result.HasValue)
                {
                    _isUpdatingFromRead = true;
                    Value = result.Value;
                    _isUpdatingFromRead = false;
                    _logger?.Debug($"Read GPIO {Name} ({PinName}): {Value}");
                }
            }
            catch (Exception ex)
            {
                _logger?.Error($"Read GPIO failed: {ex.Message}");
            }
            finally
            {
                _isUpdatingFromRead = false;
            }
        }

        [RelayCommand]
        public async Task ToggleAsync()
        {
            if (_mcuService == null || IsInput) return;

            try
            {
                await _mcuService.ToggleGpioPinAsync(Port, Pin);
                _isUpdatingFromRead = true;
                Value = !(Value ?? false);
                _isUpdatingFromRead = false;
                _logger?.Debug($"Toggle GPIO {Name} ({PinName}): {Value}");
            }
            catch (Exception ex)
            {
                _logger?.Error($"Toggle GPIO failed: {ex.Message}");
            }
            finally
            {
                _isUpdatingFromRead = false;
            }
        }

        public async Task WriteAsync()
        {
            if (_mcuService == null || IsInput || Value == null) return;

            try
            {
                await _mcuService.SetGpioPinAsync(Port, Pin, Value.Value ? 1 : 0);
                _logger?.Debug($"Write GPIO {Name} ({PinName}): {Value}");
            }
            catch (Exception ex)
            {
                _logger?.Error($"Write GPIO failed: {ex.Message}");
            }
        }

        public async Task SetModeAsync()
        {
            if (_mcuService == null) return;

            int initialState = (Value == true) ? 1 : 0;
            await _mcuService.SetGpioModeAsync(Port, Pin, Mode, initialState);
            _logger?.Information($"Set GPIO Mode {Name} ({PinName}): {ModeMap[Mode]}");
        }
    }
}
