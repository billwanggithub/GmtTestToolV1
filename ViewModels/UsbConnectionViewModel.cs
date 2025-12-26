using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;

namespace GmtTestTool.ViewModels;

/// <summary>
/// USB 連接管理 ViewModel
/// 完全獨立的模組，負責 USB 裝置掃描、連接、監控
/// </summary>
public partial class UsbConnectionViewModel : ObservableObject
{
    private readonly UsbDeviceManager _usbDeviceManager;
    private readonly ILogger _logger;

    /// <summary>從配置檔載入的原始 VID（用於自動連接）</summary>
    private int _configuredVid = 0;

    /// <summary>從配置檔載入的原始 PID（用於自動連接）</summary>
    private int _configuredPid = 0;

    /// <summary>連接狀態文字</summary>
    [ObservableProperty]
    private string _connectionStatus = "未連接";

    /// <summary>是否正在掃描</summary>
    [ObservableProperty]
    private bool _isScanning = false;

    /// <summary>選中的裝置</summary>
    [ObservableProperty]
    private HidDeviceInfo? _selectedDevice;

    /// <summary>VID (Vendor ID)</summary>
    [ObservableProperty]
    private string _vendorId = "0x1234";

    /// <summary>PID (Product ID)</summary>
    [ObservableProperty]
    private string _productId = "0x5678";

    /// <summary>認證命令（可選）</summary>
    [ObservableProperty]
    private string _authCommand = "";

    /// <summary>預期認證回應（可選）</summary>
    [ObservableProperty]
    private string _authResponse = "";

    /// <summary>是否啟用自動連接</summary>
    [ObservableProperty]
    private bool _isAutoConnectEnabled = true;

    /// <summary>可用的 USB HID 裝置列表</summary>
    public ObservableCollection<HidDeviceInfo> AvailableDevices => _usbDeviceManager.AvailableDevices;

    /// <summary>是否已連接</summary>
    public bool IsConnected => _usbDeviceManager.IsConnected;

    /// <summary>當前裝置配置</summary>
    public HidDeviceConfig? CurrentDeviceConfig => _usbDeviceManager.CurrentDeviceConfig;

    public UsbConnectionViewModel(UsbDeviceManager usbDeviceManager, ILogger logger)
    {
        _usbDeviceManager = usbDeviceManager;
        _logger = logger;

        // 訂閱連接狀態變更事件
        _usbDeviceManager.ConnectionStateChanged += OnConnectionStateChanged;
        _usbDeviceManager.DeviceConnected += OnDeviceConnected;
        _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;
        _usbDeviceManager.LogMessageReceived += OnLogMessageReceived;

        _logger.Information("UsbConnectionViewModel 已初始化");

        // 從 system.json 載入 VID/PID 和自動連接設定
        LoadVidPidFromSystemConfig();

        // 啟動時自動掃描裝置（延遲到 UI 執行緒上執行，避免跨執行緒綁定問題）
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () => await ScanDevicesAsync());
    }

    /// <summary>
    /// 掃描可用的 USB HID 裝置
    /// </summary>
    [RelayCommand]
    private async Task ScanDevicesAsync()
    {
        try
        {
            IsScanning = true;
            ConnectionStatus = "正在掃描 USB 裝置...";

            var devices = await _usbDeviceManager.ScanDevicesAsync();

            ConnectionStatus = $"找到 {devices.Count} 個 USB HID 裝置";
            _logger.Information($"USB 裝置掃描完成，找到 {devices.Count} 個裝置");

            // 如果有裝置且沒有選中，自動選中第一個
            if (devices.Count > 0 && SelectedDevice == null)
            {
                SelectedDevice = devices[0];
            }

            // 掃描完成後嘗試自動連接
            await TryAutoConnectAsync();
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"掃描失敗: {ex.Message}";
            _logger.Exception("USB 裝置掃描失敗", ex);
        }
        finally
        {
            IsScanning = false;
        }
    }

    /// <summary>
    /// 連接到選中的 USB 裝置
    /// </summary>
    [RelayCommand]
    private void Connect()
    {
        try
        {
            if (SelectedDevice == null)
            {
                ConnectionStatus = "請先選擇要連接的裝置";
                _logger.Warning("嘗試連接，但未選擇裝置");
                return;
            }

            ConnectionStatus = $"正在連接到 {SelectedDevice.ProductName}...";
            _logger.Information($"嘗試連接到 USB 裝置: {SelectedDevice.ProductName} (VID=0x{SelectedDevice.VendorId:X4}, PID=0x{SelectedDevice.ProductId:X4})");

            // 解析 VID 和 PID（如果使用者手動輸入）
            int vid = ParseHexValue(VendorId, SelectedDevice.VendorId);
            int pid = ParseHexValue(ProductId, SelectedDevice.ProductId);

            // 準備認證參數
            string? authCmd = string.IsNullOrWhiteSpace(AuthCommand) ? null : AuthCommand;
            string? authResp = string.IsNullOrWhiteSpace(AuthResponse) ? null : AuthResponse;

            // 連接裝置
            bool success = _usbDeviceManager.Connect(vid, pid, authCmd, authResp);

            if (success)
            {
                ConnectionStatus = $"已連接到 {SelectedDevice.ProductName}";
                _logger.Notice($"成功連接到 USB 裝置: {SelectedDevice.ProductName}");

                // 開始監控裝置插拔
                _usbDeviceManager.StartMonitoring();

                OnPropertyChanged(nameof(IsConnected));
            }
            else
            {
                ConnectionStatus = "連接失敗";
                _logger.Error("USB 裝置連接失敗");
            }
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"連接錯誤: {ex.Message}";
            _logger.Exception("USB 裝置連接時發生錯誤", ex);
        }
    }

    /// <summary>
    /// 斷開 USB 連接
    /// </summary>
    [RelayCommand]
    private void Disconnect()
    {
        try
        {
            _usbDeviceManager.StopMonitoring();
            _usbDeviceManager.Disconnect();

            ConnectionStatus = "已斷開連接";
            _logger.Information("已斷開 USB 連接");

            OnPropertyChanged(nameof(IsConnected));
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"斷開連接錯誤: {ex.Message}";
            _logger.Exception("斷開 USB 連接時發生錯誤", ex);
        }
    }

    /// <summary>
    /// 當選中的裝置變更時，更新 VID 和 PID
    /// </summary>
    partial void OnSelectedDeviceChanged(HidDeviceInfo? value)
    {
        if (value != null)
        {
            VendorId = $"0x{value.VendorId:X4}";
            ProductId = $"0x{value.ProductId:X4}";
            _logger.Debug($"選中裝置: {value.ProductName} (VID={VendorId}, PID={ProductId})");
        }
    }

    /// <summary>
    /// 解析十六進位字串為整數
    /// </summary>
    private int ParseHexValue(string hexString, int defaultValue)
    {
        try
        {
            // 移除 "0x" 前綴
            string cleanHex = hexString.Replace("0x", "").Replace("0X", "").Trim();

            if (int.TryParse(cleanHex, System.Globalization.NumberStyles.HexNumber, null, out int result))
            {
                return result;
            }
        }
        catch
        {
            // 解析失敗，使用預設值
        }

        return defaultValue;
    }

    private void OnConnectionStateChanged(object? sender, HidConnectionState state)
    {
        // 在 UI 執行緒上更新狀態
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            ConnectionStatus = $"連接狀態: {state}";
            OnPropertyChanged(nameof(IsConnected));
        });
    }

    private void OnDeviceConnected(object? sender, string deviceName)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            ConnectionStatus = $"裝置已連接: {deviceName}";
        });
    }

    private void OnDeviceDisconnected(object? sender, EventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            ConnectionStatus = "裝置已斷開";
            OnPropertyChanged(nameof(IsConnected));
        });
    }

    private void OnLogMessageReceived(object? sender, string message)
    {
        _logger.Debug($"[USB] {message}");
    }

    /// <summary>
    /// 從 system.json 載入 VID/PID 和自動連接設定
    /// </summary>
    private void LoadVidPidFromSystemConfig()
    {
        try
        {
            if (File.Exists("system.json"))
            {
                var sysCfg = SystemConfigLoader.Load();

                // 保存原始配置值（用於自動連接）
                _configuredVid = sysCfg.Vid;
                _configuredPid = sysCfg.Pid;

                // 更新 UI 顯示
                VendorId = $"0x{sysCfg.Vid:X4}";
                ProductId = $"0x{sysCfg.Pid:X4}";
                IsAutoConnectEnabled = sysCfg.EnableAutoConnect;

                // 載入認證參數（如果有設定）
                if (!string.IsNullOrWhiteSpace(sysCfg.AuthCommand))
                {
                    AuthCommand = sysCfg.AuthCommand;
                }
                if (!string.IsNullOrWhiteSpace(sysCfg.AuthResponse))
                {
                    AuthResponse = sysCfg.AuthResponse;
                }

                _logger.Information($"已從 system.json 載入配置: VID={VendorId}, PID={ProductId}, AutoConnect={IsAutoConnectEnabled}");
            }
            else
            {
                _logger.Warning("system.json 檔案不存在，使用預設 VID/PID");
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"載入 system.json 失敗: {ex.Message}");
        }
    }

    /// <summary>
    /// 嘗試自動連接到 USB 設備（使用 system.json 中配置的 VID/PID）
    /// </summary>
    private async Task TryAutoConnectAsync()
    {
        // 檢查是否啟用自動連接
        if (!IsAutoConnectEnabled)
        {
            _logger.Debug("自動連接已停用，跳過自動連接");
            return;
        }

        // 檢查是否已經連接
        if (IsConnected)
        {
            _logger.Debug("設備已連接，跳過自動連接");
            return;
        }

        try
        {
            // 等待一小段時間，確保掃描完全完成
            await Task.Delay(500);

            // 使用從 system.json 載入的配置值（而不是 UI 顯示的值）
            int vid = _configuredVid;
            int pid = _configuredPid;

            if (vid == 0 || pid == 0)
            {
                _logger.Warning($"未從 system.json 載入有效的 VID/PID (VID={vid}, PID={pid})，跳過自動連接");
                return;
            }

            // 檢查設備是否可用
            bool isAvailable = _usbDeviceManager.CheckDeviceAvailable(vid, pid);
            if (!isAvailable)
            {
                _logger.Debug($"未找到配置的設備 (VID=0x{vid:X4}, PID=0x{pid:X4})，跳過自動連接");
                return;
            }

            _logger.Information($"檢測到配置的 USB 設備 (VID=0x{vid:X4}, PID=0x{pid:X4})，嘗試自動連接...");

            // 準備認證參數
            string? authCmd = string.IsNullOrWhiteSpace(AuthCommand) ? null : AuthCommand;
            string? authResp = string.IsNullOrWhiteSpace(AuthResponse) ? null : AuthResponse;

            // 嘗試連接
            bool success = _usbDeviceManager.Connect(vid, pid, authCmd, authResp);

            if (success)
            {
                ConnectionStatus = "自動連接成功";
                _logger.Notice($"自動連接成功: VID=0x{vid:X4}, PID=0x{pid:X4}");

                // 開始監控裝置插拔
                _usbDeviceManager.StartMonitoring();

                OnPropertyChanged(nameof(IsConnected));
            }
            else
            {
                _logger.Warning("自動連接失敗");
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"自動連接時發生錯誤: {ex.Message}");
        }
    }

    /// <summary>
    /// 從 system.json 載入系統配置
    /// </summary>
    [RelayCommand]
    private void LoadSystemConfig()
    {
        try
        {
            if (!File.Exists("system.json"))
            {
                ConnectionStatus = "system.json 檔案不存在";
                _logger.Warning("system.json 檔案不存在");
                return;
            }

            var sysCfg = SystemConfigLoader.Load();
            VendorId = $"0x{sysCfg.Vid:X4}";
            ProductId = $"0x{sysCfg.Pid:X4}";
            IsAutoConnectEnabled = sysCfg.EnableAutoConnect;

            if (!string.IsNullOrWhiteSpace(sysCfg.AuthCommand))
                AuthCommand = sysCfg.AuthCommand;
            if (!string.IsNullOrWhiteSpace(sysCfg.AuthResponse))
                AuthResponse = sysCfg.AuthResponse;

            ConnectionStatus = "已載入 system.json 配置";
            _logger.Information($"已從 system.json 載入配置: VID={VendorId}, PID={ProductId}");
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"載入配置失敗: {ex.Message}";
            _logger.Exception("載入 system.json 失敗", ex);
        }
    }

    /// <summary>
    /// 儲存當前配置到 system.json
    /// </summary>
    [RelayCommand]
    private void SaveSystemConfig()
    {
        try
        {
            // 解析 VID/PID
            int vid = ParseHexValue(VendorId, 0);
            int pid = ParseHexValue(ProductId, 0);

            if (vid == 0 || pid == 0)
            {
                ConnectionStatus = "無效的 VID/PID，無法儲存";
                _logger.Warning($"無效的 VID/PID: VID={VendorId}, PID={ProductId}");
                return;
            }

            var sysCfg = new SystemConfig
            {
                Vid = vid,
                Pid = pid,
                EnableAutoConnect = IsAutoConnectEnabled,
                AuthCommand = string.IsNullOrWhiteSpace(AuthCommand) ? null : AuthCommand,
                AuthResponse = string.IsNullOrWhiteSpace(AuthResponse) ? null : AuthResponse
            };

            SystemConfigLoader.Save(sysCfg);

            ConnectionStatus = "已儲存到 system.json";
            _logger.Information($"已儲存配置到 system.json: VID={VendorId}, PID={ProductId}");
        }
        catch (Exception ex)
        {
            ConnectionStatus = $"儲存配置失敗: {ex.Message}";
            _logger.Exception("儲存 system.json 失敗", ex);
        }
    }
}
