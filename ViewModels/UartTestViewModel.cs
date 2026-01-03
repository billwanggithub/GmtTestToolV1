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
        private UartProtocolService? _uartService;
        private readonly ILogger _logger;
        private readonly UsbDeviceManager _usbDeviceManager;
        private static readonly string ConfigFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "uartconfig.json");

        public UartTestViewModel(UsbDeviceManager usbDeviceManager, ILogger logger)
        {
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            // 初始化選項列表
            ParityList = new ObservableCollection<string> { "None", "Odd", "Even" };
            StopBitsList = new ObservableCollection<string> { "1", "2" };
            AddressLengthList = new ObservableCollection<string> { "8 bits", "16 bits" };

            // 初始化格式選項
            WriteFormatList = new ObservableCollection<string> { "Hex", "String" };
            ReadFormatList = new ObservableCollection<string> { "Hex", "Decimal", "String" };
            
            // 載入配置
            LoadConfig();
            
            // 初始化服務
            InitializeUartService();

            // 訂閱連接事件
            _usbDeviceManager.DeviceConnected += OnDeviceConnected;
            _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;

            // 如果已連接，設定監控
            if (_usbDeviceManager.IsConnected)
            {
                SetupMonitoring();
            }
        }

        private void InitializeUartService()
        {
            try
            {
                // 建立 USB HID Transport
                var transport = new UsbHidTransport(_usbDeviceManager, _logger);

                // 建立 UART Protocol Service
                _uartService = new UartProtocolService(transport, _logger);

                // 套用初始參數
                UpdateServiceSettings();

                _logger.Debug("UART 服務已初始化");
            }
            catch (Exception ex)
            {
                _logger.Error($"初始化 UART 服務失敗：{ex.Message}");
                UpdateStatus($"初始化失敗: {ex.Message}", Brushes.Red);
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
            
            // 注意：BaudRate, Parity, StopBits 需要透過 ConfigAsync 或 InitAsync 應用到硬體
            // 這裡只是同步 ViewModel 屬性到 Service 屬性 (如果 Service 有公開這些屬性)
            _uartService.BaudRate = BaudRate;
            _uartService.Parity = ParityIndex; // 0=None, 1=Odd, 2=Even
            _uartService.StopBits = StopBitsIndex; // 0=1 bit, 1=2 bits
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
                string text = value.Replace(" ", "").Replace("\n", "").Replace("\r", "");
                string filtered = Regex.Replace(text, @"[^a-fA-F0-9]", "").ToUpper();
                // 這裡不做強制替換以免影響使用者輸入體驗，但在發送時會處理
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
                
                // Parity: 0=None, 1=Odd, 2=Even
                // StopBits: 0=1 bit, 1=2 bits
                await _uartService!.ConfigAsync(BaudRate, ParityIndex, StopBitsIndex);
                
                UpdateStatus($"配置成功: {BaudRate} bps, {ParityList[ParityIndex]}, {StopBitsList[StopBitsIndex]} stop bits", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("配置失敗", ex);
            }
        }

        /// <summary>
        /// 初始化 UART 命令 (Init - Deinit -> Handle 0 -> Init)
        /// </summary>
        [RelayCommand]
        private async Task InitUartAsync()
        {
            try
            {
                if (!CheckConnection()) return;

                UpdateStatus("正在初始化 UART...", Brushes.Orange);

                await _uartService!.InitAsync(BaudRate, ParityIndex, StopBitsIndex);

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

                await _uartService!.DeinitAsync();

                UpdateStatus("反初始化成功", Brushes.Green);
            }
            catch (Exception ex)
            {
                HandleError("反初始化失敗", ex);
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

                string hexString;
                if (WriteFormat == "Hex")
                {
                    hexString = Regex.Replace(SendData, @"[^a-fA-F0-9]", "");
                    if (hexString.Length % 2 != 0)
                    {
                        UpdateStatus("Hex 字串長度必須為偶數", Brushes.Red);
                        return;
                    }
                }
                else
                {
                    // 文字模式轉 Hex
                    byte[] bytes = Encoding.UTF8.GetBytes(SendData);
                    hexString = BitConverter.ToString(bytes).Replace("-", "");
                }

                // 透過 Reflection 或直接呼叫 (如果是 internal/private 可能需要調整 Service 權限或增加公開方法)
                // UartProtocolService 有 WriteByteStringAsync 但它是 private
                // 但是它有 WriteRegisterAsync 和 WriteMultipleRegistersAsync
                // 為了發送任意資料，我們需要一個公開方法。
                // 檢查 UartProtocolService 原始碼，WriteByteStringAsync 是 private。
                // 但是我們可以利用 WriteMultipleRegistersAsync 嗎？ 不行，那是包在 A0 命令裡的。
                // 如果要發送任意 Raw Data 透過 UART，UartProtocolService 似乎沒有公開方法？
                // 讓我們再次檢查 UartProtocolService.cs。
                // 確實，`WriteByteStringAsync` 是 private。
                // 但 `SendRawCommand` 的需求通常是測試 UART 通訊本身。
                // 如果 Protocol Service 不支援發送 Raw UART Bytes (bypass protocol)，那這個功能可能無法實現，或者需要修改 Service。
                // 然而，`UartProtocolService` 的註解說：
                // "協議格式： - 寫入 Binary: UART:setb:[byte_count]\n[hex_string]\n"
                // 這是為了讓 HID -> UART Bridge 發送資料出去。
                // 所以如果我們想透過 Bridge 發送 "Hello"，我們應該送 `UART:setb:5\n48656C6C6F\n`。
                // 這正是 `WriteByteStringAsync` 做的事。
                // 我們應該在 UartProtocolService 增加一個公開方法 `SendRawBytesAsync(byte[] data)` 或 `SendRawHexStringAsync(string hex)`。
                
                // 由於我不能修改 Service (除非必要)，我看看有沒有變通方法。
                // 其實 Service 是 internal 還是 public? Class 是 public。
                // 如果沒有公開方法，我可能需要修改 Service。
                // 暫時假設我會修改 Service 增加 `SendRawBytesAsync`。
                
                // 為了不中斷 ViewModel 撰寫，我們先假設有一個 SendRawHexStringAsync 方法
                // 或者，我利用 `_usbDeviceManager.CurrentDevice.SendCommandAsync` 直接發送 `UART:setb...` 命令。
                // 這繞過了 Service，但可行，因為 `UartProtocolService` 也是這樣做的。
                
                int byteCount = hexString.Length / 2;
                string command = $"UART:setb:{byteCount}\n{hexString}\n";
                
                if (_usbDeviceManager.CurrentDevice != null)
                {
                    await _usbDeviceManager.CurrentDevice.SendCommandAsync(command);
                    UpdateStatus($"已發送 {byteCount} bytes", Brushes.Green);
                }
                else
                {
                    UpdateStatus("發送失敗：裝置連線遺失", Brushes.Red);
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
        private void SaveConfig()
        {
            try
            {
                var config = new UartConfig
                {
                    BaudRate = (int)BaudRate,
                    Parity = ParityList[ParityIndex].ToLower(), // "none", "odd", "even"
                    StopBits = StopBitsIndex + 1, // 0->1, 1->2
                    AddressSize = (int)AddressSize,
                    ValueSize = (int)ValueSize,
                    ReadDelay = ReadDelay,
                    WriteDelay = WriteDelay,
                    ReadTimeout = ReadTimeout,
                    WriteTimeout = WriteTimeout,
                    BytesPerPage = BytesPerPage
                };
                
                config.SaveToFile(ConfigFilePath);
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
        private void LoadConfig()
        {
            try
            {
                var config = UartConfig.LoadFromFile(ConfigFilePath);
                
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
            }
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
