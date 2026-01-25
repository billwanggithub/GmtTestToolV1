using System;
using System.Collections.Generic;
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
using GmtTestTool.Services.Infrastructure;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// I2C 測試 ViewModel
    /// 提供 I2C 讀寫測試功能，支援配置檔案儲存/載入
    /// </summary>
    public partial class I2cScannerNode : ObservableObject
    {
        [ObservableProperty]
        private byte _address; // 始終儲存 7-bit 位址

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayAddress))]
        private bool _is8BitMode;

        public byte DisplayAddress => Is8BitMode ? (byte)(Address << 1) : Address;

        [ObservableProperty]
        private bool _isDetected;

        [ObservableProperty]
        private bool _isSelected;
    }

    /// <summary>
    /// I2C 測試 ViewModel
    /// 提供 I2C 讀寫測試功能，支援配置檔案儲存/載入
    /// </summary>
    public partial class I2cTestViewModel : ObservableObject
    {
        private readonly II2cService _i2cService;
        private readonly ILogger _logger;
        private readonly I2cConfigService _i2cConfigService;
        private bool _isUpdatingFromService = false;  // 避免循環通知的標誌
        private static readonly string ConfigFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "i2cconfig.json");

        [ObservableProperty]
        private ObservableCollection<I2cScannerNode> _scannerNodes = new();

        [ObservableProperty]
        private ObservableCollection<byte> _scannedDevices = new();

        [ObservableProperty]
        private bool _isScanning = false;

        [ObservableProperty]
        private int _scanProgress = 0;

        public I2cTestViewModel(II2cService i2cService, ILogger logger, I2cConfigService i2cConfigService)
        {
            _i2cService = i2cService ?? throw new ArgumentNullException(nameof(i2cService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _i2cConfigService = i2cConfigService ?? throw new ArgumentNullException(nameof(i2cConfigService));

            // 初始化掃描節點 (0x00 - 0x7F)
            for (int i = 0; i < 128; i++)
            {
                ScannerNodes.Add(new I2cScannerNode 
                { 
                    Address = (byte)i, 
                    IsDetected = false,
                    Is8BitMode = Is8BitAddress
                });
            }

            // 訂閱 I2C 配置變更事件（實現與 Register View 的雙向同步）
            _i2cConfigService.I2cConfigChanged += OnI2cConfigChanged;

            // 載入配置（從 I2C 配置服務）
            _ = LoadConfig();

            // 初始化位址長度選項
            AddressLengthList = new ObservableCollection<string> { "8 bits", "16 bits" };
            AddressLengthIndex = AddressSize == 16 ? 1 : 0;

            // 初始化格式選項
            WriteFormatList = new ObservableCollection<string> { "Hex", "String" };
            ReadFormatList = new ObservableCollection<string> { "Hex", "Decimal", "String" };

            // 套用初始配置到服務
            ApplyConfigToService();
        }

        /// <summary>
        /// 將目前配置套用到 I2C 服務
        /// </summary>
        private void ApplyConfigToService()
        {
            _i2cService.DeviceAddress = DeviceAddress;
            _i2cService.AddressSize = AddressSize;
            _i2cService.ValueSize = ValueSize;
            _i2cService.DefaultWriteDelay = WriteDelay;
            _i2cService.DefaultReadTimeout = ReadTimeout;
            _i2cService.DefaultReadDelay = ReadDelay;
            _i2cService.DefaultWriteTimeout = WriteTimeout;
            _i2cService.BytesPerPage = BytesPerPage;
        }

        #region 配置屬性

        [ObservableProperty]
        private uint _clock = 400000;

        partial void OnClockChanged(uint value)
        {
            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateClockAsync(value, this);
            }
            _logger.Information($"I2C 時鐘速度設定為 {value} Hz");
        }

        [ObservableProperty]
        private byte _deviceAddress = 0xA0;

        partial void OnDeviceAddressChanged(byte value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.DeviceAddress = value;

            // 更新 UI 顯示屬性
            OnPropertyChanged(nameof(DisplayDeviceAddress));

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateDeviceAddressAsync(value, this);
            }
        }

        [ObservableProperty]
        private bool _is8BitAddress = false;

        partial void OnIs8BitAddressChanged(bool value)
        {
            OnPropertyChanged(nameof(DisplayDeviceAddress));

            // 更新所有掃描節點的顯示模式
            if (ScannerNodes != null)
            {
                foreach (var node in ScannerNodes)
                {
                    node.Is8BitMode = value;
                }
            }

            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateIs8BitAddressAsync(value, this);
            }
        }

        /// <summary>
        /// 顯示用的設備位址（根據 Is8BitAddress 切換 7-bit 或 8-bit）
        /// </summary>
        public byte DisplayDeviceAddress
        {
            get => Is8BitAddress ? DeviceAddress : (byte)(DeviceAddress >> 1);
            set
            {
                byte internalAddr = Is8BitAddress ? value : (byte)(value << 1);
                if (DeviceAddress != internalAddr)
                {
                    DeviceAddress = internalAddr;
                }
                // 即使值沒變，也觸發一次通知以確保 UI 與 internal 狀態一致 (例如輸入了無效位元)
                OnPropertyChanged(nameof(DisplayDeviceAddress));
            }
        }

        [ObservableProperty]
        private uint _addressSize = 8;

        partial void OnAddressSizeChanged(uint value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.AddressSize = value;

            // 更新 UI（避免循環）
            if (!_isUpdatingFromService)
            {
                AddressLengthIndex = value == 16 ? 1 : 0;
            }

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateAddressSizeAsync(value, this);
            }
        }

        [ObservableProperty]
        private uint _valueSize = 8;

        partial void OnValueSizeChanged(uint value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.ValueSize = value;

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateValueSizeAsync(value, this);
            }
        }

        [ObservableProperty]
        private int _writeDelay = 100;

        partial void OnWriteDelayChanged(int value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.DefaultWriteDelay = value;

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateWriteDelayAsync(value, this);
            }
            _logger.Information($"I2C 寫入延遲設定為 {value} ms");
        }

        [ObservableProperty]
        private int _readTimeout = 100;

        partial void OnReadTimeoutChanged(int value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.DefaultReadTimeout = value;

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateReadTimeoutAsync(value, this);
            }
            _logger.Information($"I2C 讀取超時設定為 {value} ms");
        }

        [ObservableProperty]
        private int _readDelay = 100;

        partial void OnReadDelayChanged(int value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.DefaultReadDelay = value;

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateReadDelayAsync(value, this);
            }
            _logger.Information($"I2C 讀取延遲設定為 {value} ms");
        }

        [ObservableProperty]
        private int _writeTimeout = 1000;

        partial void OnWriteTimeoutChanged(int value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.DefaultWriteTimeout = value;

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateWriteTimeoutAsync(value, this);
            }
            _logger.Information($"I2C 寫入超時設定為 {value} ms");
        }

        [ObservableProperty]
        private int _bytesPerPage = 16;

        partial void OnBytesPerPageChanged(int value)
        {
            // 同步到硬體服務
            if (_i2cService != null)
                _i2cService.BytesPerPage = value;

            // 更新共享配置服務（避免循環通知）
            if (!_isUpdatingFromService)
            {
                _ = _i2cConfigService.UpdateBytesPerPageAsync(value, this);
            }
            _logger.Information($"EEPROM 頁大小設定為 {value} bytes");
        }

        [ObservableProperty]
        private int _scanDelay = 100;

        [ObservableProperty]
        private uint _registerAddress = 0x00;

        [ObservableProperty]
        private uint _dataLength = 1;

        [ObservableProperty]
        private ObservableCollection<string> _addressLengthList;

        [ObservableProperty]
        private int _addressLengthIndex = 0;

        partial void OnAddressLengthIndexChanged(int value)
        {
            AddressSize = value == 1 ? 16u : 8u;
        }

        /// <summary>
        /// 當 I2C 配置服務的配置變更時（實現與 Register View 的雙向同步）
        /// </summary>
        private void OnI2cConfigChanged(object? sender, I2cConfigChangedEventArgs e)
        {
            // 如果變更來自本 ViewModel，則不需要更新（避免循環）
            if (sender == this)
                return;

            // 從其他 ViewModel 收到配置變更通知，更新本地屬性
            _isUpdatingFromService = true;

            Clock = e.Config.Clock;
            DeviceAddress = e.Config.DeviceAddress;
            Is8BitAddress = e.Config.Is8BitAddress;
            AddressSize = e.Config.AddressSize;
            ValueSize = e.Config.ValueSize;
            WriteDelay = e.Config.WriteDelay;
            ReadTimeout = e.Config.ReadTimeout;
            ReadDelay = e.Config.ReadDelay;
            WriteTimeout = e.Config.WriteTimeout;
            BytesPerPage = e.Config.BytesPerPage;

            _isUpdatingFromService = false;

            _logger.Debug($"已同步 I2C 配置變更（來源: {sender?.GetType().Name ?? "Unknown"}，變更屬性: {e.ChangedProperty}）");
        }

        #endregion

        #region 資料屬性

        [ObservableProperty]
        private string _writeData = "00";

        partial void OnWriteDataChanged(string value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            if (WriteFormat == "Hex")
            {
                // 移除非十六進位字元
                string text = value.Replace(",", " ").Replace(" ", "");
                text = Regex.Replace(text, @"[^a-fA-F0-9\n ]", string.Empty).ToUpper();

                // 避免無限迴圈
                if (text != value)
                {
                    WriteData = text;
                }
            }
        }

        [ObservableProperty]
        private string _readData = "";

        [ObservableProperty]
        private string _status = "準備就緒";

        [ObservableProperty]
        private SolidColorBrush _statusColor = Brushes.Green;

        [ObservableProperty]
        private string _writeFormat = "Hex";

        [ObservableProperty]
        private string _readFormat = "Hex";

        [ObservableProperty]
        private ObservableCollection<string> _writeFormatList;

        [ObservableProperty]
        private ObservableCollection<string> _readFormatList;

        [ObservableProperty]
        private bool _isAutoScroll = true;

        [ObservableProperty]
        private bool _isAddTimeStamp = true;

        [ObservableProperty]
        private bool? _pingResult = null;

        [ObservableProperty]
        private bool _isPingBusy = false;

        #endregion

        #region 命令

        /// <summary>
        /// 設定 I2C 參數命令
        /// </summary>
        [RelayCommand]
        private async Task SetI2cSettingAsync()
        {
            try
            {
                if (!_i2cService.IsConnected)
                {
                    UpdateStatus("請先連接設備", Brushes.Red);
                    _logger.Warning("I2C 設定失敗：設備未連接");
                    return;
                }

                UpdateStatus("正在設定 I2C...", Brushes.Orange);

                // 更新服務配置
                ApplyConfigToService();

                // 設定時鐘
                await _i2cService.SetClockAsync(Clock);

                UpdateStatus($"I2C 設定完成 (設備位址=0x{DeviceAddress:X2})", Brushes.Green);
                _logger.Information($"I2C 設定完成：時鐘={Clock}Hz, 設備位址=0x{DeviceAddress:X2}");
            }
            catch (Exception ex)
            {
                UpdateStatus($"設定失敗：{ex.Message}", Brushes.Red);
                _logger.Error($"I2C 設定失敗：{ex.Message}");
            }
        }

        /// <summary>
        /// 寫入 I2C 資料命令
        /// </summary>
        [RelayCommand]
        private async Task WriteI2cDataAsync()
        {
            try
            {
                if (!_i2cService.IsConnected)
                {
                    UpdateStatus("請先連接設備", Brushes.Red);
                    return;
                }

                if (string.IsNullOrWhiteSpace(WriteData))
                {
                    UpdateStatus("請輸入要寫入的資料", Brushes.Orange);
                    return;
                }

                UpdateStatus("正在寫入...", Brushes.Orange);

                byte[] dataBytes;
                if (WriteFormat == "Hex")
                {
                    // 移除非十六進位字元
                    string hexData = Regex.Replace(WriteData, @"[^a-fA-F0-9]", string.Empty).ToUpper();

                    // 計算實際資料長度
                    int byteCount = hexData.Length / 2;
                    if (byteCount == 0)
                    {
                        UpdateStatus("寫入資料格式錯誤", Brushes.Red);
                        return;
                    }

                    // 限制為指定長度
                    int actualByteCount = Math.Min(byteCount, (int)DataLength);

                    // 轉換為 byte 陣列
                    dataBytes = new byte[actualByteCount];
                    for (int i = 0; i < actualByteCount; i++)
                    {
                        dataBytes[i] = Convert.ToByte(hexData.Substring(i * 2, 2), 16);
                    }
                }
                else
                {
                    // 字串格式
                    dataBytes = Encoding.ASCII.GetBytes(WriteData);
                    if (dataBytes.Length > DataLength)
                    {
                        dataBytes = dataBytes.Take((int)DataLength).ToArray();
                    }
                }

                // 寫入資料
                await _i2cService.WriteBytesAsync(DeviceAddress, RegisterAddress, dataBytes);

                string addrFormat = AddressSize == 16 ? "X4" : "X2";
                UpdateStatus($"寫入成功：位址=0x{RegisterAddress.ToString(addrFormat)}, {dataBytes.Length} bytes", Brushes.Green);
                _logger.Information($"I2C 寫入完成：位址=0x{RegisterAddress.ToString(addrFormat)}, {dataBytes.Length} bytes");
            }
            catch (Exception ex)
            {
                UpdateStatus($"寫入失敗：{ex.Message}", Brushes.Red);
                _logger.Error($"I2C 寫入失敗：{ex.Message}");
            }
        }

        /// <summary>
        /// 讀取 I2C 資料命令
        /// </summary>
        [RelayCommand]
        private async Task ReadI2cDataAsync()
        {
            try
            {
                if (!_i2cService.IsConnected)
                {
                    UpdateStatus("請先連接設備", Brushes.Red);
                    return;
                }

                UpdateStatus("正在讀取...", Brushes.Orange);

                // 讀取資料
                var data = await _i2cService.ReadBytesAsync(DeviceAddress, RegisterAddress, (int)DataLength);

                if (data == null || data.Length == 0)
                {
                    UpdateStatus("讀取失敗：無資料", Brushes.Red);
                    return;
                }

                // 格式化輸出
                StringBuilder sb = new StringBuilder();

                if (IsAddTimeStamp)
                {
                    sb.Append($"[{DateTime.Now:HH:mm:ss.fff}] ");
                }

                if (ReadFormat == "Hex")
                {
                    // 十六進位格式
                    foreach (var b in data)
                    {
                        sb.Append(b.ToString("X2") + " ");
                    }
                }
                else if (ReadFormat == "Decimal")
                {
                    // 十進位格式
                    foreach (var b in data)
                    {
                        sb.Append($"{b} ");
                    }
                }
                else if (ReadFormat == "String")
                {
                    // 字串格式
                    sb.Append(Encoding.ASCII.GetString(data));
                }

                sb.AppendLine();
                ReadData += sb.ToString();

                string addrFormat = AddressSize == 16 ? "X4" : "X2";
                UpdateStatus($"讀取成功：位址=0x{RegisterAddress.ToString(addrFormat)}, {data.Length} bytes", Brushes.Green);
                _logger.Information($"I2C 讀取完成：位址=0x{RegisterAddress.ToString(addrFormat)}, {data.Length} bytes");
            }
            catch (Exception ex)
            {
                UpdateStatus($"讀取失敗：{ex.Message}", Brushes.Red);
                _logger.Error($"I2C 讀取失敗：{ex.Message}");
            }
        }

        /// <summary>
        /// 清除讀取資料命令
        /// </summary>
        [RelayCommand]
        private void ClearReadData()
        {
            ReadData = "";
            _logger.Debug("已清除 I2C 讀取資料");
        }

        /// <summary>
        /// 載入資料檔案命令
        /// </summary>
        [RelayCommand]
        private async Task LoadDataFileAsync()
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "載入 I2C 資料",
                    Filter = "CSV 檔案 (*.csv)|*.csv|文字檔案 (*.txt)|*.txt|所有檔案 (*.*)|*.*",
                    DefaultExt = ".csv"
                };

                if (dialog.ShowDialog() != true)
                    return;

                string content = await File.ReadAllTextAsync(dialog.FileName);
                string[] lines = content.Split('\n');

                foreach (string line in lines)
                {
                    string[] parts = line.Split(',');
                    if (parts.Length < 2)
                        continue;

                    switch (parts[0].Trim())
                    {
                        case "I2c Address":
                        case "Device Address":
                            if (byte.TryParse(parts[1].Trim(), out byte addr))
                                DeviceAddress = addr;
                            break;

                        case "Register Address":
                            if (uint.TryParse(parts[1].Trim(), out uint regAddr))
                                RegisterAddress = regAddr;
                            break;

                        case "Data":
                            WriteData = parts[1].Trim();
                            // 計算資料長度
                            string hexData = Regex.Replace(parts[1].Trim(), @"[^a-fA-F0-9]", string.Empty);
                            DataLength = (uint)(hexData.Length / 2);
                            break;
                    }
                }

                _logger.Information($"已載入資料檔案：{dialog.FileName}");
                UpdateStatus("資料檔案載入成功", Brushes.Green);
            }
            catch (Exception ex)
            {
                _logger.Error($"載入資料檔案失敗：{ex.Message}");
                UpdateStatus($"載入失敗：{ex.Message}", Brushes.Red);
            }
        }

        /// <summary>
        /// 儲存資料檔案命令
        /// </summary>
        [RelayCommand]
        private async Task SaveDataFileAsync()
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "儲存 I2C 資料",
                    Filter = "CSV 檔案 (*.csv)|*.csv|文字檔案 (*.txt)|*.txt|所有檔案 (*.*)|*.*",
                    DefaultExt = ".csv"
                };

                if (dialog.ShowDialog() != true)
                    return;

                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"Device Address,{DeviceAddress}");
                sb.AppendLine($"Register Address,{RegisterAddress}");
                sb.AppendLine($"Data,{WriteData}");

                await File.WriteAllTextAsync(dialog.FileName, sb.ToString());

                _logger.Information($"已儲存資料檔案：{dialog.FileName}");
                UpdateStatus("資料檔案儲存成功", Brushes.Green);
            }
            catch (Exception ex)
            {
                _logger.Error($"儲存資料檔案失敗：{ex.Message}");
                UpdateStatus($"儲存失敗：{ex.Message}", Brushes.Red);
            }
        }

        /// <summary>
        /// 載入配置命令
        /// </summary>
        [RelayCommand]
        private async Task LoadConfig()
        {
            try
            {
                // 從 I2C 配置服務載入配置（避免循環通知）
                _isUpdatingFromService = true;

                var config = await _i2cConfigService.GetConfigAsync();

                Clock = config.Clock;
                DeviceAddress = config.DeviceAddress;
                Is8BitAddress = config.Is8BitAddress;
                AddressSize = config.AddressSize;
                ValueSize = config.ValueSize;
                WriteDelay = config.WriteDelay;
                ReadTimeout = config.ReadTimeout;
                ReadDelay = config.ReadDelay;
                WriteTimeout = config.WriteTimeout;
                BytesPerPage = config.BytesPerPage;
                RegisterAddress = config.RegisterAddress;
                DataLength = config.DataLength;

                _isUpdatingFromService = false;

                _logger.Information($"已載入 I2C 配置（從共享服務）");
                UpdateStatus("配置載入成功", Brushes.Green);
            }
            catch (Exception ex)
            {
                _isUpdatingFromService = false;
                _logger.Warning($"載入配置失敗（使用預設值）：{ex.Message}");
            }
        }

        /// <summary>
        /// 儲存配置命令
        /// </summary>
        [RelayCommand]
        private void SaveConfig()
        {
            try
            {
                var config = new I2cConfig
                {
                    Clock = Clock,
                    DeviceAddress = DeviceAddress,
                    Is8BitAddress = Is8BitAddress,
                    AddressSize = AddressSize,
                    ValueSize = ValueSize,
                    WriteDelay = WriteDelay,
                    ReadTimeout = ReadTimeout,
                    ReadDelay = ReadDelay,
                    WriteTimeout = WriteTimeout,
                    BytesPerPage = BytesPerPage,
                    RegisterAddress = RegisterAddress,
                    DataLength = DataLength
                };

                config.SaveToFile(ConfigFilePath);

                _logger.Information($"已儲存 I2C 配置：{ConfigFilePath}");
                UpdateStatus("配置儲存成功", Brushes.Green);
            }
            catch (Exception ex)
            {
                _logger.Error($"儲存配置失敗：{ex.Message}");
                UpdateStatus($"儲存配置失敗：{ex.Message}", Brushes.Red);
            }
        }

        /// <summary>
        /// 偵測特定 I2C 設備是否在線命令 (Ping)
        /// </summary>
        [RelayCommand]
        private async Task PingDeviceAsync()
        {
            if (!_i2cService.IsConnected)
            {
                UpdateStatus("請先連接設備", Brushes.Red);
                return;
            }

            try
            {
                IsPingBusy = true;
                PingResult = null;
                UpdateStatus($"正在偵測設備 0x{DisplayDeviceAddress:X2}...", Brushes.Orange);

                // 執行 Ping (Zero-byte Write)
                PingResult = await _i2cService.PingDeviceAsync(DeviceAddress);

                if (PingResult == true)
                {
                    UpdateStatus($"偵測成功：設備 0x{DisplayDeviceAddress:X2} 已響應", Brushes.Green);
                }
                else
                {
                    UpdateStatus($"偵測失敗：設備 0x{DisplayDeviceAddress:X2} 未響應", Brushes.Red);
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"偵測出錯：{ex.Message}", Brushes.Red);
                _logger.Error($"Ping I2C 裝置失敗：{ex.Message}");
            }
            finally
            {
                IsPingBusy = false;
            }
        }

        [ObservableProperty]
        private string _currentScanningAddress = "";

        /// <summary>
        /// 掃描 I2C 匯流排命令
        /// </summary>
        [RelayCommand]
        private async Task ScanBusAsync()
        {
            if (!_i2cService.IsConnected)
            {
                UpdateStatus("請先連接設備", Brushes.Red);
                return;
            }

            try
            {
                IsScanning = true;
                ScanProgress = 0;
                CurrentScanningAddress = "";
                ScannedDevices.Clear();
                
                // 重置掃描節點狀態
                foreach (var node in ScannerNodes)
                {
                    node.IsDetected = false;
                }

                UpdateStatus("正在掃描 I2C 匯流排...", Brushes.Orange);

                var backupAddr = _i2cService.DeviceAddress;

                for (int i = 0; i < 128; i++)
                {
                    if (!IsScanning) break; // Allow cancellation if needed (though no cancel button yet)

                    byte addr7Bit = (byte)i;
                    byte addr8Bit = (byte)(addr7Bit << 1);

                    // 更新進度顯示
                    ScanProgress = (i + 1) * 100 / 128;
                    CurrentScanningAddress = $"0x{addr7Bit:X2}";
                    
                    // 直接設定 Service 位址 (不影響 ViewModel 的 DeviceAddress 屬性)
                    _i2cService.DeviceAddress = addr8Bit;

                    // 偵測
                    var status = await _i2cService.IsDeviceReadyAsync(true);
                    if (status == "ACK")
                    {
                        ScannedDevices.Add(addr7Bit);
                        // 即時更新對應節點
                        var node = ScannerNodes.FirstOrDefault(n => n.Address == addr7Bit);
                        if (node != null) node.IsDetected = true;
                    }

                    // 延遲
                    if (ScanDelay > 0)
                    {
                        await Task.Delay(ScanDelay);
                    }
                }

                // 還原位址
                _i2cService.DeviceAddress = backupAddr;

                UpdateStatus($"掃描完成，偵測到 {ScannedDevices.Count} 個設備", Brushes.Green);
                _logger.Information($"I2C 掃描完成：偵測到 {ScannedDevices.Count} 個設備");
            }
            catch (Exception ex)
            {
                UpdateStatus($"掃描失敗：{ex.Message}", Brushes.Red);
                _logger.Error($"I2C 掃描失敗：{ex.Message}");
            }
            finally
            {
                IsScanning = false;
                CurrentScanningAddress = "";
            }
        }

        /// <summary>
        /// 選取偵測到的設備
        /// </summary>
        [RelayCommand]
        private void SelectDevice(byte address)
        {
            // address 是 7-bit 位址，內部統儲存為 8-bit
            DeviceAddress = (byte)(address << 1);

            // 更新選取狀態
            foreach (var node in ScannerNodes)
            {
                node.IsSelected = node.Address == address;
            }

            string modeStr = Is8BitAddress ? "8-bit" : "7-bit";
            UpdateStatus($"已選擇設備位址: 0x{DisplayDeviceAddress:X2} ({modeStr})", Brushes.Green);
        }

        #endregion

        #region 輔助方法

        private void UpdateStatus(string message, SolidColorBrush color)
        {
            Status = message;
            StatusColor = color;
        }

        #endregion
    }
}
