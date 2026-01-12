using System;
using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels
{
    public partial class UartCdcViewModel : ObservableObject, IDisposable
    {
        private readonly UartOverCdcService _uartService;
        private readonly ILogger _logger;

        [ObservableProperty]
        private ObservableCollection<string> _availablePorts = new ObservableCollection<string>();

        [ObservableProperty]
        private string _selectedPort;

        [ObservableProperty]
        private int _baudRate = 9600;

        [ObservableProperty]
        private bool _isConnected;

        [ObservableProperty]
        private string _receivedContent = "";

        [ObservableProperty]
        private bool _isAutoMode = true;

        [ObservableProperty]
        private bool _isDtrEnabled = false;

        [ObservableProperty]
        private string _displayFormat = "String"; // "String" or "HEX"

        [ObservableProperty]
        private string _statusMessage = "準備就緒";

        [ObservableProperty]
        private SolidColorBrush _statusColor = Brushes.Gray;

        [ObservableProperty]
        private string _sendContent = "";

        public ObservableCollection<string> DisplayFormats { get; } = new ObservableCollection<string> { "String", "HEX" };
        public ObservableCollection<int> BaudRates { get; } = new ObservableCollection<int> { 9600, 19200, 38400, 57600, 115200 };

        public UartCdcViewModel(UartOverCdcService uartService, ILogger logger)
        {
            _uartService = uartService ?? throw new ArgumentNullException(nameof(uartService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            _uartService.DataReceived += OnDataReceived;
            RefreshPorts();
        }

        [RelayCommand]
        private void RefreshPorts()
        {
            var ports = SerialPort.GetPortNames();
            AvailablePorts.Clear();
            foreach (var p in ports) AvailablePorts.Add(p);
            if (AvailablePorts.Any()) SelectedPort = AvailablePorts.First();
        }

        [RelayCommand]
        private async Task ToggleConnectionAsync()
        {
            if (IsConnected)
            {
                await _uartService.DisconnectAsync();
                IsConnected = false;
                StatusMessage = "已中斷連線";
                StatusColor = Brushes.Gray;
            }
            else
            {
                if (string.IsNullOrEmpty(SelectedPort)) return;
                bool success = await _uartService.ConnectAsync(SelectedPort, BaudRate);
                if (success)
                {
                    IsConnected = true;
                    _uartService.IsAutoReadEnabled = IsAutoMode;
                    StatusMessage = $"已連線至 {SelectedPort}";
                    StatusColor = Brushes.Green;
                }
                else
                {
                    StatusMessage = "連線失敗";
                    StatusColor = Brushes.Red;
                }
            }
        }

        [RelayCommand]
        private async Task SendAsync()
        {
            if (!IsConnected || string.IsNullOrEmpty(SendContent)) return;

            try
            {
                await _uartService.SendRawDataAsync(SendContent);
                _logger.Debug($"CDC 發送: {SendContent}");
            }
            catch (Exception ex)
            {
                StatusMessage = $"發送失敗: {ex.Message}";
                StatusColor = Brushes.Red;
            }
        }

        [RelayCommand]
        private async Task ManualReadAsync()
        {
            if (!IsConnected || IsAutoMode) return;

            var data = await _uartService.ReadManualAsync();
            if (data.Any())
            {
                AppendContent(data);
            }
        }

        [RelayCommand]
        private void ClearMonitor()
        {
            ReceivedContent = "";
        }

        [RelayCommand]
        private async Task SetDtrAsync()
        {
            if (_uartService != null)
            {
                await _uartService.SetDtrAsync(IsDtrEnabled);
            }
        }

        partial void OnIsDtrEnabledChanged(bool value)
        {
            _ = SetDtrAsync();
        }

        partial void OnIsAutoModeChanged(bool value)
        {
            if (_uartService != null)
            {
                _uartService.IsAutoReadEnabled = value;
            }
        }

        private void OnDataReceived(object sender, byte[] data)
        {
            if (!IsAutoMode) return;
            App.Current.Dispatcher.Invoke(() => AppendContent(data));
        }

        private void AppendContent(byte[] data)
        {
            string formatted;
            if (DisplayFormat == "HEX")
            {
                formatted = BitConverter.ToString(data).Replace("-", " ") + " ";
            }
            else
            {
                formatted = Encoding.UTF8.GetString(data);
            }

            ReceivedContent += formatted;

            // 限制長度
            if (ReceivedContent.Length > 20000)
                ReceivedContent = ReceivedContent.Substring(ReceivedContent.Length - 10000);
        }

        public void Dispose()
        {
            _uartService.DataReceived -= OnDataReceived;
            _uartService.Dispose();
        }
    }
}
