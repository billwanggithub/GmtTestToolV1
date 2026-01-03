using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using System.Threading.Tasks;
using System.Windows.Media;

namespace GmtTestTool.ViewModels
{
    public partial class GpioPinViewModel : ObservableObject
    {
        private readonly IMcuService? _mcuService;
        private readonly ILogger? _logger;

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

        [RelayCommand]
        private async Task ToggleValue()
        {
            if (IsInput || _mcuService == null) return;

            bool newValue = !(Value ?? false);
            Value = newValue;
            
            await _mcuService.SetGpioPinAsync(Port, Pin, newValue ? 1 : 0);
            _logger?.Debug($"Set GPIO {Name} ({PinName}) to {newValue}");
        }

        [RelayCommand]
        public async Task ReadAsync()
        {
            if (_mcuService == null) return;

            bool? result = await _mcuService.ReadGpioPinAsync(Port, Pin);
            if (result.HasValue)
            {
                Value = result.Value;
                _logger?.Debug($"Read GPIO {Name} ({PinName}): {Value}");
            }
        }

        public async Task WriteAsync()
        {
            if (_mcuService == null || IsInput || Value == null) return;

            await _mcuService.SetGpioPinAsync(Port, Pin, Value.Value ? 1 : 0);
            _logger?.Debug($"Write GPIO {Name} ({PinName}): {Value}");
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
