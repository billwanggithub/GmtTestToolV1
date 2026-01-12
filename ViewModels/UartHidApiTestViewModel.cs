using System;
using System.Collections.ObjectModel;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels
{
    public partial class UartHidApiTestViewModel : ObservableObject, IDisposable
    {
        private readonly IUartProtocolService _uartService;
        private readonly ILogger _logger;
        private readonly UsbDeviceManager _usbDeviceManager;

        [ObservableProperty]
        private uint _baudRate = 115200;

        [ObservableProperty]
        private int _parity = 0; // 0=None, 1=Odd, 2=Even

        [ObservableProperty]
        private int _stopBits = 0; // 0=1, 1=2

        [ObservableProperty]
        private int _selectedPort = 0;

        [ObservableProperty]
        private string _binaryHexInput = "55 AA 01 02 03";

        [ObservableProperty]
        private string _rawTextInput = "Hello UART";

        [ObservableProperty]
        private uint _regAddress = 0x00;

        [ObservableProperty]
        private uint _regValue = 0x00;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private string _receiveData = "";

        [ObservableProperty]
        private string _readFormat = "String"; // String, Hex

        [ObservableProperty]
        private bool _isAutoScroll = true;

        [ObservableProperty]
        private bool _isAddTimeStamp = true;

        public ObservableCollection<string> ApiLog { get; } = new ObservableCollection<string>();

        public UartHidApiTestViewModel(IUartProtocolService uartService, UsbDeviceManager usbDeviceManager, ILogger logger)
        {
            _uartService = uartService ?? throw new ArgumentNullException(nameof(uartService));
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            
            // 訂閱連接事件
            _usbDeviceManager.DeviceConnected += OnDeviceConnected;
            _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;

            // 如果已連接，設定監控
            if (_usbDeviceManager.IsConnected)
            {
                SetupMonitoring();
            }

            AddLog("UART HID API Test ViewModel Initialized.");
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

            App.Current?.Dispatcher?.InvokeAsync(() =>
            {
                StringBuilder sb = new StringBuilder();

                if (IsAddTimeStamp)
                {
                    sb.Append($"[{DateTime.Now:HH:mm:ss.fff}] ");
                }

                string displayString;
                if (ReadFormat == "Hex")
                {
                    // 格式化為 XX XX XX
                    displayString = BitConverter.ToString(data).Replace("-", " ");
                }
                else
                {
                    try
                    {
                        displayString = Encoding.UTF8.GetString(data);
                    }
                    catch
                    {
                        displayString = "(Decode Error)";
                    }
                }

                sb.Append(displayString);
                
                // 處理換行：
                // 1. 如果是 Hex 模式，通常每批資料後補換行以便閱讀
                // 2. 如果是 String 模式且開啟時間戳記，且結尾沒換行，則補換行
                if (ReadFormat == "Hex" || (IsAddTimeStamp && !displayString.EndsWith("\n") && !displayString.EndsWith("\r")))
                {
                    sb.AppendLine();
                }

                ReceiveData += sb.ToString();

                // 限制緩衝區大小 (例如 10KB)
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
        }

        private void AddLog(string message)
        {
            var dispatcher = App.Current?.Dispatcher;
            if (dispatcher == null) return;

            dispatcher.InvokeAsync(() =>
            {
                string timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                ApiLog.Insert(0, $"[{timestamp}] {message}");
                if (ApiLog.Count > 100) ApiLog.RemoveAt(ApiLog.Count - 1);
            });
        }

        [RelayCommand]
        private async Task InitializeAsync()
        {
            IsBusy = true;
            try
            {
                AddLog($"Initializing UART: Baud={BaudRate}, Parity={Parity}, Stop={StopBits}");
                await _uartService.InitializeAsync(BaudRate, Parity, StopBits);
                AddLog("UART Initialization Command Sent.");
            }
            catch (Exception ex)
            {
                AddLog($"Error: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task DeinitializeAsync()
        {
            IsBusy = true;
            try
            {
                AddLog("Deinitializing UART...");
                await _uartService.DeinitializeAsync();
                AddLog("UART Deinitialization Command Sent.");
            }
            catch (Exception ex)
            {
                AddLog($"Error: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task SelectPortAsync()
        {
            IsBusy = true;
            try
            {
                AddLog($"Selecting UART Port: {SelectedPort}");
                await _uartService.SelectPortAsync(SelectedPort);
                AddLog("Port Selection Command Sent.");
            }
            catch (Exception ex)
            {
                AddLog($"Error: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task SendBinaryAsync()
        {
            if (string.IsNullOrWhiteSpace(BinaryHexInput)) return;
            IsBusy = true;
            try
            {
                AddLog($"Sending Binary (Hex): {BinaryHexInput}");
                await _uartService.SendBinaryDataAsync(BinaryHexInput);
                AddLog("Binary Data Sent.");
            }
            catch (Exception ex)
            {
                AddLog($"Error: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task SendRawAsync()
        {
            if (string.IsNullOrWhiteSpace(RawTextInput)) return;
            IsBusy = true;
            try
            {
                AddLog($"Sending Raw Text: {RawTextInput}");
                await _uartService.SendRawDataAsync(RawTextInput);
                AddLog("Raw Text Sent.");
            }
            catch (Exception ex)
            {
                AddLog($"Error: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task ReadRegisterAsync()
        {
            IsBusy = true;
            try
            {
                AddLog($"Reading Register: 0x{RegAddress:X2}");
                uint value = await _uartService.ReadRegisterAsync(RegAddress);
                RegValue = value;
                AddLog($"Read Result: 0x{value:X2}");
            }
            catch (Exception ex)
            {
                AddLog($"Error: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task WriteRegisterAsync()
        {
            IsBusy = true;
            try
            {
                AddLog($"Writing Register: 0x{RegAddress:X2} = 0x{RegValue:X2}");
                await _uartService.WriteRegisterAsync(RegAddress, RegValue);
                AddLog("Write Command Sent.");
            }
            catch (Exception ex)
            {
                AddLog($"Error: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private void ClearLog()
        {
            ApiLog.Clear();
            AddLog("Log Cleared.");
        }

        [RelayCommand]
        private void ClearReceiveData()
        {
            ReceiveData = "";
        }
    }
}
