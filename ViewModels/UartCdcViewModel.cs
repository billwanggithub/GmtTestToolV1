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
        private int _timestampTimeout = 200;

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

        [ObservableProperty]
        private string _selectedParity = "None";

        [ObservableProperty]
        private string _selectedStopBits = "1";

        private DateTime _lastReceiveTime = DateTime.MinValue;
        private bool _needsTimestamp = true;

        public ObservableCollection<string> NewLineOptions { get; } = new ObservableCollection<string> { "None", "\\n", "\\r\\n" };
        public ObservableCollection<string> ParityOptions { get; } = new ObservableCollection<string> { "None", "Odd", "Even", "Mark", "Space" };
        public ObservableCollection<string> StopBitsOptions { get; } = new ObservableCollection<string> { "None", "1", "2", "1.5" };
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

                // 解析 Parity
                if (!Enum.TryParse(SelectedParity, out Parity parity)) parity = Parity.None;

                // 解析 StopBits
                StopBits stopBits = StopBits.One;
                if (SelectedStopBits == "None") stopBits = StopBits.None;
                else if (SelectedStopBits == "2") stopBits = StopBits.Two;
                else if (SelectedStopBits == "1.5") stopBits = StopBits.OnePointFive;

                bool success = await _uartService.ConnectAsync(SelectedPort, BaudRate, parity, stopBits);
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
                // 先標準化內部換行符為單純的 \n (避免 Windows 預設的 \r\n 造成重複)
                string textToSend = SendContent.Replace("\r\n", "\n");

                // 根據選取的模式追加終止符
                if (SelectedNewLine == "\\n") textToSend += "\n";
                else if (SelectedNewLine == "\\r\\n") textToSend += "\r\n";
                // 如果是 "None"，則保持原樣 (但已標準化內部換行)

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
            if (data != null && data.Any())
            {
                _needsTimestamp = true; // 手動讀取通常視為獨立區塊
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
                _uartService.ClearBuffer(); // 切換模式時清空緩衝區，確保邏輯乾淨
            }
        }

        private void OnDataReceived(object sender, byte[] data)
        {
            if (!IsAutoMode) return;
            App.Current.Dispatcher.Invoke(() => AppendContent(data));
        }

        private void AppendContent(byte[] data)
        {
            if (data == null || data.Length == 0) return;

            StringBuilder sb = new StringBuilder();
            DateTime now = DateTime.Now;

            // 智慧型時間戳記判定：
            // 1. 如果距離上次接收超過 TimestampTimeout ms
            // 2. 或者目前標記為需要新時間戳記 (例如剛開啟或手動讀取後)
            if (IsAddTimeStamp)
            {
                if ((now - _lastReceiveTime).TotalMilliseconds > TimestampTimeout || _needsTimestamp)
                {
                    if (!string.IsNullOrEmpty(ReceivedContent) && !ReceivedContent.EndsWith("\n"))
                    {
                        sb.AppendLine();
                    }
                    sb.Append($"[{now:HH:mm:ss.fff}] ");
                    _needsTimestamp = false;
                }
            }

            _lastReceiveTime = now;

            if (DisplayFormat == "HEX")
            {
                string hex = BitConverter.ToString(data).Replace("-", " ") + " ";
                sb.Append(hex);
                // HEX 模式通常希望按包換行，但我們這裡選擇保留流式，除非之後有特別需求
            }
            else
            {
                string text = Encoding.UTF8.GetString(data);
                sb.Append(text);
                
                // 如果字串末尾是換行符，下一次接收應補上時間戳記
                if (text.EndsWith("\n") || text.EndsWith("\r"))
                {
                    _needsTimestamp = true;
                }
            }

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
