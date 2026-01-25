using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// UART over HID 測試 ViewModel
    /// 提供 UART 參數配置、原始資料發送與暫存器讀寫功能
    /// </summary>
    public partial class UartTestViewModel : ObservableObject, IDisposable
    {
        private readonly IUartProtocolService _uartService;
        private readonly ILogger _logger;
        private readonly UsbDeviceManager _usbDeviceManager;
        private readonly Services.Infrastructure.UartConfigService _uartConfigService;

        public UartTestViewModel(
            IUartProtocolService uartService,
            UsbDeviceManager usbDeviceManager,
            ILogger logger,
            Services.Infrastructure.UartConfigService uartConfigService)
        {
            _uartService = uartService ?? throw new ArgumentNullException(nameof(uartService));
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _uartConfigService = uartConfigService ?? throw new ArgumentNullException(nameof(uartConfigService));

            // 初始化選項列表
            ParityList = new ObservableCollection<string> { "None", "Odd", "Even" };
            StopBitsList = new ObservableCollection<string> { "1", "2" };
            AddressLengthList = new ObservableCollection<string> { "8 bits", "16 bits" };

            // 初始化格式選項
            WriteFormatList = new ObservableCollection<string> { "Hex", "String" };
            ReadFormatList = new ObservableCollection<string> { "Hex", "Decimal", "String" };

            // 初始化端口列表
            PortList = new ObservableCollection<string> { "UART1", "UART2" };
            OutputFormatList = new ObservableCollection<string> { "NONE", "BINARY", "TEXT" };
            
            // 載入配置
            _ = LoadConfig();
            
            // 套用初始參數
            UpdateServiceSettings();

            // 訂閱連接事件
            _usbDeviceManager.DeviceConnected += OnDeviceConnected;
            _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;

            // 如果已連接，設定監控
            if (_usbDeviceManager.IsConnected)
            {
                SetupMonitoring();
            }
        }

        private void OnDeviceConnected(object? sender, string name)
        {
            SetupMonitoring();
        }

        private void OnDeviceDisconnected(object? sender, EventArgs e)
        {
            TeardownMonitoring();
        }

        private void SetupMonitoring()
        {
            if (_usbDeviceManager.CurrentDevice != null)
            {
                _usbDeviceManager.CurrentDevice.ReportParser.UartDataReceived += OnUartDataReceived;
            }
        }

        private void TeardownMonitoring()
        {
            if (_usbDeviceManager.CurrentDevice != null)
            {
                _usbDeviceManager.CurrentDevice.ReportParser.UartDataReceived -= OnUartDataReceived;
            }
        }

        private void OnUartDataReceived(object? sender, byte[] data)
        {
            if (data == null || data.Length == 0) return;

            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                StringBuilder sb = new StringBuilder();

                if (IsAddTimeStamp)
                {
                    sb.Append($"[{DateTime.Now:HH:mm:ss.fff}] ");
                }

                string displayString;
                if (ReadFormat == "Hex")
                {
                    displayString = BitConverter.ToString(data).Replace("-", " ");
                }
                else if (ReadFormat == "Decimal")
                {
                    displayString = string.Join(" ", data.Select(b => b.ToString()));
                }
                else if (ReadFormat == "String")
                {
                    try
                    {
                        // 嘗試解碼為 UTF8
                        string rawText = Encoding.UTF8.GetString(data);
                        displayString = rawText;
                    }
                    catch
                    {
                        displayString = "(Decode Error)";
                    }
                }
                else
                {
                    displayString = "";
                }

                sb.Append(displayString);
                sb.AppendLine(); // 換行以便閱讀

                ReceiveData += sb.ToString();
                
                // 限制緩衝區大小 (例如 10KB)，避免記憶體溢出
                if (ReceiveData.Length > 10000)
                {
                    ReceiveData = ReceiveData.Substring(ReceiveData.Length - 10000);
                }
            });
        }

        public void Dispose()
        {
            _usbDeviceManager.DeviceConnected -= OnDeviceConnected;
            _usbDeviceManager.DeviceDisconnected -= OnDeviceDisconnected;
            TeardownMonitoring();
            _uartService?.Dispose();
        }

        private void UpdateServiceSettings()
        {
            if (_uartService == null) return;

            _uartService.AddressSize = AddressSize;
            _uartService.ValueSize = ValueSize;
            _uartService.DefaultWriteDelay = WriteDelay;
            _uartService.DefaultReadTimeout = ReadTimeout;
            _uartService.DefaultReadDelay = ReadDelay;
            _uartService.DefaultWriteTimeout = WriteTimeout;
            
            // 注意：BaudRate, Parity, StopBits 需要透過 ConfigureAsync 或 InitializeAsync 應用到硬體
        }

        #region UART 配置屬性

        [ObservableProperty]
        private uint _baudRate = 9600;

        [ObservableProperty]
        private ObservableCollection<string> _parityList;

        [ObservableProperty]
        private int _parityIndex = 0; // 0=None

        [ObservableProperty]
        private ObservableCollection<string> _stopBitsList;

        [ObservableProperty]
        private int _stopBitsIndex = 0; // 0=1 bit

        [ObservableProperty]
        private ObservableCollection<string> _portList;

        [ObservableProperty]
        private int _portIndex = 0; // 0=UART1, 1=UART2

        partial void OnPortIndexChanged(int value)
        {
            _ = SelectPortAsync();
        }

        #endregion

        #region 進階設定屬性

        [ObservableProperty]
        private uint _addressSize = 8;
        
        partial void OnAddressSizeChanged(uint value)
        {
            if (_uartService != null) _uartService.AddressSize = value;
            AddressLengthIndex = value == 16 ? 1 : 0;
        }

        [ObservableProperty]
        private uint _valueSize = 8;
        
        partial void OnValueSizeChanged(uint value)
        {
            if (_uartService != null) _uartService.ValueSize = value;
        }

        [ObservableProperty]
        private int _writeDelay = 10;
        
        partial void OnWriteDelayChanged(int value)
        {
            if (_uartService != null) _uartService.DefaultWriteDelay = value;
        }

        [ObservableProperty]
        private int _readTimeout = 2000;
        
        partial void OnReadTimeoutChanged(int value)
        {
            if (_uartService != null) _uartService.DefaultReadTimeout = value;
        }

        [ObservableProperty]
        private int _readDelay = 10;
        
        partial void OnReadDelayChanged(int value)
        {
            if (_uartService != null) _uartService.DefaultReadDelay = value;
        }

        [ObservableProperty]
        private int _writeTimeout = 1000;
        
        partial void OnWriteTimeoutChanged(int value)
        {
            if (_uartService != null) _uartService.DefaultWriteTimeout = value;
        }

        [ObservableProperty]
        private int _bytesPerPage = 8;

        #endregion

        #region 硬體控制屬性

        [ObservableProperty]
        private bool _isIspPowerOn = false;

        partial void OnIsIspPowerOnChanged(bool value)
        {
            _ = SetIspPowerAsync();
        }

        [ObservableProperty]
        private bool _isPolarityInverted = false;

        partial void OnIsPolarityInvertedChanged(bool value)
        {
            _ = SetPolarityAsync();
        }

        [ObservableProperty]
        private bool _isConsoleEnabled = false;

        partial void OnIsConsoleEnabledChanged(bool value)
        {
            _ = SetConsoleModeAsync();
        }

        [ObservableProperty]
        private ObservableCollection<string> _outputFormatList;

        [ObservableProperty]
        private int _outputFormatIndex = 0; // 0:NONE, 1:BIN, 2:TEXT

        partial void OnOutputFormatIndexChanged(int value)
        {
            _ = SetOutputFormatAsync();
        }

        #endregion

        #region 暫存器操作屬性

        [ObservableProperty]
        private uint _registerAddress = 0x00;

        [ObservableProperty]
        private ObservableCollection<string> _addressLengthList;

        [ObservableProperty]
        private int _addressLengthIndex = 0;

        partial void OnAddressLengthIndexChanged(int value)
        {
            AddressSize = value == 1 ? 16u : 8u;
        }

        [ObservableProperty]
        private uint _dataLength = 1;

        [ObservableProperty]
        private string _registerWriteData = "00"; // Hex string

        partial void OnRegisterWriteDataChanged(string value)
        {
            // 簡單過濾 Hex
            if (string.IsNullOrEmpty(value)) return;
            string filtered = Regex.Replace(value, @"[^a-fA-F0-9]", "").ToUpper();
            if (filtered != value) RegisterWriteData = filtered;
        }

        [ObservableProperty]
        private string _registerReadData = "";

        #endregion

        #region 原始資料發送屬性

        [ObservableProperty]
        private string _sendData = "";

        [ObservableProperty]
        private string _writeFormat = "Hex";

        [ObservableProperty]
        private string _readFormat = "Hex";

        [ObservableProperty]
        private ObservableCollection<string> _writeFormatList;

        [ObservableProperty]
        private ObservableCollection<string> _readFormatList;

        partial void OnSendDataChanged(string value)
        {
            if (WriteFormat == "Hex" && !string.IsNullOrEmpty(value))
            {
                // string text = value.Replace(" ", "").Replace("\n", "").Replace("\r", "");
                // string filtered = Regex.Replace(text, @"[^a-fA-F0-9]", "").ToUpper();
            }
        }

        [ObservableProperty]
        private string _receiveData = "";

        [ObservableProperty]
        private bool _isAutoScroll = true;

        [ObservableProperty]
        private bool _isAddTimeStamp = true;

        #endregion

        #region 狀態屬性

        [ObservableProperty]
        private string _status = "準備就緒";

        [ObservableProperty]
        private SolidColorBrush _statusColor = Brushes.Green;

        #endregion

        #region 命令

        /// <summary>
        /// 清除接收資料
        /// </summary>
        [RelayCommand]
        private void ClearReceiveData()
        {
            ReceiveData = "";
        }

        /// <summary>
        /// 應用 UART 配置命令 (Config)
        /// </summary>
        [RelayCommand]
        private async Task ApplyConfigAsync()
        {
            try
            {
                if (!CheckConnection()) return;

                UpdateStatus("正在配置 UART...", Brushes.Orange);
                
                await _uartService.ConfigureAsync(BaudRate, ParityIndex, StopBitsIndex);
                
                UpdateStatus($"配置成功: {BaudRate} bps, {ParityList[ParityIndex]}, {StopBitsList[StopBitsIndex]} stop bits", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("配置失敗", ex);
            }
        }

        /// <summary>
        /// 初始化 UART 命令 (Init)
        /// </summary>
        [RelayCommand]
        private async Task InitUartAsync()
        {
            try
            {
                if (!CheckConnection()) return;

                UpdateStatus("正在初始化 UART...", Brushes.Orange);

                await _uartService.InitializeAsync(BaudRate, ParityIndex, StopBitsIndex);

                UpdateStatus($"初始化成功: {BaudRate} bps", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("初始化失敗", ex);
            }
        }

        /// <summary>
        /// 反初始化 UART 命令
        /// </summary>
        [RelayCommand]
        private async Task DeinitUartAsync()
        {
            try
            {
                if (!CheckConnection()) return;

                UpdateStatus("正在反初始化...", Brushes.Orange);

                await _uartService.DeinitializeAsync();

                UpdateStatus("反初始化成功", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("反初始化失敗", ex);
            }
        }

        /// <summary>
        /// 選擇端口命令
        /// </summary>
        [RelayCommand]
        private async Task SelectPortAsync()
        {
            try
            {
                if (!CheckConnection()) return;
                await _uartService.SelectPortAsync(PortIndex);
                UpdateStatus($"已切換至 {PortList[PortIndex]}", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("切換端口失敗", ex);
            }
        }

        /// <summary>
        /// 設定極性命令
        /// </summary>
        [RelayCommand]
        private async Task SetPolarityAsync()
        {
            try
            {
                if (!CheckConnection()) return;
                int mode = IsPolarityInverted ? 1 : 0;
                await _uartService.SetPolarityAsync(mode);
                UpdateStatus($"極性設定: {(IsPolarityInverted ? "反相" : "正常")}", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("極性設定失敗", ex);
            }
        }

        /// <summary>
        /// 設定 ISP 電源命令
        /// </summary>
        [RelayCommand]
        private async Task SetIspPowerAsync()
        {
            try
            {
                if (!CheckConnection()) return;
                await _uartService.SetIspPowerAsync(IsIspPowerOn);
                UpdateStatus($"ISP 電源: {(IsIspPowerOn ? "開啟" : "關閉")}", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("電源設定失敗", ex);
            }
        }

        /// <summary>
        /// 設定 Console 模式命令
        /// </summary>
        [RelayCommand]
        private async Task SetConsoleModeAsync()
        {
            try
            {
                if (!CheckConnection()) return;
                await _uartService.SetConsoleModeAsync(PortIndex, IsConsoleEnabled);
                UpdateStatus($"Console 模式: {(IsConsoleEnabled ? "啟動" : "關閉")}", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("Console 設定失敗", ex);
            }
        }

        /// <summary>
        /// 設定輸出格式命令
        /// </summary>
        [RelayCommand]
        private async Task SetOutputFormatAsync()
        {
            try
            {
                if (!CheckConnection()) return;
                await _uartService.SetOutputFormatAsync(OutputFormatIndex);
                UpdateStatus($"輸出格式: {OutputFormatList[OutputFormatIndex]}", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("格式設定失敗", ex);
            }
        }

        /// <summary>
        /// 發送原始資料命令
        /// </summary>
        [RelayCommand]
        private async Task SendRawDataAsync()
        {
            try
            {
                if (!CheckConnection()) return;
                if (string.IsNullOrWhiteSpace(SendData))
                {
                    UpdateStatus("請輸入發送資料", Brushes.Orange);
                    return;
                }

                UpdateStatus("正在發送...", Brushes.Orange);

                if (WriteFormat == "Hex")
                {
                    string hexString = Regex.Replace(SendData, @"[^a-fA-F0-9]", "");
                    if (hexString.Length % 2 != 0)
                    {
                        UpdateStatus("Hex 字串長度必須為偶數", Brushes.Red);
                        return;
                    }
                    await _uartService.SendBinaryDataAsync(hexString);
                    UpdateStatus($"已發送 {hexString.Length / 2} bytes (Hex)", Brushes.Green);
                }
                else
                {
                    await _uartService.SendRawDataAsync(SendData);
                    UpdateStatus($"已發送 {SendData.Length} characters", Brushes.Green);
                }
            }
            catch (Exception ex)
            {
                HandleError("發送失敗", ex);
            }
        }

        /// <summary>
        /// 寫入暫存器命令
        /// </summary>
        [RelayCommand]
        private async Task WriteRegisterAsync()
        {
            try
            {
                if (!CheckConnection()) return;
                if (string.IsNullOrWhiteSpace(RegisterWriteData))
                {
                    UpdateStatus("請輸入寫入數值", Brushes.Orange);
                    return;
                }

                UpdateStatus("正在寫入暫存器...", Brushes.Orange);

                // 解析 Hex 資料
                string hexData = Regex.Replace(RegisterWriteData, @"[^a-fA-F0-9]", "");
                int byteCount = hexData.Length / 2;
                byte[] dataBytes = new byte[byteCount];
                for (int i = 0; i < byteCount; i++)
                {
                    dataBytes[i] = Convert.ToByte(hexData.Substring(i * 2, 2), 16);
                }

                // 轉為 uint[] (假設 1 byte = 1 register for simplicity, or match ValueSize)
                // 這裡簡化處理：視為 byte array 寫入
                // 但 Service 介面是 `WriteMultipleRegistersAsync(uint startAddress, uint[] values)`
                // 所以我們需要根據 ValueSize 將 bytes 組合或是每個 byte 一個值
                // 假設 ValueSize=8, 則每個 byte 是一個值
                
                uint[] values = dataBytes.Select(b => (uint)b).ToArray();
                
                await _uartService!.WriteMultipleRegistersAsync(RegisterAddress, values);

                UpdateStatus($"寫入成功: Addr 0x{RegisterAddress:X}, {values.Length} values", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("寫入暫存器失敗", ex);
            }
        }

        /// <summary>
        /// 讀取暫存器命令
        /// </summary>
        [RelayCommand]
        private async Task ReadRegisterAsync()
        {
            try
            {
                if (!CheckConnection()) return;

                UpdateStatus("正在讀取暫存器...", Brushes.Orange);

                uint[] values = await _uartService!.ReadMultipleRegistersAsync(RegisterAddress, (int)DataLength);

                if (values != null)
                {
                    StringBuilder sb = new StringBuilder();
                    if (IsAddTimeStamp) sb.Append($"[{DateTime.Now:HH:mm:ss}] ");
                    
                    foreach(var val in values)
                    {
                        sb.Append($"0x{val:X2} ");
                    }
                    RegisterReadData = sb.ToString();
                    UpdateStatus($"讀取成功: {values.Length} values", Brushes.Green);
                    
                    // 同步到接收區
                    ReceiveData += $"{sb}\n";
                }
            }
            catch (Exception ex)
            {
                HandleError("讀取暫存器失敗", ex);
            }
        }

        /// <summary>
        /// 儲存配置
        /// </summary>
        [RelayCommand]
        private async Task SaveConfig()
        {
            try
            {
                // 更新所有配置參數
                await _uartConfigService.UpdateBaudRateAsync((int)BaudRate);
                await _uartConfigService.UpdateParityAsync(ParityList[ParityIndex].ToLower());
                await _uartConfigService.UpdateStopBitsAsync(StopBitsIndex + 1);
                await _uartConfigService.UpdateAddressSizeAsync((int)AddressSize);
                await _uartConfigService.UpdateValueSizeAsync((int)ValueSize);
                await _uartConfigService.UpdateReadDelayAsync(ReadDelay);
                await _uartConfigService.UpdateWriteDelayAsync(WriteDelay);
                await _uartConfigService.UpdateReadTimeoutAsync(ReadTimeout);
                await _uartConfigService.UpdateWriteTimeoutAsync(WriteTimeout);
                await _uartConfigService.UpdateBytesPerPageAsync(BytesPerPage);

                UpdateStatus("配置已儲存", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("儲存配置失敗", ex);
            }
        }

        /// <summary>
        /// 載入配置
        /// </summary>
        [RelayCommand]
        private async Task LoadConfig()
        {
            try
            {
                var config = _uartConfigService.CurrentConfig;

                BaudRate = (uint)config.BaudRate;

                // Map Parity
                string p = config.Parity.ToLower();
                if (p.Contains("odd")) ParityIndex = 1;
                else if (p.Contains("even")) ParityIndex = 2;
                else ParityIndex = 0;

                // Map StopBits
                StopBitsIndex = config.StopBits == 2 ? 1 : 0;

                AddressSize = (uint)config.AddressSize;
                ValueSize = (uint)config.ValueSize;
                ReadDelay = config.ReadDelay;
                WriteDelay = config.WriteDelay;
                ReadTimeout = config.ReadTimeout;
                WriteTimeout = config.WriteTimeout;
                BytesPerPage = config.BytesPerPage;

                UpdateStatus("配置已載入", Brushes.Green);
            }
            catch (Exception ex)
            {
                _logger.Warning($"載入配置失敗: {ex.Message}");
                UpdateStatus("載入配置失敗", Brushes.Red);
            }

            await Task.CompletedTask; // 保持非同步簽名
        }

        #endregion

        #region Helpers

        private bool CheckConnection()
        {
            if (_uartService == null || !_uartService.IsConnected)
            {
                UpdateStatus("設備未連接", Brushes.Red);
                return false;
            }
            return true;
        }

        private void HandleError(string title, Exception ex)
        {
            string msg = $"{title}: {ex.Message}";
            _logger.Error(msg);
            UpdateStatus(msg, Brushes.Red);
        }

        private void UpdateStatus(string msg, SolidColorBrush color)
        {
            Status = msg;
            StatusColor = color;
        }

        #endregion
    }
}
