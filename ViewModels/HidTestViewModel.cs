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
using GmtTestTool.Services;
using Microsoft.Win32;

namespace GmtTestTool.ViewModels
{
    /// <summary>
    /// HID 測試 ViewModel
    /// 提供 HID 設備的原始報告讀寫測試功能
    /// </summary>
    public partial class HidTestViewModel : ObservableObject
    {
        private readonly ILogger _logger;
        private readonly UsbDeviceManager _usbDeviceManager;
        private readonly UsbConnectionViewModel _usbConnectionViewModel;

        public HidTestViewModel(UsbDeviceManager usbDeviceManager, ILogger logger, UsbConnectionViewModel usbConnectionViewModel)
        {
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _usbConnectionViewModel = usbConnectionViewModel ?? throw new ArgumentNullException(nameof(usbConnectionViewModel));

            // 監聽 UsbConnectionViewModel 的屬性變更，同步 IsUsbLoggingEnabled
            _usbConnectionViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(UsbConnectionViewModel.IsLoggingEnabled))
                {
                    OnPropertyChanged(nameof(IsUsbLoggingEnabled));
                }
            };

            // 初始化報告 ID 列表
            ReportIdList = new ObservableCollection<string>
            {
                "Raw (全部)",
                "0xA1 (命令回應)",
                "0xA3 (UART 資料)",
                "0xB0 (I2C 資料)"
            };
            ReportIdIndex = 1; // 預設 0xA1

            // 初始化換行符列表
            LineEndingList = new ObservableCollection<string>
            {
                "LF (\\n)",
                "CRLF (\\r\\n)"
            };
            LineEndingIndex = 0;  // 預設為 LF

            _logger.Information("HID 測試工具已初始化");
        }

        #region 屬性

        /// <summary>
        /// 報告 ID 列表
        /// </summary>
        [ObservableProperty]
        private ObservableCollection<string> _reportIdList;

        /// <summary>
        /// 選中的報告 ID 索引
        /// 0=Raw, 1=0xA1, 2=0xA3, 3=0xB0
        /// </summary>
        [ObservableProperty]
        private int _reportIdIndex = 1;

        partial void OnReportIdIndexChanged(int value)
        {
            // 接收過濾用的報告 ID
            ReceiveReportId = value switch
            {
                1 => 0xA1,
                2 => 0xA3,
                3 => 0xB0,
                _ => 0x00 // Raw 模式或未定義
            };
        }

        /// <summary>
        /// 接收資料過濾用的報告 ID (0xA1, 0xA3, 0xB0)
        /// 0x00 表示 Raw 模式
        /// </summary>
        [ObservableProperty]
        private byte _receiveReportId = 0xA1;

        /// <summary>
        /// 已發送總位元組數
        /// </summary>
        [ObservableProperty]
        private long _totalBytesSent = 0;

        /// <summary>
        /// 已接收總位元組數
        /// </summary>
        [ObservableProperty]
        private long _totalBytesReceived = 0;

        /// <summary>
        /// 是否在 HEX 顯示中加入空格
        /// </summary>
        [ObservableProperty]
        private bool _isSpaceBetweenBytes = true;

        /// <summary>
        /// 是否正在監控接收資料
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(MonitoringButtonContent))]
        [NotifyPropertyChangedFor(nameof(MonitoringButtonColor))]
        private bool _isMonitoring = false;

        public string MonitoringButtonContent => IsMonitoring ? "停止監控" : "開始監控";
        public SolidColorBrush MonitoringButtonColor => IsMonitoring ? Brushes.Red : Brushes.Green;

        /// <summary>
        /// 是否使用 Raw 模式發送 (不自動添加 ID)
        /// </summary>
        [ObservableProperty]
        private bool _isRawSend = false;

        /// <summary>
        /// 要發送的資料
        /// </summary>
        [ObservableProperty]
        private string _sendData = "";

        /// <summary>
        /// 是否使用十六進位模式發送（false=文字模式，true=Hex模式）
        /// </summary>
        [ObservableProperty]
        private bool _isSendHex = false;

        partial void OnSendDataChanged(string value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            // 只在 Hex 模式下過濾非十六進位字元
            if (IsSendHex)
            {
                string text = value.Replace(",", " ").Replace(" ", "");
                text = Regex.Replace(text, @"[^a-fA-F0-9\n ]", string.Empty).ToUpper();

                // 避免無限迴圈
                if (text != value)
                {
                    SendData = text;
                }
            }
        }

        /// <summary>
        /// 接收到的資料
        /// </summary>
        [ObservableProperty]
        private string _receiveData = "";

        /// <summary>
        /// 狀態訊息
        /// </summary>
        [ObservableProperty]
        private string _status = "準備就緒";

        /// <summary>
        /// 狀態顏色
        /// </summary>
        [ObservableProperty]
        private SolidColorBrush _statusColor = Brushes.Green;

        /// <summary>
        /// 是否以十六進位顯示接收資料
        /// </summary>
        [ObservableProperty]
        private bool _isReceiveHex = true;

        /// <summary>
        /// 是否自動捲動接收資料
        /// </summary>
        [ObservableProperty]
        private bool _isAutoScroll = true;

        /// <summary>
        /// 是否添加時間戳記
        /// </summary>
        [ObservableProperty]
        private bool _isAddTimeStamp = true;

        /// <summary>
        /// 是否啟用 USB 詳細日誌 (串接到 UsbConnectionViewModel)
        /// </summary>
        public bool IsUsbLoggingEnabled
        {
            get => _usbConnectionViewModel.IsLoggingEnabled;
            set
            {
                if (_usbConnectionViewModel.IsLoggingEnabled != value)
                {
                    _usbConnectionViewModel.IsLoggingEnabled = value;
                    OnPropertyChanged(nameof(IsUsbLoggingEnabled));
                }
            }
        }

        /// <summary>
        /// 發送資料長度 (bytes)
        /// </summary>
        [ObservableProperty]
        private int _dataLength = 60;

        /// <summary>
        /// 換行符列表
        /// </summary>
        [ObservableProperty]
        private ObservableCollection<string> _lineEndingList;

        /// <summary>
        /// 選中的換行符索引（0=LF, 1=CRLF）
        /// </summary>
        [ObservableProperty]
        private int _lineEndingIndex = 0;

        /// <summary>
        /// 當前選擇的換行符字串
        /// </summary>
        private string LineEnding => LineEndingIndex == 1 ? "\r\n" : "\n";

        #endregion

        #region 命令

        /// <summary>
        /// 發送 HID 報告命令
        /// </summary>
        [RelayCommand]
        private async Task SendHidReportAsync()
        {
            try
            {
                if (_usbDeviceManager.CurrentDevice == null || !_usbDeviceManager.IsConnected)
                {
                    UpdateStatus("請先連接 USB 設備", Brushes.Red);
                    _logger.Warning("HID 發送失敗：設備未連接");
                    return;
                }

                if (string.IsNullOrWhiteSpace(SendData))
                {
                    UpdateStatus("請輸入要發送的資料", Brushes.Orange);
                    return;
                }

                UpdateStatus("正在發送 HID 報告...", Brushes.Orange);

                // 移除非十六進位字元
                string hexData = Regex.Replace(SendData, @"[^a-fA-F0-9]", string.Empty).ToUpper();

                // 計算實際資料長度
                int byteCount = hexData.Length / 2;
                if (byteCount == 0)
                {
                    UpdateStatus("發送資料格式錯誤", Brushes.Red);
                    return;
                }

                // 限制為指定長度
                int actualByteCount = Math.Min(byteCount, DataLength);

                byte[] hidReport;

                if (IsRawSend)
                {
                    // Raw 模式：直接發送使用者輸入的 bytes
                    // 如果長度不足 64/65 bytes，HidSharp 可能會補零或報錯，視底層實作而定
                    // 這裡我們建立一個符合 ReportSize 的 buffer 並填入資料
                    hidReport = new byte[64];
                    for (int i = 0; i < actualByteCount && i < 64; i++)
                    {
                        hidReport[i] = Convert.ToByte(hexData.Substring(i * 2, 2), 16);
                    }
                    
                    // 發送 Raw Report
                    await _usbDeviceManager.CurrentDevice.SendReportAsync(hidReport);
                    UpdateStatus($"Raw 報告已發送 ({actualByteCount} bytes)", Brushes.Green);
                    _logger.Information($"已發送 Raw 報告, 長度={actualByteCount}");
                }
                else
                {
                    // 標準模式：封裝 Header
                    // HID 報告格式: [Report ID][Header][Length][Data...]
                    hidReport = new byte[64]; // 標準 HID 報告大小
                    hidReport[0] = 0xA1;              // 發送固定使用 0xA1
                    hidReport[1] = 0xAA;              // Header (可調整)
                    hidReport[2] = (byte)actualByteCount; // 資料長度

                    // 填充資料
                    for (int i = 0; i < actualByteCount && i < hexData.Length / 2; i++)
                    {
                        hidReport[3 + i] = Convert.ToByte(hexData.Substring(i * 2, 2), 16);
                    }

                    // 發送 HID 報告
                    await _usbDeviceManager.CurrentDevice.SendReportAsync(hidReport);
                    UpdateStatus($"HID 報告已發送 (ID=0xA1, {actualByteCount} bytes)", Brushes.Green);
                    _logger.Information($"已發送 HID 報告: ID=0xA1, 長度={actualByteCount}");
                }

                TotalBytesSent += actualByteCount;
            }
            catch (Exception ex)
            {
                UpdateStatus($"發送失敗：{ex.Message}", Brushes.Red);
                _logger.Error($"HID 報告發送失敗：{ex.Message}");
            }
        }

        /// <summary>
        /// 切換監控狀態命令
        /// </summary>
        [RelayCommand]
        private void ToggleMonitoring()
        {
            if (_usbDeviceManager.CurrentDevice == null || !_usbDeviceManager.IsConnected)
            {
                UpdateStatus("請先連接 USB 設備", Brushes.Red);
                return;
            }

            IsMonitoring = !IsMonitoring;

            if (IsMonitoring)
            {
                // 開始監控
                _usbDeviceManager.CurrentDevice.HidInputReceived += OnHidInputReceived;
                _usbDeviceManager.CurrentDevice.ReportParser.CommandReportReceived += OnCommandReportReceived;
                _usbDeviceManager.CurrentDevice.ReportParser.UartDataReceived += OnUartDataReceived;
                _usbDeviceManager.CurrentDevice.ReportParser.I2cDataReceived += OnI2cDataReceived;

                // 確保背景讀取已啟動
                _usbDeviceManager.CurrentDevice.StartBackgroundReading();

                UpdateStatus("監控已啟動", Brushes.Green);
                _logger.Information("HID 監控已啟動");
            }
            else
            {
                // 停止監控
                _usbDeviceManager.CurrentDevice.HidInputReceived -= OnHidInputReceived;
                _usbDeviceManager.CurrentDevice.ReportParser.CommandReportReceived -= OnCommandReportReceived;
                _usbDeviceManager.CurrentDevice.ReportParser.UartDataReceived -= OnUartDataReceived;
                _usbDeviceManager.CurrentDevice.ReportParser.I2cDataReceived -= OnI2cDataReceived;

                UpdateStatus("監控已停止", Brushes.Orange);
                _logger.Information("HID 監控已停止");
            }
        }

        /// <summary>
        /// 重置發送統計數據命令
        /// </summary>
        [RelayCommand]
        private void ResetTxStats()
        {
            TotalBytesSent = 0;
            UpdateStatus("發送統計已重置", Brushes.Green);
        }

        /// <summary>
        /// 重置接收統計數據命令
        /// </summary>
        [RelayCommand]
        private void ResetRxStats()
        {
            TotalBytesReceived = 0;
            UpdateStatus("接收統計已重置", Brushes.Green);
        }

        private void OnHidInputReceived(object? sender, HidInputReceivedEventArgs e)
        {
            // 只有在選擇 "Raw (全部)" 時顯示原始數據 (Index 0)
            if (ReportIdIndex != 0) return;

            // 在 Raw 模式下，跳過第一個位元組 (通常是 HidSharp 添加的 Report ID 0x00)
            if (e.Data != null && e.Data.Length > 1)
            {
                byte[] rawDataWithoutId = e.Data.Skip(1).ToArray();
                ProcessReceivedData(rawDataWithoutId, "RAW");
            }
        }

        private void OnCommandReportReceived(object? sender, byte[] data)
        {
            // 只有在選擇 "0xA1" 時顯示 (Index 1)
            if (ReportIdIndex != 1) return;

            ProcessReceivedData(data, "0xA1");
        }

        private void OnUartDataReceived(object? sender, byte[] data)
        {
            // 只有在選擇 "0xA3" 時顯示 (Index 2)
            if (ReportIdIndex != 2) return;

            ProcessReceivedData(data, "0xA3");
        }

        private void OnI2cDataReceived(object? sender, byte[] data)
        {
            // 只有在選擇 "0xB0" 時顯示 (Index 3)
            if (ReportIdIndex != 3) return;

            ProcessReceivedData(data, "0xB0");
        }

        private void ProcessReceivedData(byte[] data, string sourceId)
        {
            if (data == null || data.Length == 0) return;

            // 使用 Dispatcher 更新 UI
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                TotalBytesReceived += data.Length;

                StringBuilder sb = new StringBuilder();

                // 加入時間戳記
                if (IsAddTimeStamp)
                {
                    sb.Append($"[{DateTime.Now:HH:mm:ss.fff}] ");
                }

                string displayString;
                if (IsReceiveHex)
                {
                    // HEX 格式
                    string hexSeparator = IsSpaceBetweenBytes ? " " : "";
                    displayString = BitConverter.ToString(data).Replace("-", hexSeparator);
                }
                else
                {
                    // TEXT 格式 (使用 UTF-8 解碼，替換不可見字元)
                    // 這裡我們保留換行符以便閱讀，但對其他控制字元進行轉義或替換
                    try
                    {
                        // 嘗試解碼
                        string rawText = Encoding.UTF8.GetString(data);
                        // 為了避免顯示亂碼破壞排版，可以選擇過濾
                        // 這裡簡單處理：直接顯示，使用者切換 Text 模式通常是預期收到可讀文字
                        displayString = rawText; 
                        
                        // 如果不希望換行符破壞單行顯示結構（目前是每收到一包換一行），
                        // 可以考慮將換行符替換為 \n 或 \r\n 符號，或者讓它自然換行。
                        // 考慮到 ProcessReceivedData 最後有 sb.AppendLine()，
                        // 如果接收到的資料本身包含換行，可能會讓輸出看起來有多行。
                        // 為了保持 "[長度] 內容" 的格式，我們將換行符替換為可見符號可能是比較好的預設，
                        // 但如果是 UART Log，使用者可能希望看到原始換行。
                        
                        // 方案：Text 模式下，直接顯示原始字串（如果這是 Log）
                        // 但為了保留 "[Length]" 的前綴格式一致性，我們將其附加在最前面
                    }
                    catch
                    {
                        displayString = "(Decode Error)";
                    }
                }

                // 組合顯示字串: [長度] DATA
                // 為了區分每包資料，我們在前面加上長度標記
                sb.Append($"[{data.Length:D2}] {displayString}");

                // 只有在 Hex 模式或接收到的資料結尾沒有換行時，才強制換行
                // 或者統一行為：每收到一個 Packet 就換一行
                sb.AppendLine();
                
                ReceiveData += sb.ToString();

                // 自動捲動邏輯通常在 View 的 Code-behind 處理 (TextChanged 事件)
            });
        }

        /// <summary>
        /// 清除接收資料命令
        /// </summary>
        [RelayCommand]
        private void ClearReceiveData()
        {
            ReceiveData = "";
            _logger.Debug("已清除 HID 接收資料");
        }

        /// <summary>
        /// 發送命令字串命令 (用於 UART 協定測試)
        /// </summary>
        [RelayCommand]
        private async Task SendCommandAsync()
        {
            try
            {
                if (_usbDeviceManager.CurrentDevice == null || !_usbDeviceManager.IsConnected)
                {
                    UpdateStatus("請先連接 USB 設備", Brushes.Red);
                    return;
                }

                if (string.IsNullOrWhiteSpace(SendData))
                {
                    UpdateStatus("請輸入命令字串", Brushes.Orange);
                    return;
                }

                UpdateStatus("正在發送命令...", Brushes.Orange);

                // 將字串作為命令發送 (使用 UART 協定格式)
                // 保留換行符，並統一轉換為選定的換行符類型
                string command = SendData;

                // 將所有換行符統一為選定的類型
                command = command.Replace("\r\n", "\n");  // 先統一為 LF
                command = command.Replace("\n", LineEnding);  // 再轉換為選定的換行符

                await _usbDeviceManager.CurrentDevice.SendCommandAsync(command);
                
                // 計算發送的位元組數 (使用 ISO-8859-1，這是 HidDeviceInstance 預設使用的編碼)
                // 注意：這只是一個估算，因為 HidDeviceInstance 內部可能會處理 Hex 值
                // 但為了簡單起見，我們計算字串長度作為近似值
                // 如果需要精確值，應該讓 SendCommandAsync 回傳發送的位元組數
                TotalBytesSent += command.Length;

                UpdateStatus($"命令已發送: {command}", Brushes.Green);
                _logger.Information($"已發送命令: {command}");
            }
            catch (Exception ex)
            {
                UpdateStatus($"命令發送失敗：{ex.Message}", Brushes.Red);
                _logger.Error($"命令發送失敗：{ex.Message}");
            }
        }

        /// <summary>
        /// 讀取命令回應命令
        /// </summary>
        [RelayCommand]
        private async Task ReadResponseAsync()
        {
            try
            {
                if (_usbDeviceManager.CurrentDevice == null || !_usbDeviceManager.IsConnected)
                {
                    UpdateStatus("請先連接 USB 設備", Brushes.Red);
                    return;
                }

                UpdateStatus("正在等待回應...", Brushes.Orange);

                // 讀取命令回應 (使用超時機制)
                var readTask = _usbDeviceManager.CurrentDevice.ReportParser.WaitForCommandAsync();
                var timeoutTask = Task.Delay(1000);

                var completedTask = await Task.WhenAny(readTask, timeoutTask);

                if (completedTask == timeoutTask)
                {
                    UpdateStatus("讀取超時：未收到回應", Brushes.Orange);
                    return;
                }

                string response = await readTask;

                if (string.IsNullOrEmpty(response))
                {
                    UpdateStatus("讀取失敗：無回應", Brushes.Red);
                    return;
                }

                // 格式化輸出
                StringBuilder sb = new StringBuilder();

                if (IsAddTimeStamp)
                {
                    sb.Append($"[{DateTime.Now:HH:mm:ss.fff}] ");
                }

                sb.AppendLine(response);
                ReceiveData += sb.ToString();

                UpdateStatus($"已收到回應: {response}", Brushes.Green);
                _logger.Information($"已收到回應: {response}");
            }
            catch (Exception ex)
            {
                UpdateStatus($"讀取回應失敗：{ex.Message}", Brushes.Red);
                _logger.Error($"讀取回應失敗：{ex.Message}");
            }
        }

        /// <summary>
        /// 載入發送資料命令
        /// </summary>
        [RelayCommand]
        private void LoadTxData()
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
                    Title = "載入發送資料"
                };

                if (dialog.ShowDialog() == true)
                {
                    string content = File.ReadAllText(dialog.FileName);
                    
                    // 如果檔案內容是 HEX 格式且當前不是 HEX 模式，或反之，這裡不做轉換，直接載入
                    // 使用者需要自行切換模式
                    SendData = content;
                    
                    UpdateStatus($"已載入檔案: {Path.GetFileName(dialog.FileName)}", Brushes.Green);
                    _logger.Information($"已從 {dialog.FileName} 載入發送資料");
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"載入失敗: {ex.Message}", Brushes.Red);
                _logger.Error($"載入發送資料失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 儲存發送資料命令
        /// </summary>
        [RelayCommand]
        private void SaveTxData()
        {
            try
            {
                if (string.IsNullOrEmpty(SendData))
                {
                    UpdateStatus("沒有資料可儲存", Brushes.Orange);
                    return;
                }

                var dialog = new SaveFileDialog
                {
                    Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
                    Title = "儲存發送資料",
                    FileName = "tx_data.txt"
                };

                if (dialog.ShowDialog() == true)
                {
                    File.WriteAllText(dialog.FileName, SendData);
                    UpdateStatus($"已儲存檔案: {Path.GetFileName(dialog.FileName)}", Brushes.Green);
                    _logger.Information($"已將發送資料儲存至 {dialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"儲存失敗: {ex.Message}", Brushes.Red);
                _logger.Error($"儲存發送資料失敗: {ex.Message}");
            }
        }

        /// <summary>
        /// 儲存接收資料命令
        /// </summary>
        [RelayCommand]
        private void SaveRxData()
        {
            try
            {
                if (string.IsNullOrEmpty(ReceiveData))
                {
                    UpdateStatus("沒有資料可儲存", Brushes.Orange);
                    return;
                }

                var dialog = new SaveFileDialog
                {
                    Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
                    Title = "儲存接收資料",
                    FileName = "rx_data.txt"
                };

                if (dialog.ShowDialog() == true)
                {
                    File.WriteAllText(dialog.FileName, ReceiveData);
                    UpdateStatus($"已儲存檔案: {Path.GetFileName(dialog.FileName)}", Brushes.Green);
                    _logger.Information($"已將接收資料儲存至 {dialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"儲存失敗: {ex.Message}", Brushes.Red);
                _logger.Error($"儲存接收資料失敗: {ex.Message}");
            }
        }

        #endregion

        #region 輔助方法

        /// <summary>
        /// 更新狀態訊息
        /// </summary>
        private void UpdateStatus(string message, SolidColorBrush color)
        {
            Status = message;
            StatusColor = color;
        }

        #endregion
    }
}
