using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Views;
using GmtTestTool.Helpers;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 主視窗的 ViewModel
/// 負責應用程式級別的協調和視窗管理
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly RegisterViewViewModel _registerViewViewModel;
    private readonly UsbConnectionViewModel _usbConnectionViewModel;
    private readonly IOperationModeService _operationModeService;
    private readonly GmtTestTool.Services.Interfaces.IPlotService _plotService;
    private readonly GmtTestTool.Services.Infrastructure.LayoutSerializationService _layoutSerializationService;
    private readonly IHardwareInitializationService _hardwareInitializationService;
    private readonly GmtTestTool.Services.Interfaces.ISnapshotService _snapshotService;
    private readonly CommunityToolkit.Mvvm.Messaging.IMessenger _messenger;
    private readonly Services.Data.ChipDefinitionLoader _chipDefinitionLoader;
    private bool _isSyncing = false;

    [ObservableProperty]
    private System.Collections.ObjectModel.ObservableCollection<DeviceInfo> _availableDevices = new();

    /// <summary>
    /// 所有可用的晶片清單 (展平後的列表)
    /// </summary>
    [ObservableProperty]
    private System.Collections.ObjectModel.ObservableCollection<ChipData> _allChips = new();

    /// <summary>
    /// 在單一 ComboBox 中選中的晶片
    /// </summary>
    [ObservableProperty]
    private ChipData? _selectedAllChip;

    partial void OnSelectedAllChipChanged(ChipData? value)
    {
        if (value != null)
        {
            // 使用非同步方式選擇晶片
            _ = SelectChipAsync(value);
        }
    }

    [ObservableProperty]
    private DeviceInfo? _selectedDevice;

    partial void OnSelectedDeviceChanged(DeviceInfo? value)
    {
        if (value != null)
        {
            AvailableChips = new System.Collections.ObjectModel.ObservableCollection<ChipData>(value.Chips);
            // Auto-select first chip if available, this will trigger OnSelectedChipChanged
            SelectedChip = AvailableChips.FirstOrDefault();
        }
        else
        {
            AvailableChips.Clear();
            SelectedChip = null;
        }
    }

    [ObservableProperty]
    private System.Collections.ObjectModel.ObservableCollection<ChipData> _availableChips = new();

    [ObservableProperty]
    private ChipData? _selectedChip;

    partial void OnSelectedChipChanged(ChipData? value)
    {
        if (value != null)
        {
            _ = SelectChipAsync(value);

            // 同步更新 RegisterViewViewModel 的選中狀態
            if (SelectedDevice != null)
            {
                // 使用 Fire-and-forget 執行非同步同步，避免阻塞 UI
                _ = _registerViewViewModel.SelectChipByNameAsync(value.Name, SelectedDevice.Name);
            }
        }
    }

    [ObservableProperty]
    private PlotViewModel _plotVM;

    private ConsoleWindow? _consoleWindow;
    private ChipsEditorWindow? _chipsEditorWindow;
    private UsbConnectionWindow? _usbConnectionWindow;
    private I2cTestWindow? _i2cTestWindow;
    private HidTestWindow? _hidTestWindow;
    private UartTestWindow? _uartTestWindow;
    private UartCdcWindow? _uartCdcWindow;
    private PwmTestWindow? _pwmTestWindow;
    private GpioTestWindow? _gpioTestWindow;
    private FirmwareUpdateWindow? _firmwareUpdateWindow;
    private RegisterViewWindow? _registerViewWindow;
    private PlotTestWindow? _plotTestWindow;
    private M8322caTestWindow? _m8322caTestWindow;
    private UartHidApiTestWindow? _uartHidApiTestWindow;
    private MxxxxApiTestWindow? _mxxxxApiTestWindow;

    private bool _isCheckingFirmware = false;

    [ObservableProperty]
    private Interfaces.IChipFamilyViewModel? _currentFamilyViewModel;

    [ObservableProperty]
    private bool _isBusy;

    /// <summary>
    /// 選擇特定晶片型號 (非同步)
    /// </summary>
    [RelayCommand]
    private async Task SelectChipAsync(object? parameter)
    {
        if (parameter is not ChipData chip) return;
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            _logger.Debug($"正在切換晶片至: {chip.Name}");

            // 給予 UI 一點反應時間，並確保 IsBusy 狀態已傳播
            await Task.Delay(10);

            // Find the parent device name (Family)
            var device = AvailableDevices.FirstOrDefault(d => d.Chips.Contains(chip));
            if (device == null) return;
            
            string familyName = device.Name;
            
            // 1. Check if we need to switch Family ViewModel
            if (CurrentFamilyViewModel == null || CurrentFamilyViewModel.FamilyName != familyName)
            {
                // Dispose previous family VM to prevent resource leaks
                if (CurrentFamilyViewModel != null)
                {
                    CurrentFamilyViewModel.Dispose();
                }

                if (familyName.Equals("M8322", StringComparison.OrdinalIgnoreCase))
                {
                    CurrentFamilyViewModel = _serviceProvider.GetRequiredService<ViewModels.Families.M8322ViewModel>();
                }
                else
                {
                    // Use Generic Family VM
                    var genericFamily = _serviceProvider.GetRequiredService<ViewModels.Families.GenericChipFamilyViewModel>();
                    genericFamily.FamilyName = familyName;
                    CurrentFamilyViewModel = genericFamily;
                }
            }

            // 2. Select the specific chip within the family (Update the Content View)
            if (CurrentFamilyViewModel != null)
            {
                // 等待家族 ViewModel 完成晶片切換與相關 UI 初始化
                await CurrentFamilyViewModel.SelectChipAsync(chip.Name);
                
                // 模擬載入開銷，確保 UI 有鎖定感
                await Task.Delay(50);
            }

            // 3. 同步更新 RegisterViewViewModel 的選中狀態
            // 僅當變更源自 Main Window 時才通知對方，避免循環
            if (!_isSyncing)
            {
                _isSyncing = true;
                try
                {
                    await _registerViewViewModel.SelectChipByNameAsync(chip.Name, familyName);
                }
                finally
                {
                    _isSyncing = false;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"切換晶片失敗: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
            _logger.Debug($"晶片切換完成: {chip.Name}");
        }
    }

    /// <summary>
    /// 載入指定的晶片系列
    /// </summary>
    /// <param name="familyName">系列名稱 (如 M8322)</param>
    [RelayCommand]
    private async Task LoadChipFamilyAsync(string familyName)
    {
        try
        {
            _logger.Information($"正在載入晶片系列: {familyName}");
            IsBusy = true;

            // 模擬異步載入
            await Task.Delay(50);

            // 使用 DI 解析系列 ViewModel
            if (familyName.Equals("M8322", StringComparison.OrdinalIgnoreCase))
            {
                CurrentFamilyViewModel = _serviceProvider.GetRequiredService<ViewModels.Families.M8322ViewModel>();
            }
            else
            {
                _logger.Warning($"未知的晶片系列: {familyName}");
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"載入晶片系列失敗: {ex.Message}");
            CustomMessageBox.Show($"載入晶片系列失敗: {ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [ObservableProperty]
    private string _windowTitle = "GMT Test Tool";

    [ObservableProperty]
    private bool _isEditMode;

    partial void OnIsEditModeChanged(bool value)
    {
        _messenger.Send(new EditModeChangedMessage(value));
    }

    [ObservableProperty]
    private bool _preventSleepMode;

    partial void OnPreventSleepModeChanged(bool value)
    {
        var powerService = _serviceProvider.GetRequiredService<ISystemPowerService>();
        if (value)
            powerService.PreventSleep();
        else
            powerService.RestoreSleep();

        // 持久化到檔案
        var settings = SystemSettings.Load();
        settings.PreventSleepMode = value;
        SystemSettings.Save(settings);
    }

    /// <summary>
    /// 建構函式：使用 DI 注入所需服務
    /// </summary>
    public MainViewModel(ILogger logger,
                        IServiceProvider serviceProvider,
                        RegisterViewViewModel registerViewViewModel,
                        UsbConnectionViewModel usbConnectionViewModel,
                        IOperationModeService operationModeService,
                        GmtTestTool.Services.Interfaces.IPlotService plotService,
                        GmtTestTool.Services.Infrastructure.LayoutSerializationService layoutSerializationService,
                        IHardwareInitializationService hardwareInitializationService,
                        GmtTestTool.Services.Interfaces.ISnapshotService snapshotService,
                        PlotViewModel plotVM,
                        CommunityToolkit.Mvvm.Messaging.IMessenger messenger,
                        Services.Data.ChipDefinitionLoader chipDefinitionLoader)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _registerViewViewModel = registerViewViewModel;
        _usbConnectionViewModel = usbConnectionViewModel;  // 注入後立即初始化，觸發 USB 自動掃描
        _operationModeService = operationModeService;
        _plotService = plotService;
        _layoutSerializationService = layoutSerializationService;
        _hardwareInitializationService = hardwareInitializationService;
        _snapshotService = snapshotService;
        _plotVM = plotVM;
        _messenger = messenger;
        _chipDefinitionLoader = chipDefinitionLoader;

        // Load Chip Definitions
        var devices = _chipDefinitionLoader.LoadDefinitions();
        AvailableDevices = new System.Collections.ObjectModel.ObservableCollection<DeviceInfo>(devices);

        // Flatten all chips into a single collection for the UI
        foreach (var device in devices)
        {
            foreach (var chip in device.Chips)
            {
                AllChips.Add(chip);
            }
        }

        // 從設定載入初始值
        _preventSleepMode = SystemSettings.Load().PreventSleepMode;

        // 訂閱 RegisterViewViewModel 選中晶片變更 (反向同步)
        _registerViewViewModel.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(RegisterViewViewModel.SelectedChip) && !_isSyncing)
            {
                var chipInfo = _registerViewViewModel.SelectedChip;
                if (chipInfo != null)
                {
                    _isSyncing = true;
                    try
                    {
                        // 根據名稱從 AllChips 中尋找對應的 ChipData
                        var target = AllChips.FirstOrDefault(c => c.Name.Equals(chipInfo.Name, StringComparison.OrdinalIgnoreCase));
                        if (target != null && SelectedAllChip != target)
                        {
                            SelectedAllChip = target;
                        }
                    }
                    finally
                    {
                        _isSyncing = false;
                    }
                }
            }
        };

        // 訂閱操作模式變更，更新狀態列
        _operationModeService.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode) ||
                e.PropertyName == nameof(IOperationModeService.ModeStatusText))
            {
                OnPropertyChanged(nameof(OperationModeStatusText));
                OnPropertyChanged(nameof(IsBackDoorOrEngineeringMode));

                // 安全機制：切換至 UserMode 時自動停用拖拽功能
                if (_operationModeService.CurrentMode == OperationMode.UserMode)
                {
                    IsEditMode = false;
                }
            }
        };

        // 訂閱 USB 連接狀態變更，以更新狀態列和視窗標題
        _usbConnectionViewModel.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(UsbConnectionViewModel.IsConnected) ||
                e.PropertyName == nameof(UsbConnectionViewModel.ConnectedDeviceName))
            {
                OnPropertyChanged(nameof(UsbIsConnected));
                OnPropertyChanged(nameof(UsbConnectionStatusText));
                UpdateWindowTitle();
            }
            else if (e.PropertyName == nameof(UsbConnectionViewModel.ConnectionStatus))
            {
                OnPropertyChanged(nameof(UsbConnectionDetails));
            }
            else if (e.PropertyName == nameof(UsbConnectionViewModel.FirmwareVersion))
            {
                UpdateWindowTitle();
            }
        };
    }

    /// <summary>
    /// 執行啟動流程：USB 自動偵測 -> 檢查韌體版本 -> 硬體初始化 -> 載入 Chip JSON 檔案
    /// </summary>
    public async Task PerformStartupFlowAsync()
    {
        _logger.Debug("開始執行啟動流程...");

        // 步驟 1: USB 自動偵測 (等待 UsbConnectionViewModel 的初始偵測完成)
        _logger.Information("步驟 1: 正在執行 USB 自動偵測...");
        await _usbConnectionViewModel.InitialDetectionTask;

        // 步驟 2: 檢查韌體版本 (如果已連接)
        if (UsbIsConnected)
        {
            _logger.Information("步驟 2: 正在檢查韌體版本...");

            // 等待韌體版本號 (最多等待 2 秒)
            int waitCount = 0;
            while (string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion) && waitCount < 20)
            {
                await Task.Delay(100);
                waitCount++;
            }

            if (!string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion))
            {
                await CheckForFirmwareUpdateAsync();
            }
            else
            {
                _logger.Warning("步驟 2: 無法獲取韌體版本號，跳過檢查");
            }
        }
        else
        {
            _logger.Information("步驟 2: 跳過韌體版本檢查 (未連接裝置)");
        }

        // 步驟 3: 硬體初始化 (僅在 Normal 模式連線下執行)
        if (UsbIsConnected)
        {
            _logger.Information("步驟 3: 正在執行硬體初始化序列...");
            try
            {
                await _hardwareInitializationService.InitializeHardwareAsync();
                _logger.Notice("步驟 3: 硬體初始化序列執行成功");
            }
            catch (Exception ex)
            {
                _logger.Error($"步驟 3: 硬體初始化失敗: {ex.Message}");
            }
        }
        else
        {
            _logger.Information("步驟 3: 跳過硬體初始化 (未連接裝置)");
        }

        // 步驟 4: 載入 Chip JSON 檔案
        _logger.Debug("步驟 4: 正在載入 Chip JSON 檔案...");
        await InitializeRegisterViewAsync();

        _logger.Information("啟動流程完成。");
    }

    /// <summary>
    /// 初始化暫存器檢視器 (由 MainWindow 載入後呼叫)
    /// </summary>
    public async Task InitializeRegisterViewAsync()
    {
        _registerViewViewModel.MainViewModel = this;
        await _registerViewViewModel.InitializeAsync();
    }

    private void UpdateWindowTitle()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        string appVersionStr = $"v{version?.Major}.{version?.Minor}.{version?.Build}.{version?.Revision}";
        string baseTitle = $"GMT Test Tool {appVersionStr}";

        if (!string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion))
        {
            WindowTitle = $"{baseTitle} - FW: {_usbConnectionViewModel.FirmwareVersion}";
        }
        else
        {
            WindowTitle = baseTitle;
        }
    }

    [RelayCommand]
    private void ToggleBackDoorMode()
    {
        if (_operationModeService.CurrentMode == OperationMode.BackDoorMode)
        {
            _operationModeService.CurrentMode = OperationMode.UserMode;
        }
        else
        {
            _operationModeService.CurrentMode = OperationMode.BackDoorMode;
        }
    }

    [RelayCommand]
    private void ToggleEngineeringMode()
    {
        if (_operationModeService.CurrentMode == OperationMode.EngineeringMode)
        {
            _operationModeService.CurrentMode = OperationMode.UserMode;
        }
        else
        {
            _operationModeService.CurrentMode = OperationMode.EngineeringMode;
        }
    }

    private EncryptionMethod _selectedEncryptionMethod = EncryptionMethod.XOR;

    /// <summary>
    /// 目前選用的加密模式 (僅存於記憶體，重啟後恢復預設)
    /// </summary>
    public EncryptionMethod SelectedEncryptionMethod
    {
        get => _selectedEncryptionMethod;
        set
        {
            if (_selectedEncryptionMethod != value)
            {
                _selectedEncryptionMethod = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsAesMethodSelected));
                OnPropertyChanged(nameof(IsXorMethodSelected));
                _logger.Information($"加密模式已切換為: {value}");
            }
        }
    }

    public bool IsAesMethodSelected
    {
        get => SelectedEncryptionMethod == EncryptionMethod.AES;
        set { if (value) SelectedEncryptionMethod = EncryptionMethod.AES; }
    }

    public bool IsXorMethodSelected
    {
        get => SelectedEncryptionMethod == EncryptionMethod.XOR;
        set { if (value) SelectedEncryptionMethod = EncryptionMethod.XOR; }
    }

    /// <summary>
    /// 是否啟用日誌加密 (綁定至 Registry)
    /// </summary>
    public bool IsLogEncryptionEnabled
    {
        get
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(GlobalConstants.RegistryPath);
                var val = key?.GetValue(GlobalConstants.Security.RegValue_EnableLogEncryption);
                return val == null || (int)val != 0;
            }
            catch
            {
                return true;
            }
        }
        set
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath);
                key?.SetValue(GlobalConstants.Security.RegValue_EnableLogEncryption, value ? 1 : 0);

                // 同步更新 LoggerService 快取
                _logger.IsEncryptionEnabled = value;
                OnPropertyChanged();
                _logger.Information($"日誌加密狀態已變更為: {(value ? "啟用" : "停用")}");
            }
            catch (Exception ex)
            {
                _logger.Error($"無法儲存日誌加密設定: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 手動加密檔案命令
    /// </summary>
    [RelayCommand]
    private async Task EncryptFileAsync()
    {
        string? inputFile = FileHelper.ShowLoadFileDialog("log", $"選擇要加密的原始檔案 ({SelectedEncryptionMethod})");
        if (string.IsNullOrEmpty(inputFile)) return;

        string? outputFile = FileHelper.ShowSaveFileDialog("enc", "選擇加密後的儲存路徑", Path.GetFileNameWithoutExtension(inputFile) + ".enc");
        if (string.IsNullOrEmpty(outputFile)) return;

        try
        {
            if (SelectedEncryptionMethod == EncryptionMethod.XOR)
            {
                byte[] data = await Task.Run(() => File.ReadAllBytes(inputFile));
                byte[] encrypted = FileHelper.Xor(data);
                await File.WriteAllBytesAsync(outputFile, encrypted);
            }
            else
            {
                await Task.Run(() => FileHelper.EncryptFile(inputFile, outputFile));
            }

            CustomMessageBox.Show($"{SelectedEncryptionMethod} 加密成功！", "成功", MsgBoxButton.OK, MsgBoxImage.Information);
            _logger.Information($"{SelectedEncryptionMethod} 檔案加密成功: {inputFile} -> {outputFile}");
        }
        catch (Exception ex)
        {
            _logger.Error($"加密失敗: {ex.Message}");
            CustomMessageBox.Show($"加密失敗: {ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    /// <summary>
    /// 手動解密檔案命令
    /// </summary>
    [RelayCommand]
    private async Task DecryptFileAsync()
    {
        string? inputFile = FileHelper.ShowLoadFileDialog("log", $"選擇要解密的檔案 ({SelectedEncryptionMethod})");
        if (string.IsNullOrEmpty(inputFile)) return;

        string? outputFile = FileHelper.ShowSaveFileDialog("log", "選擇解密後的儲存路徑", Path.GetFileNameWithoutExtension(inputFile) + "_dec.log");
        if (string.IsNullOrEmpty(outputFile)) return;

        try
        {
            bool success = false;

            if (SelectedEncryptionMethod == EncryptionMethod.XOR)
            {
                byte[] encryptedData = await Task.Run(() => File.ReadAllBytes(inputFile));
                byte[] decryptedData = FileHelper.Xor(encryptedData);
                await File.WriteAllBytesAsync(outputFile, decryptedData);
                success = true;
            }
            else
            {
                success = await Task.Run(() => FileHelper.DecryptFile(inputFile, outputFile));
            }

            if (success)
            {
                CustomMessageBox.Show($"{SelectedEncryptionMethod} 解密成功！", "成功", MsgBoxButton.OK, MsgBoxImage.Information);
                _logger.Information($"{SelectedEncryptionMethod} 檔案解密成功: {inputFile} -> {outputFile}");
            }
            else
            {
                CustomMessageBox.Show("解密失敗，請檢查模式選擇、金鑰或檔案格式。", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"解密錯誤: {ex.Message}");
            CustomMessageBox.Show($"解密錯誤: {ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    public string OperationModeStatusText => _operationModeService.ModeStatusText;

    /// <summary>
    /// 是否為後門模式或工程模式（用於 UI 權限控制）
    /// </summary>
    public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;

    /// <summary>
    /// 載入檔案（轉發到 RegisterViewViewModel）
    /// </summary>
    [RelayCommand]
    private void LoadFile()
    {
        _registerViewViewModel.LoadFileCommand.Execute(null);
    }

    #region 生命週期命令

    /// <summary>
    /// 主視窗載入完成後的初始化命令
    /// </summary>
    [RelayCommand]
    private async Task InitializeAsync()
    {
        _logger.Notice("主視窗已載入，開始執行初始化...");

        // 延遲一點點時間以確保主視窗完全載入且 UI 執行緒穩定
        await Task.Delay(100);

        // 1. 首先開啟控制台，以便監看初始化過程中的日誌
        OpenConsole();

        // 2. 執行核心啟動流程：USB 自動偵測 -> 檢查韌體版本 -> 硬體初始化 -> 載入 Chip JSON
        // 所有涉及硬體設定的操作必須在此之前完成
        await PerformStartupFlowAsync();

        // 3. 在硬體初始化完成後，自動開啟除錯與測試工具視窗 (DEBUG/工程需求)
        // OpenI2cTest();
        // OpenUartTest();
        // OpenGpioTest();
        // OpenPwmTest();
        // OpenHidTest();
        // OpenUsbConnection();
        // OpenPlotTest();

        // 預設載入 M8322CA (如果存在)
        var defaultChip = AllChips.FirstOrDefault(c => c.Name.Equals("M8322CA", StringComparison.OrdinalIgnoreCase));
        if (defaultChip != null)
        {
            SelectedAllChip = defaultChip;
        }
    }

    /// <summary>
    /// 主視窗關閉時的清理命令
    /// </summary>
    [RelayCommand]
    private void Cleanup()
    {
        _logger.Notice("主視窗正在關閉，執行清理流程...");

        // 1. 關閉所有子視窗
        CloseAllChildWindows();

        // 2. 恢復系統休眠設定 (如果之前被停用的話)
        var powerService = _serviceProvider.GetService<ISystemPowerService>();
        powerService?.RestoreSleep();
    }

    #endregion

    #region 命令

    /// <summary>
    /// 打開暫存器檢視器窗口
    /// </summary>
    [RelayCommand]
    private void OpenRegisterView()
    {
        if (_registerViewWindow == null || !_registerViewWindow.IsLoaded)
        {
            _registerViewWindow = _serviceProvider.GetRequiredService<RegisterViewWindow>();
            _registerViewWindow.Show();
            _logger.Information("暫存器檢視器窗口已開啟");
        }
        else
        {
            _registerViewWindow.Activate();
            if (_registerViewWindow.WindowState == WindowState.Minimized)
                _registerViewWindow.WindowState = WindowState.Normal;
        }
    }

    /// <summary>
    /// 打開控制台窗口
    /// </summary>
    [RelayCommand]
    private void OpenConsole()
    {
        if (_consoleWindow == null || !_consoleWindow.IsLoaded)
        {
            // 從 DI 容器獲取 ConsoleWindow
            _consoleWindow = _serviceProvider.GetRequiredService<ConsoleWindow>();

            _consoleWindow.Closed += (s, e) =>
            {
                _logger.Information("控制台窗口已關閉");
                _consoleWindow = null;
            };
            _consoleWindow.Show();

            // 測試訊息
            _logger.Notice("控制台已啟動");
            _logger.Debug("日誌系統已就緒，所有除錯訊息將顯示在此");
        }
        else
        {
            _consoleWindow.Activate();
        }
    }

    /// <summary>
    /// 取得控制台窗口（供其他地方使用）
    /// </summary>
    public ConsoleWindow? GetConsoleWindow() => _consoleWindow;

    /// <summary>
    /// 關閉所有子視窗（主視窗關閉時呼叫）
    /// </summary>
    public void CloseAllChildWindows()
    {
        // 1. 關閉手動追蹤的特定功能視窗 (確保 ViewModel 狀態正確重置為 null)
        _consoleWindow?.Close();
        _chipsEditorWindow?.Close();
        _usbConnectionWindow?.Close();
        _i2cTestWindow?.Close();
        _hidTestWindow?.Close();
        _uartTestWindow?.Close();
        _uartCdcWindow?.Close();
        _pwmTestWindow?.Close();
        _gpioTestWindow?.Close();
        _firmwareUpdateWindow?.Close();
        _plotTestWindow?.Close();
        _m8322caTestWindow?.Close();
        _uartHidApiTestWindow?.Close();
        _mxxxxApiTestWindow?.Close();
        _registerViewWindow?.Close();

        // 2. 掃描並關閉所有殘留視窗 (Zombie Windows)
        // 使用 List 備份集合，避免在遍歷時修改集合導致異常
        var allWindows = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast<Window>(Application.Current.Windows));
        foreach (var window in allWindows)
        {
            // 不要關閉主視窗（通常此方法由 MainWindow_Closing 呼叫）
            if (window != Application.Current.MainWindow)
            {
                try
                {
                    window.Close();
                }
                catch (Exception ex)
                {
                    _logger.Debug($"關閉子視窗 {window.Title} 時發生錯誤: {ex.Message}");
                }
            }
        }
    }

    /// <summary>
    /// 打開 M8322CA 專用測試視窗
    /// </summary>
    [RelayCommand]
    private void OpenM8322caTest()
    {
        if (_m8322caTestWindow == null || !_m8322caTestWindow.IsLoaded)
        {
            var viewModel = _serviceProvider.GetRequiredService<M8322caViewModel>();

            // 強制執行一次初始綁定
            viewModel.UpdateBinding();

            _m8322caTestWindow = new M8322caTestWindow(viewModel); _m8322caTestWindow.Closed += (s, e) =>
{
    _logger.Information("M8322CA 測試窗口已關閉");
    _m8322caTestWindow = null;
};
            _m8322caTestWindow.Show();
            _logger.Information("M8322CA 測試窗口已開啟");
        }
        else
        {
            _m8322caTestWindow.Activate();
        }
    }
    /// <summary>
    /// 打開 UART over HID API 測試視窗
    /// </summary>
    [RelayCommand]
    private void OpenUartHidApiTest()
    {
        if (_uartHidApiTestWindow == null || !_uartHidApiTestWindow.IsLoaded)
        {
            _uartHidApiTestWindow = _serviceProvider.GetRequiredService<UartHidApiTestWindow>();
            _uartHidApiTestWindow.Closed += (s, e) =>
            {
                _logger.Information("UART HID API 測試窗口已關閉");

                // 釋放資源 (取消事件訂閱)
                if (_uartHidApiTestWindow.DataContext is IDisposable disposable)
                {
                    disposable.Dispose();
                }
                else if (_uartHidApiTestWindow.Content is FrameworkElement fe && fe.DataContext is IDisposable feDisposable)
                {
                    feDisposable.Dispose();
                }

                _uartHidApiTestWindow = null;
            };
            _uartHidApiTestWindow.Show();
            _logger.Information("UART HID API 測試窗口已開啟");
        }
        else
        {
            _uartHidApiTestWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 M8XXX API 測試視窗
    /// </summary>
    [RelayCommand]
    private void OpenMxxxxApiTest()
    {
        if (_mxxxxApiTestWindow == null || !_mxxxxApiTestWindow.IsLoaded)
        {
            _mxxxxApiTestWindow = _serviceProvider.GetRequiredService<MxxxxApiTestWindow>();
            _mxxxxApiTestWindow.Closed += (s, e) =>
            {
                _logger.Information("M8XXX API 測試窗口已關閉");
                _mxxxxApiTestWindow = null;
            };
            _mxxxxApiTestWindow.Show();
            _logger.Information("M8XXX API 測試窗口已開啟");
        }
        else
        {
            _mxxxxApiTestWindow.Activate();
        }
    }

    /// <summary>
    /// 打開晶片編輯器窗口
    /// </summary>
    [RelayCommand]
    private void OpenChipsEditor()
    {
        if (_chipsEditorWindow == null || !_chipsEditorWindow.IsLoaded)
        {
            // 從 DI 容器獲取 ChipsEditorWindow
            _chipsEditorWindow = _serviceProvider.GetRequiredService<ChipsEditorWindow>();

            _chipsEditorWindow.Closed += (s, e) =>
            {
                _logger.Information("晶片編輯器窗口已關閉");
                _chipsEditorWindow = null;
            };
            _chipsEditorWindow.Show();

            _logger.Information("晶片編輯器已開啟");
        }
        else
        {
            _chipsEditorWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 USB 連接管理窗口
    /// </summary>
    [RelayCommand]
    private void OpenUsbConnection()
    {
        if (_usbConnectionWindow == null || !_usbConnectionWindow.IsLoaded)
        {
            // 從 DI 容器獲取 UsbConnectionWindow
            _usbConnectionWindow = _serviceProvider.GetRequiredService<UsbConnectionWindow>();

            _usbConnectionWindow.Closed += (s, e) =>
            {
                _logger.Information("USB 連接管理窗口已關閉");
                _usbConnectionWindow = null;
            };
            _usbConnectionWindow.Show();

            _logger.Information("USB 連接管理窗口已開啟");
        }
        else
        {
            _usbConnectionWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 I2C 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenI2cTest()
    {
        if (_i2cTestWindow == null || !_i2cTestWindow.IsLoaded)
        {
            // 從 DI 容器獲取 I2cTestWindow
            _i2cTestWindow = _serviceProvider.GetRequiredService<I2cTestWindow>();

            _i2cTestWindow.Closed += (s, e) =>
            {
                _logger.Information("I2C 測試窗口已關閉");
                _i2cTestWindow = null;
            };
            _i2cTestWindow.Show();

            _logger.Information("I2C 測試窗口已開啟");
        }
        else
        {
            _i2cTestWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 HID 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenHidTest()
    {
        if (_hidTestWindow == null || !_hidTestWindow.IsLoaded)
        {
            // 從 DI 容器獲取 HidTestWindow
            _hidTestWindow = _serviceProvider.GetRequiredService<HidTestWindow>();

            _hidTestWindow.Closed += (s, e) =>
            {
                _logger.Information("HID 測試窗口已關閉");
                _hidTestWindow = null;
            };
            _hidTestWindow.Show();

            _logger.Information("HID 測試窗口已開啟");
        }
        else
        {
            _hidTestWindow.Activate();
        }
    }

    /// <summary>

    /// 打開 UART 測試窗口

    /// </summary>

    [RelayCommand]

    private void OpenUartTest()

    {

        if (_uartTestWindow == null || !_uartTestWindow.IsLoaded)

        {

            // 從 DI 容器獲取 UartTestWindow

            _uartTestWindow = _serviceProvider.GetRequiredService<UartTestWindow>();



            _uartTestWindow.Closed += (s, e) =>

            {

                _logger.Information("UART 測試窗口已關閉");

                _uartTestWindow = null;

            };

            _uartTestWindow.Show();



            _logger.Information("UART 測試窗口已開啟");

        }

        else

        {

            _uartTestWindow.Activate();

        }

    }

    /// <summary>
    /// 打開 UART over CDC 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenUartCdc()
    {
        if (_uartCdcWindow == null || !_uartCdcWindow.IsLoaded)
        {
            _uartCdcWindow = _serviceProvider.GetRequiredService<UartCdcWindow>();
            _uartCdcWindow.Closed += (s, e) =>
            {
                _logger.Information("UART CDC 測試窗口已關閉");
                _uartCdcWindow = null;
            };
            _uartCdcWindow.Show();
            _logger.Information("UART CDC 測試窗口已開啟");
        }
        else
        {
            _uartCdcWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 PWM 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenPwmTest()
    {
        if (_pwmTestWindow == null || !_pwmTestWindow.IsLoaded)
        {
            // 從 DI 容器獲取 PwmTestWindow
            _pwmTestWindow = _serviceProvider.GetRequiredService<PwmTestWindow>();

            _pwmTestWindow.Closed += (s, e) =>
            {
                _logger.Information("PWM 測試窗口已關閉");
                _pwmTestWindow = null;
            };
            _pwmTestWindow.Show();

            _logger.Information("PWM 測試窗口已開啟");
        }
        else
        {
            _pwmTestWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 GPIO 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenGpioTest()
    {
        if (_gpioTestWindow == null || !_gpioTestWindow.IsLoaded)
        {
            // 從 DI 容器獲取 GpioTestWindow
            _gpioTestWindow = _serviceProvider.GetRequiredService<GpioTestWindow>();

            _gpioTestWindow.Closed += (s, e) =>
            {
                _logger.Information("GPIO 測試窗口已關閉");
                _gpioTestWindow = null;
            };
            _gpioTestWindow.Show();

            _logger.Information("GPIO 測試窗口已開啟");
        }
        else
        {
            _gpioTestWindow.Activate();
        }
    }


    /// <summary>

    /// 打開韌體更新視窗

    /// </summary>
    [RelayCommand]
    private void OpenFirmwareUpdate()
    {
        if (_firmwareUpdateWindow == null || !_firmwareUpdateWindow.IsLoaded)
        {
            _firmwareUpdateWindow = _serviceProvider.GetRequiredService<FirmwareUpdateWindow>();
            _firmwareUpdateWindow.Closed += (s, e) =>
            {
                _logger.Information("韌體更新窗口已關閉");
                _firmwareUpdateWindow = null;
            };
            _firmwareUpdateWindow.Show();
            _logger.Information("韌體更新窗口已開啟");
        }
        else
        {
            _firmwareUpdateWindow.Activate();
        }
    }

    /// <summary>
    /// 打開 Plot 測試窗口
    /// </summary>
    [RelayCommand]
    private void OpenPlotTest()
    {
        if (_plotTestWindow == null || !_plotTestWindow.IsLoaded)
        {
            _plotTestWindow = _serviceProvider.GetRequiredService<PlotTestWindow>();
            _plotTestWindow.Closed += (s, e) =>
            {
                _logger.Information("Plot 測試窗口已關閉");

                // 停止模擬並釋放資源
                if (_plotTestWindow.DataContext is IDisposable disposable)
                {
                    disposable.Dispose();
                }

                _plotTestWindow = null;
            };
            _plotTestWindow.Show();
            _logger.Information("Plot 測試窗口已開啟");
        }
        else
        {
            _plotTestWindow.Activate();
        }
    }

    /// <summary>
    /// 提供對 RegisterViewViewModel 的訪問（供需要時使用）
    /// </summary>
    public RegisterViewViewModel RegisterView => _registerViewViewModel;

    /// <summary>
    /// 預覽目前的 UI 佈局 XAML
    /// </summary>
    [RelayCommand]
    private void PreviewLayout()
    {
        _logger.Information("正在擷取 UI 佈局...");

        // 1. 尋找目標容器
        // 我們優先尋找 M8322ca 測試視窗中的 CanvasListBox
        FrameworkElement? targetContainer = null;

        if (_m8322caTestWindow != null && _m8322caTestWindow.IsLoaded)
        {
            // 在 M8322caTestWindow 中尋找名為 "CanvasListBox" 的控制項
            targetContainer = FindControlInWindow<ListBox>(_m8322caTestWindow, "CanvasListBox");
        }

        if (targetContainer == null)
        {
            _logger.Warning("找不到支援拖放佈局的活動容器 (CanvasListBox)。");
            CustomMessageBox.Show("找不到支援拖放佈局的活動容器。\n請先開啟 M8322CA 測試視窗並切換至曲線調校頁面。", "擷取失敗", MsgBoxButton.OK, MsgBoxImage.Warning);
            return;
        }

        // 2. 執行序列化
        try
        {
            string xaml = _layoutSerializationService.SerializeToXaml(targetContainer);

            // 3. 顯示預覽視窗
            var previewVm = _serviceProvider.GetRequiredService<LayoutPreviewViewModel>();
            previewVm.XamlContent = xaml;
            previewVm.StatusMessage = $"已成功擷取容器: {targetContainer.Name}，包含 {((ListBox)targetContainer).Items.Count} 個項目。";

            var previewWindow = new LayoutPreviewWindow(previewVm)
            {
                Owner = Application.Current.MainWindow
            };
            previewWindow.ShowDialog();
        }
        catch (Exception ex)
        {
            _logger.Error($"擷取佈局時發生錯誤: {ex.Message}");
            CustomMessageBox.Show($"擷取佈局時發生錯誤: {ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    private T? FindControlInWindow<T>(DependencyObject parent, string name) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T control && (child as FrameworkElement)?.Name == name)
            {
                return control;
            }

            var result = FindControlInWindow<T>(child, name);
            if (result != null) return result;
        }
        return null;
    }

    /// <summary>
    /// USB 裝置是否已連接
    /// </summary>
    public bool UsbIsConnected => _usbConnectionViewModel.IsConnected;

    /// <summary>
    /// USB 連接狀態文字（供狀態列顯示）
    /// </summary>
    public string UsbConnectionStatusText => _usbConnectionViewModel.IsConnected
        ? (_usbConnectionViewModel.ConnectedDeviceName ?? "Normal")
        : "Removed";

    /// <summary>
    /// USB 連接詳細狀態（供狀態列工具提示顯示）
    /// </summary>
    public string UsbConnectionDetails => _usbConnectionViewModel.ConnectionStatus;

    /// <summary>
    /// 檢查韌體更新
    /// </summary>
    private async Task CheckForFirmwareUpdateAsync()
    {
        if (_isCheckingFirmware) return;
        _isCheckingFirmware = true;

        try
        {
            string currentFw = _usbConnectionViewModel.FirmwareVersion ?? string.Empty;
            if (string.IsNullOrEmpty(currentFw)) return;

            // 1. 載入系統設定
            var settings = SystemSettings.Load();
            string targetFw = settings.FirmwareVersion;

            // 2. 比對版本
            if (currentFw != targetFw)
            {
                _logger.Notice($"偵測到韌體版本不匹配: 當前={currentFw}, 目標={targetFw}");

                var result = CustomMessageBox.Show(
                    $"偵測到韌體版本與系統設定不符。\n\n當前裝置版本: {currentFw}\n系統目標版本: {targetFw}\n\n是否現在更新韌體？",
                    "韌體更新建議",
                    MsgBoxButton.YesNo,
                    MsgBoxImage.Question);

                if (result == MsgBoxResult.Yes)
                {
                    // 3. 搜尋對應的韌體檔案
                    string firmwareFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "firmware");
                    if (!Directory.Exists(firmwareFolder))
                    {
                        CustomMessageBox.Show("找不到 firmware 資料夾", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                        return;
                    }

                    // 搜尋包含版本號的 .bin 檔案 (排除 _org.bin)
                    string[] files = Directory.GetFiles(firmwareFolder, $"GMT_FW_{targetFw}.bin");

                    if (files.Length == 0)
                    {
                        // 嘗試模糊搜尋
                        files = Directory.GetFiles(firmwareFolder, $"*{targetFw}*.bin");
                        // 過濾掉帶有 _org 的原始檔案
                        files = Array.FindAll(files, f => !f.Contains("_org"));
                    }

                    if (files.Length > 0)
                    {
                        string firmwarePath = files[0];
                        _logger.Information($"已找到韌體檔案: {firmwarePath}");

                        // 4. 開啟韌體更新視窗
                        OpenFirmwareUpdate();

                        // 5. 設定檔案路徑 (透過 DataContext)
                        if (_firmwareUpdateWindow?.DataContext is FirmwareUpdateViewModel fwVm)
                        {
                            fwVm.FirmwarePath = firmwarePath;
                            _logger.Information("已將韌體路徑載入更新視窗");
                        }
                    }
                    else
                    {
                        _logger.Error($"找不到版本 {targetFw} 的韌體檔案");
                        CustomMessageBox.Show($"在 firmware 資料夾中找不到版本 {targetFw} 的韌體檔案 (*.bin)。", "檔案缺失", MsgBoxButton.OK, MsgBoxImage.Warning);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"檢查韌體更新時發生錯誤: {ex.Message}");
        }
        finally
        {
            _isCheckingFirmware = false;
        }
    }

    #endregion
}
