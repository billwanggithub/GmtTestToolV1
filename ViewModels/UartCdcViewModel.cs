using System;
using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Media;
using Microsoft.Win32;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels
{
    public partial class UartCdcViewModel : ObservableObject, IDisposable
    {
        private readonly UartOverCdcService _uartService;
        private readonly ILogger _logger;

        public ObservableCollection<string> AvailablePorts { get; } = new ObservableCollection<string>();

        [ObservableProperty]
        private string? _selectedPort;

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
        private bool _isAutoScroll = true;

        [ObservableProperty]
        private bool _isAddTimeStamp = true;

        [ObservableProperty]
        private string _displayFormat = "String"; // "String" or "HEX"

        [ObservableProperty]
        private string _statusMessage = "準備就緒";

        [ObservableProperty]
        private SolidColorBrush _statusColor = Brushes.Gray;

        [ObservableProperty]
        private string _sendContent = "";

        [ObservableProperty]
        private string _selectedNewLine = "\\n";

        public ObservableCollection<string> NewLineOptions { get; } = new ObservableCollection<string> { "None", "\\n", "\\r\\n" };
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
            try
            {
                // 1. 獲取端口清單
                var portSet = new HashSet<string>(SerialPort.GetPortNames());

                // 2. 備援方案：從 Windows Registry 獲取 (有時 GetPortNames 會漏掉)
                try
                {
                    using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
                    if (key != null)
                    {
                        foreach (string name in key.GetValueNames())
                        {
                            string? port = key.GetValue(name)?.ToString();
                            if (!string.IsNullOrEmpty(port)) portSet.Add(port);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.Debug($"Registry 掃描串口失敗: {ex.Message}");
                }

                // 3. 更新集合 (保持現有選中項)
                string? currentSelected = SelectedPort;
                AvailablePorts.Clear();
                
                var sortedPorts = portSet.OrderBy(p => p.Length).ThenBy(p => p).ToList();
                foreach (var p in sortedPorts) AvailablePorts.Add(p);

                // 4. 恢復選中項或預設選中第一個
                if (!string.IsNullOrEmpty(currentSelected) && AvailablePorts.Contains(currentSelected))
                {
                    SelectedPort = currentSelected;
                }
                else if (AvailablePorts.Any())
                {
                    SelectedPort = AvailablePorts.First();
                }

                _logger.Information($"已刷新串口列表，共發現 {AvailablePorts.Count} 個端口");
            }
            catch (Exception ex)
            {
                _logger.Error($"刷新串口列表時發生錯誤: {ex.Message}");
                StatusMessage = "掃描端口失敗";
                StatusColor = Brushes.Red;
            }
        }

        [RelayCommand]
        private async Task ToggleConnectionAsync()
        {
            if (IsConnected)
            {
                _logger.Information($"正在中斷與 {SelectedPort} 的連線...");
                await _uartService.DisconnectAsync();
                IsConnected = false;
                StatusMessage = "已中斷連線";
                StatusColor = Brushes.Gray;
            }
            else
            {
                if (string.IsNullOrEmpty(SelectedPort))
                {
                    StatusMessage = "請先選擇通訊端口";
                    StatusColor = Brushes.Orange;
                    return;
                }

                StatusMessage = $"正在連線至 {SelectedPort}...";
                StatusColor = Brushes.Orange;

                bool success = await _uartService.ConnectAsync(SelectedPort, BaudRate);
                if (success)
                {
                    IsConnected = true;
                    _uartService.IsAutoReadEnabled = IsAutoMode;
                    StatusMessage = $"已連線至 {SelectedPort}";
                    StatusColor = Brushes.Green;
                    _logger.Notice($"串口連線成功: {SelectedPort}");
                }
                else
                {
                    IsConnected = false;
                    StatusMessage = "連線失敗，請檢查端口是否被佔用";
                    StatusColor = Brushes.Red;
                }
            }
        }

        [RelayCommand]
        private async Task Send()
        {
            if (!IsConnected || string.IsNullOrEmpty(SendContent)) return;

            try
            {
                string textToSend = SendContent;
                if (SelectedNewLine == "\n") textToSend += "\n";
                else if (SelectedNewLine == "\r\n") textToSend += "\r\n";

                await _uartService.SendRawDataAsync(textToSend);
                _logger.Debug($"CDC 發送: {textToSend.Replace("\r", "\\r").Replace("\n", "\\n")}");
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
            StringBuilder sb = new StringBuilder();

            if (IsAddTimeStamp)
            {
                sb.Append($"[{DateTime.Now:HH:mm:ss.fff}] ");
            }

            string formatted;
            if (DisplayFormat == "HEX")
            {
                formatted = BitConverter.ToString(data).Replace("-", " ") + " ";
            }
            else
            {
                formatted = Encoding.UTF8.GetString(data);
            }

            sb.Append(formatted);
            if (DisplayFormat == "HEX" || IsAddTimeStamp) sb.AppendLine();

            ReceivedContent += sb.ToString();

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
