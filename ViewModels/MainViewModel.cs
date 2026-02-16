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
using GmtTestTool.ViewModels.Families;
using System.Linq;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.Interfaces;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 主視窗的 ViewModel
/// 負責應用程式級別的協調和視窗管理 (Shell Router)
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly RegisterViewViewModel _registerViewViewModel;
    private readonly UsbConnectionViewModel _usbConnectionViewModel;
    private readonly IOperationModeService _operationModeService;
    private readonly GmtTestTool.Services.Infrastructure.LayoutSerializationService _layoutSerializationService;
    private readonly IHardwareInitializationService _hardwareInitializationService;
    private readonly CommunityToolkit.Mvvm.Messaging.IMessenger _messenger;
    private readonly GmtTestTool.Services.Interfaces.IChipStateService _chipStateService;
    private readonly UserPreferencesService _preferencesService;
    private readonly GmtTestTool.Services.Infrastructure.ConfigurationManager _configurationManager;
    private readonly GmtTestTool.Services.Interfaces.ILanguageService _languageService;

    // --- Window Management Properties ---
    [ObservableProperty]
    private string _windowTitle = "GMT Test Tool";

    [ObservableProperty]
    private bool _isBusy;

    // --- Content / Navigation ---
    private Interfaces.IChipFamilyViewModel? _currentFamilyViewModel;
    public Interfaces.IChipFamilyViewModel? CurrentFamilyViewModel
    {
        get => _currentFamilyViewModel;
        set
        {
            if (_currentFamilyViewModel == value) return;

            // Unsubscribe from old
            if (_currentFamilyViewModel != null)
            {
                _currentFamilyViewModel.PropertyChanged -= OnFamilyPropertyChanged;
            }

            if (SetProperty(ref _currentFamilyViewModel, value))
            {
                // Subscribe to new
                if (_currentFamilyViewModel != null)
                {
                    _currentFamilyViewModel.PropertyChanged += OnFamilyPropertyChanged;
                }

                OnPropertyChanged(nameof(IsChipSelectionVisible));
                OnPropertyChanged(nameof(RegisterView)); // Notify that RegisterView has changed
                OnPropertyChanged(nameof(ShowCrcDisplay));
            }
        }
    }

    private void OnFamilyPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Interfaces.IChipFamilyViewModel.RegisterView))
        {
            OnPropertyChanged(nameof(RegisterView));
        }
        else if (e.PropertyName == nameof(Families.GxxxxViewModel.IsMultiChipMode) ||
                 e.PropertyName == nameof(Families.GxxxxViewModel.MultiChipTabs))
        {
            OnPropertyChanged(nameof(IsChipSelectionVisible));
        }
        else if (e.PropertyName == nameof(Families.MxxxxViewModel.ShowCrcDisplay))
        {
            OnPropertyChanged(nameof(ShowCrcDisplay));
        }
    }

    /// <summary>
    /// Whether CRC display should be visible. Hidden when MXXXX is in Online mode.
    /// </summary>
    public bool ShowCrcDisplay =>
        CurrentFamilyViewModel is not Families.MxxxxViewModel mxxxx || mxxxx.ShowCrcDisplay;

    // --- Modes ---
    [ObservableProperty]
    private bool _isEditMode;

    [ObservableProperty]
    private bool _isFirmwareMismatch;

    [ObservableProperty]
    private FirmwareUpdateViewModel? _firmwareUpdateVM;

    [ObservableProperty]
    private bool _preventSleepMode;

    // --- Child Windows ---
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
    private RegisterTestWindow? _registerTestWindow;
    private PlotTestWindow? _plotTestWindow;
    private M8322caTestWindow? _m8322caTestWindow;
    private UartHidApiTestWindow? _uartHidApiTestWindow;
    private MxxxxApiTestWindow? _mxxxxApiTestWindow;
    private RpmPlotWindow? _rpmPlotWindow;
    private CaptureTestWindow? _captureTestWindow;

    // --- Console Window 記憶設定（僅在應用程式執行期間有效）---
    private double? _rememberedConsoleLeft;
    private double? _rememberedConsoleTop;
    private double? _rememberedConsoleWidth;
    private double? _rememberedConsoleHeight;

    // --- PWM Test Window 記憶設定（僅在應用程式執行期間有效）---
    private double? _rememberedPwmLeft;
    private double? _rememberedPwmTop;
    private double? _rememberedPwmWidth;
    private double? _rememberedPwmHeight;

    private bool _isCheckingFirmware = false;
    private bool _isFirmwareUpdating = false;  // 韌體更新中，禁用自動偵測
    private string? _lastGlobalChipChange = null; // 防止重複的晶片變更事件
    private DateTime _lastChipChangeTime = DateTime.MinValue; // 上次晶片變更時間
    private const int CHIP_CHANGE_COOLDOWN_MS = 2000; // 2秒冷卻時間

    // --- Encryption Settings (UI State) ---
    private EncryptionMethod _selectedEncryptionMethod = EncryptionMethod.AES;

    private void OnGlobalChipChanged(string? chipName, object sender)
    {
        // 如果事件是由主視窗發出的，或者晶片名稱為空，則忽略
        if (sender == this || string.IsNullOrEmpty(chipName)) return;

        var now = DateTime.UtcNow;
        var elapsed = (now - _lastChipChangeTime).TotalMilliseconds;

        // 防止重複: 使用時間冷卻機制 (2秒內的任何晶片變更都忽略)
        if (elapsed < CHIP_CHANGE_COOLDOWN_MS)
        {
            _logger.Debug($"[MainVM] 忽略冷卻期內的晶片變更事件: {chipName} (距上次 {elapsed:F0}ms)");
            return;
        }

        _lastGlobalChipChange = chipName;
        _lastChipChangeTime = now;
        _logger.Information($"[MainVM] 偵測到全域晶片變更: {chipName}，執行自動導航...");

        // 啟動全域切換邏輯 (這會處理 Family 判定與 UI 導航)
        // 這裡不使用 await 以避免阻塞 UI 執行緒
        _ = GlobalSelectChipAsync(chipName);
    }

    /// <summary>
    /// 全域切換晶片：跨系列搜尋並切換導航與 UI
    /// </summary>
    public async Task<bool> GlobalSelectChipAsync(string chipTag)
    {
        try
        {
            _logger.Information($"[GlobalNav] 嘗試全域切換至晶片: {chipTag}");

            // 1. 先檢查當前 Family 是否已包含該晶片（快速路徑，避免重新讀取檔案）
            string? targetFamily = null;
            if (CurrentFamilyViewModel?.AvailableChips?.Any(c =>
                string.Equals(c.Tag, chipTag, StringComparison.OrdinalIgnoreCase)) == true)
            {
                targetFamily = CurrentFamilyViewModel.FamilyName;
                _logger.Debug($"[GlobalNav] 在當前系列 {targetFamily} 中找到晶片: {chipTag}");
            }
            else
            {
                // 慢速路徑：使用 ChipDefinitionLoader 搜尋所有系列（支援嵌入式資源）
                var loader = _serviceProvider.GetRequiredService<ChipDefinitionLoader>();
                foreach (var familyName in new[] { "MXXXX", "GXXXX" })
                {
                    var devices = loader.LoadDefinitions(familyName);
                    if (devices.SelectMany(d => d.Chips).Any(c =>
                        string.Equals(c.Tag, chipTag, StringComparison.OrdinalIgnoreCase)))
                    {
                        targetFamily = familyName;
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(targetFamily))
            {
                _logger.Warning($"[GlobalNav] 在所有晶片定義中找不到標記: {chipTag}");
                return false;
            }

            // 2. 切換 Family (觸發導航)
            if (CurrentFamilyViewModel?.FamilyName != targetFamily)
            {
                _logger.Information($"[GlobalNav] 偵測到系列差異，切換至系列: {targetFamily}");
                // 這裡使用現有的導航邏輯 (通常由側邊欄按鈕觸發，這裡我們模擬切換)
                if (targetFamily.Equals("MXXXX", StringComparison.OrdinalIgnoreCase))
                {
                    CurrentFamilyViewModel = _serviceProvider.GetRequiredService<Families.MxxxxViewModel>();
                    CurrentFamilyViewModel.RegisterView.MainViewModel = this;
                }
                else if (targetFamily.Equals("GXXXX", StringComparison.OrdinalIgnoreCase))
                {
                    CurrentFamilyViewModel = _serviceProvider.GetRequiredService<Families.GxxxxViewModel>();
                    CurrentFamilyViewModel.RegisterView.MainViewModel = this;
                }
                else
                {
                    // Generic family - 手動建構並傳入 familyName
                    CurrentFamilyViewModel = new Families.GenericChipFamilyViewModel(
                        _serviceProvider,
                        _serviceProvider.GetRequiredService<ChipDefinitionLoader>(),
                        _registerViewViewModel,
                        _operationModeService,
                        _chipStateService,
                        _logger,
                        targetFamily);
                }

                // ⚠️ IMPORTANT: Call InitializeAsync() after family switch
                if (CurrentFamilyViewModel != null)
                {
                    await CurrentFamilyViewModel.InitializeAsync();
                }
            }

            // 3. 在選中的系列中選中具體晶片
            if (CurrentFamilyViewModel != null)
            {
                await CurrentFamilyViewModel.SelectChipAsync(chipTag);
                _chipStateService.SelectChip(chipTag, this);
                _logger.Information($"[GlobalNav] 成功切換至 {targetFamily} -> {chipTag}");
                return true;
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"[GlobalNav] 全域切換失敗: {ex.Message}");
        }
        return false;
    }

    /// <summary>
    /// 目前連線裝置的韌體版本
    /// </summary>
    public string? ConnectedFirmwareVersion => _usbConnectionViewModel.FirmwareVersion;

    /// <summary>
    /// 手動刷新韌體版本
    /// </summary>
    public async Task RefreshFirmwareVersionAsync()
    {
        await _usbConnectionViewModel.QueryFirmwareVersionAsync();
    }

    /// <summary>
    /// 建構函式：使用 DI 注入所需服務
    /// </summary>
    public MainViewModel(ILogger logger,
                        IServiceProvider serviceProvider,
                        RegisterViewViewModel registerViewViewModel,
                        UsbConnectionViewModel usbConnectionViewModel,
                        IOperationModeService operationModeService,
                        GmtTestTool.Services.Infrastructure.LayoutSerializationService layoutSerializationService,
                        IHardwareInitializationService hardwareInitializationService,
                        GmtTestTool.Services.Interfaces.IChipStateService chipStateService,
                        CommunityToolkit.Mvvm.Messaging.IMessenger messenger,
                        GmtTestTool.Services.Infrastructure.ConfigurationManager configurationManager,
                        GmtTestTool.Services.Interfaces.ILanguageService languageService)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _registerViewViewModel = registerViewViewModel;
        _usbConnectionViewModel = usbConnectionViewModel;
        _operationModeService = operationModeService;
        _layoutSerializationService = layoutSerializationService;
        _hardwareInitializationService = hardwareInitializationService;
        _chipStateService = chipStateService;
        _messenger = messenger;
        _configurationManager = configurationManager;
        _languageService = languageService;
        _preferencesService = serviceProvider.GetRequiredService<UserPreferencesService>();

        // 訂閱全域晶片變更事件 (用於處理跨系列導航)
        _chipStateService.ChipChanged += OnGlobalChipChanged;

        // 從設定載入初始值
        // OPT-5: 初始值先從 SystemSettings 同步讀取，後續由 UserPreferencesService 管理
        _preventSleepMode = SystemSettings.Load().PreventSleepMode;

        // 訂閱操作模式變更
        _operationModeService.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode) ||
                e.PropertyName == nameof(IOperationModeService.ModeStatusText))
            {
                OnPropertyChanged(nameof(OperationModeStatusText));
                OnPropertyChanged(nameof(IsBackDoorOrEngineeringMode));
                OnPropertyChanged(nameof(IsEngineeringMode));
                OnPropertyChanged(nameof(IsChipSelectionVisible));

                // 通知選單顯示相關屬性變更
                OnPropertyChanged(nameof(ShowGxxxxEngineeringMenu));
                OnPropertyChanged(nameof(ShowModeSensitiveMenu));
                OnPropertyChanged(nameof(ShowI2cTest));
                OnPropertyChanged(nameof(ShowGpioTest));
                OnPropertyChanged(nameof(ShowUartTests));
                OnPropertyChanged(nameof(ShowPwmTest));
        OnPropertyChanged(nameof(ShowCaptureTest));

                if (_operationModeService.CurrentMode == OperationMode.UserMode)
                {
                    IsEditMode = false;
                }
            }
        };

        // 訂閱語言變更事件
        _languageService.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(Services.Interfaces.ILanguageService.CurrentLanguage))
            {
                OnPropertyChanged(nameof(IsEnglish));
                OnPropertyChanged(nameof(IsTraditionalChinese));
                OnPropertyChanged(nameof(IsSimplifiedChinese));
                OnPropertyChanged(nameof(CurrentLanguageIndex));
                _logger.Information($"語言已切換到: {_languageService.GetLanguageDisplayName(_languageService.CurrentLanguage)}");
            }
        };

        // 訂閱 USB 連接狀態變更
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

                // 當韌體版本變更時（包含 USB 重新連接），執行版本比對檢查
                // 但在以下情況不執行：
                // 1. 韌體更新過程中（避免干擾更新流程）
                // 2. 裝置處於 BOOT 模式（BOOT 模式無法查詢正常韌體版本）
                bool isBootDevice = _usbConnectionViewModel.ConnectedDeviceName?.Equals("Boot", StringComparison.OrdinalIgnoreCase) == true;

                if (!string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion) && !_isFirmwareUpdating && !isBootDevice)
                {
                    _logger.Debug($"偵測到韌體版本變更: {_usbConnectionViewModel.FirmwareVersion}，執行版本比對檢查...");
                    Application.Current.Dispatcher.InvokeAsync(async () =>
                    {
                        await CheckForFirmwareUpdateAsync();
                    });
                }
                else if (_isFirmwareUpdating)
                {
                    _logger.Debug($"韌體更新中，跳過自動版本檢查（當前版本: {_usbConnectionViewModel.FirmwareVersion}）");
                }
                else if (isBootDevice)
                {
                    _logger.Debug($"偵測到 BOOT 模式裝置，跳過韌體版本檢查（BOOT 模式用於韌體更新）");
                }
            }
        };

        // 訂閱「加入測試列表」訊息，自動開啟視窗
        _messenger.Register<AddRegisterToTestMessage>(this, (r, m) =>
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                OpenRegisterTestWindow();
            });
        });

        // 訂閱繪圖視窗開啟請求
        _messenger.Register<PlotMessage>(this, (r, m) =>
        {
            if (m.Command == PlotCommandType.ShowPlotWindow)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    OpenRpmPlot();
                });
            }
        });
    }

    #region Application Startup Flow

    [RelayCommand]
    private async Task InitializeAsync()
    {
        _logger.Notice("Application initializing...");
        await Task.Delay(100);

        OpenConsole(); // Open console early to capture logs

        // 1. Core Startup Flow (Hardware & USB)
        await PerformStartupFlowAsync();

        // 2. Routing Logic: Determine which Chip Family to load
        await RouteToChipFamilyAsync();
    }

    private async Task RouteToChipFamilyAsync()
    {
        try
        {
            var settings = SystemSettings.Load();
            string chipFamily = settings.ChipFamily; // e.g., "MXXXX" or "GXXXX"

            _logger.Information($"Routing to Chip Family: {chipFamily}");

            if (CurrentFamilyViewModel != null)
            {
                CurrentFamilyViewModel.Dispose();
            }

            if (string.Equals(chipFamily, "MXXXX", StringComparison.OrdinalIgnoreCase))
            {
                // Load MXXXX Family Controller
                CurrentFamilyViewModel = _serviceProvider.GetRequiredService<MxxxxViewModel>();
                CurrentFamilyViewModel.RegisterView.MainViewModel = this;
            }
            else if (string.Equals(chipFamily, "GXXXX", StringComparison.OrdinalIgnoreCase))
            {
                // Load GXXXX Family Controller
                CurrentFamilyViewModel = _serviceProvider.GetRequiredService<GxxxxViewModel>();
                CurrentFamilyViewModel.RegisterView.MainViewModel = this;
            }
            else
            {
                // Fallback / Generic - 手動建構並傳入 familyName
                string targetFamily = string.IsNullOrEmpty(chipFamily) ? "MXXXX" : chipFamily;
                CurrentFamilyViewModel = new Families.GenericChipFamilyViewModel(
                    _serviceProvider,
                    _serviceProvider.GetRequiredService<ChipDefinitionLoader>(),
                    _registerViewViewModel,
                    _operationModeService,
                    _chipStateService,
                    _logger,
                    targetFamily);
            }

            // ⚠️ IMPORTANT: Call InitializeAsync() to trigger chip loading and auto-selection
            // This is the unified initialization flow for ALL Family ViewModels (OPT-2)
            if (CurrentFamilyViewModel != null)
            {
                await CurrentFamilyViewModel.InitializeAsync();
            }

            // 通知 GXXXX 相關屬性變更
            OnPropertyChanged(nameof(IsGxxxxChipSelected));
            OnPropertyChanged(nameof(ShowGxxxxEngineeringMenu));
            OnPropertyChanged(nameof(ShowModeSensitiveMenu));
            OnPropertyChanged(nameof(ShowI2cTest));
            OnPropertyChanged(nameof(ShowGpioTest));
            OnPropertyChanged(nameof(ShowUartTests));
            OnPropertyChanged(nameof(ShowPwmTest));
        OnPropertyChanged(nameof(ShowCaptureTest));
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to route to chip family: {ex.Message}");
            CustomMessageBox.Show($"Failed to load chip family. See logs for details.", "Startup Error", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    public async Task PerformStartupFlowAsync()
    {
        _logger.Debug("Step 0: Initializing Configuration Manager...");
        await _configurationManager.InitializeAsync();

        _logger.Debug("Step 1: USB Auto-detection...");
        await _usbConnectionViewModel.InitialDetectionTask;

        if (UsbIsConnected)
        {
            _logger.Debug("Step 2: Checking Firmware...");
            int waitCount = 0;
            while (string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion) && waitCount < 20)
            {
                await Task.Delay(100);
                waitCount++;
            }

            // 檢查是否為 BOOT 模式裝置
            bool isBootDevice = _usbConnectionViewModel.ConnectedDeviceName?.Equals("Boot", StringComparison.OrdinalIgnoreCase) == true;

            if (!string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion))
            {
                if (!isBootDevice)
                {
                    await CheckForFirmwareUpdateAsync();
                }
                else
                {
                    _logger.Debug("啟動時偵測到 BOOT 模式裝置，跳過韌體版本檢查");
                }
            }
            else if (isBootDevice)
            {
                // 特殊情況：啟動時偵測到 BOOT 模式裝置（此時 FirmwareVersion 為空，因為我們跳過了查詢）
                // 提示使用者進行韌體更新
                _logger.Warning("啟動時偵測到裝置處於 Bootloader 模式");

                Application.Current.Dispatcher.Invoke(() =>
                {
                    var result = CustomMessageBox.Show(
                        "偵測到裝置處於 Bootloader 模式。\n這可能是因為之前的韌體更新未完成或失敗。\n\n是否立即開啟韌體更新視窗進行修復？",
                        "韌體修復",
                        MsgBoxButton.YesNo,
                        MsgBoxImage.Warning);

                    if (result == MsgBoxResult.Yes)
                    {
                        OpenFirmwareUpdateCommand.Execute(null);
                    }
                });
            }

            // Hardware initialization is now handled automatically by UsbConnectionViewModel.OnDeviceConnected
            // This avoids duplicate initialization during startup
            _logger.Debug("Step 3: Hardware initialization handled by UsbConnectionViewModel");
        }

        // Initialize Register Engine (Backend)
        _registerViewViewModel.MainViewModel = this;
        await _registerViewViewModel.InitializeAsync();
    }

    #endregion

    // --- Property Change Handlers ---

    partial void OnIsEditModeChanged(bool value)
    {
        _messenger.Send(new EditModeChangedMessage(value));
    }

    partial void OnPreventSleepModeChanged(bool value)
    {
        var powerService = _serviceProvider.GetRequiredService<ISystemPowerService>();
        if (value)
            powerService.PreventSleep();
        else
            powerService.RestoreSleep();

        // OPT-5: 使用 UserPreferencesService 持久化設定
        // 使用 Fire-and-forget 模式，因為這是屬性變更回調
        _ = _preferencesService.UpdatePreventSleepModeAsync(value, sender: this);
    }

    // --- UI State Properties ---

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
            catch { return true; }
        }
        set
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath);
                key?.SetValue(GlobalConstants.Security.RegValue_EnableLogEncryption, value ? 1 : 0);
                _logger.IsEncryptionEnabled = value;
                OnPropertyChanged();
            }
            catch { /* Ignore */ }
        }
    }

    public string OperationModeStatusText => _operationModeService.ModeStatusText;
    public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;
    public bool IsEngineeringMode => _operationModeService.CurrentMode == OperationMode.EngineeringMode;

    // GXXXX 晶片判斷和選單控制屬性
    public bool IsGxxxxChipSelected => CurrentFamilyViewModel is Families.GxxxxViewModel;

    /// <summary>
    /// GXXXX 晶片專屬選單控制：只在 Engineering Mode 顯示
    /// （BackDoor Mode 和 User Mode 均隱藏）
    /// </summary>
    public bool ShowGxxxxEngineeringMenu => IsEngineeringMode && IsGxxxxChipSelected;

    /// <summary>
    /// 選單顯示控制：GXXXX 晶片只在 Engineering Mode 顯示，其他晶片維持原有邏輯（BackDoor/Engineering 都顯示）
    /// </summary>
    public bool ShowModeSensitiveMenu => IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode;

    /// <summary>
    /// I2C Test 顯示控制：GXXXX 晶片在所有模式都顯示，其他晶片維持原邏輯（BackDoor/Engineering）
    /// </summary>
    public bool ShowI2cTest => IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode;

    /// <summary>
    /// GPIO Test 顯示控制：GXXXX 晶片在所有模式都顯示，其他晶片維持原邏輯（BackDoor/Engineering）
    /// </summary>
    public bool ShowGpioTest => IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode;

    /// <summary>
    /// UART Tests 顯示控制：
    /// - GXXXX 晶片：只在 Engineering Mode 顯示
    /// - MXXXX 晶片：在 BackDoor Mode 或 Engineering Mode 都顯示
    /// - 其他晶片：在 BackDoor/Engineering 模式都顯示
    /// </summary>
    public bool ShowUartTests
    {
        get
        {
            // GXXXX 晶片：只在 Engineering Mode 顯示
            if (IsGxxxxChipSelected)
                return ShowGxxxxEngineeringMenu;
            
            // MXXXX 晶片：在 BackDoor Mode 或 Engineering Mode 都顯示
            if (CurrentFamilyViewModel is Families.MxxxxViewModel)
                return IsBackDoorOrEngineeringMode;
            
            // 其他晶片：維持原邏輯（BackDoor/Engineering 都顯示）
            return IsBackDoorOrEngineeringMode;
        }
    }

    /// <summary>
    /// PWM Test 顯示控制：GXXXX 晶片只在 Engineering Mode 顯示，其他晶片維持原邏輯（BackDoor/Engineering）
    /// </summary>
    public bool ShowPwmTest => IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode;

    /// <summary>
    /// Capture Test 顯示控制：與 PWM Test 相同邏輯
    /// </summary>
    public bool ShowCaptureTest => IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode;

    public bool IsChipSelectionVisible
    {
        get
        {
            // 如果是 GXXXX 系列且為多晶片模式,則隱藏 (優先於 Backdoor 模式)
            if (CurrentFamilyViewModel is Families.GxxxxViewModel gxxxxVm)
            {
                if (gxxxxVm.IsMultiChipMode || gxxxxVm.MultiChipTabs.Count > 0)
                    return false;
            }

            // 如果是工程或後門模式，始終顯示
            if (IsBackDoorOrEngineeringMode) return true;

            // 如果是 MXXXX 系列且為使用者模式，則隱藏
            return CurrentFamilyViewModel?.FamilyName != "MXXXX";
        }
    }

    public bool IsChipSelectionEnabled
    {
        get
        {
            // 如果是 GXXXX 系列且為多晶片模式,則停用
            if (CurrentFamilyViewModel is Families.GxxxxViewModel gxxxxVm && gxxxxVm.IsMultiChipMode)
                return false;

            // 其他情況下啟用
            return true;
        }
    }

    public bool UsbIsConnected => _usbConnectionViewModel.IsConnected;
    public string UsbConnectionStatusText => _usbConnectionViewModel.IsConnected
        ? (_usbConnectionViewModel.ConnectedDeviceName ?? "Normal")
        : "Removed";
    public string UsbConnectionDetails => _usbConnectionViewModel.ConnectionStatus;

    // --- Commands ---

    [RelayCommand]
    private void ToggleBackDoorMode()
    {
        _operationModeService.CurrentMode = (_operationModeService.CurrentMode == OperationMode.BackDoorMode)
            ? OperationMode.UserMode
            : OperationMode.BackDoorMode;

        // 通知 GXXXX 選單相關屬性變更
        OnPropertyChanged(nameof(ShowGxxxxEngineeringMenu));
        OnPropertyChanged(nameof(ShowModeSensitiveMenu));
        OnPropertyChanged(nameof(ShowI2cTest));
        OnPropertyChanged(nameof(ShowGpioTest));
        OnPropertyChanged(nameof(ShowUartTests));
        OnPropertyChanged(nameof(ShowPwmTest));
        OnPropertyChanged(nameof(ShowCaptureTest));
    }

    [RelayCommand]
    private void ToggleEngineeringMode()
    {
        _operationModeService.CurrentMode = (_operationModeService.CurrentMode == OperationMode.EngineeringMode)
            ? OperationMode.UserMode
            : OperationMode.EngineeringMode;

        // 通知 GXXXX 選單相關屬性變更
        OnPropertyChanged(nameof(ShowGxxxxEngineeringMenu));
        OnPropertyChanged(nameof(ShowModeSensitiveMenu));
        OnPropertyChanged(nameof(ShowI2cTest));
        OnPropertyChanged(nameof(ShowGpioTest));
        OnPropertyChanged(nameof(ShowUartTests));
        OnPropertyChanged(nameof(ShowPwmTest));
        OnPropertyChanged(nameof(ShowCaptureTest));
    }

    // --- Language Switching Commands ---

    /// <summary>
    /// 切換到英文
    /// Switch to English
    /// </summary>
    [RelayCommand]
    private void SwitchToEnglish()
    {
        _languageService.CurrentLanguage = Services.Interfaces.Language.English;
    }

    /// <summary>
    /// 切換到繁體中文
    /// Switch to Traditional Chinese
    /// </summary>
    [RelayCommand]
    private void SwitchToTraditionalChinese()
    {
        _languageService.CurrentLanguage = Services.Interfaces.Language.TraditionalChinese;
    }

    /// <summary>
    /// 切換到簡體中文
    /// Switch to Simplified Chinese
    /// </summary>
    [RelayCommand]
    private void SwitchToSimplifiedChinese()
    {
        _languageService.CurrentLanguage = Services.Interfaces.Language.SimplifiedChinese;
    }

    /// <summary>
    /// 檢查當前語言是否為指定語言（用於選單勾選標記）
    /// Check if current language matches specified language (for menu checkmarks)
    /// </summary>
    public bool IsEnglish => _languageService.CurrentLanguage == Services.Interfaces.Language.English;
    public bool IsTraditionalChinese => _languageService.CurrentLanguage == Services.Interfaces.Language.TraditionalChinese;
    public bool IsSimplifiedChinese => _languageService.CurrentLanguage == Services.Interfaces.Language.SimplifiedChinese;

    /// <summary>
    /// 當前語言索引（用於 ComboBox 綁定）
    /// Current language index for ComboBox binding
    /// 0 = English, 1 = Traditional Chinese, 2 = Simplified Chinese
    /// </summary>
    public int CurrentLanguageIndex
    {
        get => (int)_languageService.CurrentLanguage;
        set
        {
            if (value != (int)_languageService.CurrentLanguage)
            {
                _languageService.CurrentLanguage = (Services.Interfaces.Language)value;
            }
        }
    }

    [RelayCommand]
    private async Task EncryptFileAsync()
    {
        string? inputFile = FileHelper.ShowLoadFileDialog("encrypt", $"Select file to Encrypt ({SelectedEncryptionMethod})");
        if (string.IsNullOrEmpty(inputFile)) return;

        try
        {
            // 檢查檔案是否已加密
            var (content, detectedMethod) = await FileHelper.AutoDetectAndDecrypt(inputFile);
            
            if (detectedMethod != "None")
            {
                // 檔案已加密
                string methodInfo = IsBackDoorOrEngineeringMode 
                    ? $"This file is already encrypted using {detectedMethod}." 
                    : "This file is already encrypted.";
                
                CustomMessageBox.Show($"{methodInfo}\n\nPlease select an unencrypted file to encrypt.", 
                    "Already Encrypted", MsgBoxButton.OK, MsgBoxImage.Warning);
                return;
            }

            // 檔案未加密，繼續加密流程
            // 保持原始副檔名
            string originalExt = Path.GetExtension(inputFile);
            string outputFileName = Path.GetFileNameWithoutExtension(inputFile) + "_encrypted" + originalExt;
            string? outputFile = FileHelper.ShowSaveFileDialog("encrypt", "Save Encrypted File As", outputFileName);
            if (string.IsNullOrEmpty(outputFile)) return;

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
            
            // 只在非 User Mode 顯示加密方法
            string message = IsBackDoorOrEngineeringMode
                ? $"Encryption Successful ({SelectedEncryptionMethod})\n\nEncrypted file saved to:\n{outputFile}"
                : $"Encryption Successful\n\nEncrypted file saved to:\n{outputFile}";
            
            CustomMessageBox.Show(message, "Success", MsgBoxButton.OK, MsgBoxImage.Information);
        }
        catch (Exception ex)
        {
            _logger.Exception("檔案加密失敗", ex);
            CustomMessageBox.Show($"Encryption Failed: {ex.Message}", "Error", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    [RelayCommand]
    private async Task DecryptFileAsync()
    {
        string? inputFile = FileHelper.ShowLoadFileDialog("encrypt", $"Select Encrypted File to Decrypt");
        if (string.IsNullOrEmpty(inputFile)) return;

        try
        {
            // 自動檢測加密方法並解密
            var (decryptedContent, detectedMethod) = await FileHelper.AutoDetectAndDecrypt(inputFile);
            
            if (detectedMethod == "Unknown" || decryptedContent == null)
            {
                // 無法識別的加密格式或檔案損壞
                CustomMessageBox.Show("Failed to decrypt file. The file may be:\n\n• Corrupted\n• Using an unsupported encryption method\n• Not a valid encrypted file", 
                    "Decryption Error", MsgBoxButton.OK, MsgBoxImage.Error);
                return;
            }

            if (detectedMethod == "None")
            {
                // 檔案未加密，停止操作
                CustomMessageBox.Show("This file is not encrypted.\n\nPlease select an encrypted file to decrypt.", 
                    "Not Encrypted", MsgBoxButton.OK, MsgBoxImage.Warning);
                return;
            }

            // 檔案已加密 (AES 或 XOR)，繼續解密流程
            // 保持原始副檔名，移除 _encrypted 後綴 (如果有)
            string originalExt = Path.GetExtension(inputFile);
            string fileName = Path.GetFileNameWithoutExtension(inputFile);
            if (fileName.EndsWith("_encrypted"))
                fileName = fileName.Substring(0, fileName.Length - 10); // 移除 "_encrypted"
            
            string outputFileName = fileName + "_decrypted" + originalExt;
            string? outputFile = FileHelper.ShowSaveFileDialog("encrypt", "Save Decrypted File As", outputFileName);
            if (string.IsNullOrEmpty(outputFile)) return;

            await File.WriteAllTextAsync(outputFile, decryptedContent);
            
            // 只在非 User Mode 顯示加密方法
            string message = IsBackDoorOrEngineeringMode
                ? $"Decryption Successful\n\nMethod: Decrypted using {detectedMethod}\nDecrypted file saved to:\n{outputFile}"
                : $"Decryption Successful\n\nDecrypted file saved to:\n{outputFile}";
            
            CustomMessageBox.Show(message, "Success", MsgBoxButton.OK, MsgBoxImage.Information);
        }
        catch (Exception ex)
        {
            _logger.Exception($"解密失敗", ex);
            CustomMessageBox.Show($"Decryption Failed\n\nTechnical details: {ex.Message}", 
                "Decryption Error", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    [RelayCommand]
    private void LoadFile() => _registerViewViewModel.LoadFileCommand.Execute(null);

    [RelayCommand]
    private void Cleanup()
    {
        _logger.Notice("Application closing, cleaning up...");
        CurrentFamilyViewModel?.Dispose();
        CloseAllChildWindows();
        var powerService = _serviceProvider.GetService<ISystemPowerService>();
        powerService?.RestoreSleep();
    }

    public void CloseAllChildWindows()
    {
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
        _rpmPlotWindow?.Close();
        _captureTestWindow?.Close();
        _registerViewWindow?.Close();

        var allWindows = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast<Window>(Application.Current.Windows));
        foreach (var window in allWindows)
        {
            if (window != Application.Current.MainWindow)
            {
                try { window.Close(); } catch { }
            }
        }
    }

    // --- Window Openers ---

    [RelayCommand]
    private void OpenRegisterView()
    {
        OpenWindow(
            _registerViewWindow,
            w => _registerViewWindow = w,
            factory: () => new Views.RegisterViewWindow(RegisterView)
        );
    }

    [RelayCommand]
    private void OpenRegisterTestWindow() => OpenWindow(_registerTestWindow, w => _registerTestWindow = w);

    [RelayCommand]
    private void OpenConsole()
    {
        if (_consoleWindow == null || !_consoleWindow.IsLoaded)
        {
            _consoleWindow = _serviceProvider.GetRequiredService<ConsoleWindow>();
            
            // 設定 Closed 事件：記住當前位置和大小
            _consoleWindow.Closed += (s, e) =>
            {
                if (_consoleWindow != null)
                {
                    _rememberedConsoleLeft = _consoleWindow.Left;
                    _rememberedConsoleTop = _consoleWindow.Top;
                    _rememberedConsoleWidth = _consoleWindow.ActualWidth;
                    _rememberedConsoleHeight = _consoleWindow.ActualHeight;
                    
                    _logger.Debug($"ConsoleWindow 關閉，記住位置和大小: " +
                                $"Left={_rememberedConsoleLeft:F0}, Top={_rememberedConsoleTop:F0}, " +
                                $"Width={_rememberedConsoleWidth:F0}, Height={_rememberedConsoleHeight:F0}");
                }
                _consoleWindow = null;
            };

            // 先顯示視窗
            _consoleWindow.Show();

            // 檢查是否有記住的位置和大小
            if (_rememberedConsoleLeft.HasValue && _rememberedConsoleTop.HasValue &&
                _rememberedConsoleWidth.HasValue && _rememberedConsoleHeight.HasValue)
            {
                // 使用記住的位置和大小
                _logger.Information($"ConsoleWindow 使用記住的位置和大小: " +
                                  $"Left={_rememberedConsoleLeft:F0}, Top={_rememberedConsoleTop:F0}, " +
                                  $"Width={_rememberedConsoleWidth:F0}, Height={_rememberedConsoleHeight:F0}");
                
                void RestoreRememberedPosition(object? sender, RoutedEventArgs e)
                {
                    if (_consoleWindow != null)
                    {
                        _consoleWindow.Left = _rememberedConsoleLeft.Value;
                        _consoleWindow.Top = _rememberedConsoleTop.Value;
                        _consoleWindow.Width = _rememberedConsoleWidth.Value;
                        _consoleWindow.Height = _rememberedConsoleHeight.Value;
                    }
                    if (_consoleWindow != null)
                        _consoleWindow.Loaded -= RestoreRememberedPosition;
                }
                _consoleWindow.Loaded += RestoreRememberedPosition;
                
                // 使用 Dispatcher 確保執行
                _consoleWindow.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_consoleWindow != null)
                    {
                        _consoleWindow.Left = _rememberedConsoleLeft.Value;
                        _consoleWindow.Top = _rememberedConsoleTop.Value;
                        _consoleWindow.Width = _rememberedConsoleWidth.Value;
                        _consoleWindow.Height = _rememberedConsoleHeight.Value;
                    }
                }), System.Windows.Threading.DispatcherPriority.ContextIdle);
            }
            else
            {
                // 第一次開啟，使用預設定位邏輯
                _logger.Notice("控制台已啟動（第一次開啟，使用預設位置）");
                
                // 使用多重時機確保定位執行
                // 1. 立即執行一次（可能 ActualWidth 還是 0，但至少嘗試）
                PositionConsoleWindowToRightOfMainWindow();

                // 2. 使用 Loaded 事件再執行一次（確保佈局完成）
                void OnConsoleLoaded(object? sender, RoutedEventArgs e)
                {
                    PositionConsoleWindowToRightOfMainWindow();
                    if (_consoleWindow != null)
                        _consoleWindow.Loaded -= OnConsoleLoaded;
                }
                _consoleWindow.Loaded += OnConsoleLoaded;

                // 3. 使用 Dispatcher 延遲執行（最後防線）
                _consoleWindow.Dispatcher.BeginInvoke(new Action(() =>
                {
                    PositionConsoleWindowToRightOfMainWindow();
                }), System.Windows.Threading.DispatcherPriority.ContextIdle);
            }
        }
        else
        {
            _consoleWindow.Activate();
            if (_consoleWindow.WindowState == WindowState.Minimized)
                _consoleWindow.WindowState = WindowState.Normal;
        }
    }

    /// <summary>
    /// 將 ConsoleWindow 定位到 MainWindow 右側
    /// </summary>
    private void PositionConsoleWindowToRightOfMainWindow()
    {
        if (_consoleWindow == null)
        {
            _logger.Warning("PositionConsoleWindow: _consoleWindow is null");
            return;
        }

        var mainWindow = Application.Current.MainWindow;
        if (mainWindow == null)
        {
            _logger.Warning("PositionConsoleWindow: MainWindow is null");
            return;
        }

        const int spacing = 10;
        var screenLeft = SystemParameters.VirtualScreenLeft;
        var screenTop = SystemParameters.VirtualScreenTop;
        var screenWidth = SystemParameters.VirtualScreenWidth;
        var screenHeight = SystemParameters.VirtualScreenHeight;

        double consoleWidth = _consoleWindow.ActualWidth > 0 ? _consoleWindow.ActualWidth : _consoleWindow.Width;
        double consoleHeight = _consoleWindow.ActualHeight > 0 ? _consoleWindow.ActualHeight : _consoleWindow.Height;
        double mainWidth = mainWindow.ActualWidth > 0 ? mainWindow.ActualWidth : mainWindow.Width;

        _logger.Debug($"PositionConsoleWindow: MainWindow.Left={mainWindow.Left}, MainWindow.Width={mainWidth}, ConsoleWindow.Width={consoleWidth}");

        // 計算 MainWindow 右側位置
        double rightSideLeft = mainWindow.Left + mainWidth + spacing;
        double rightSideRight = rightSideLeft + consoleWidth;

        _logger.Debug($"PositionConsoleWindow: rightSideLeft={rightSideLeft}, rightSideRight={rightSideRight}, screenWidth={screenWidth}");

        // 優先嘗試右側定位
        if (rightSideRight <= screenLeft + screenWidth)
        {
            _consoleWindow.Left = rightSideLeft;
            _consoleWindow.Top = mainWindow.Top;
            _logger.Information($"ConsoleWindow 定位在 MainWindow 右側: Left={_consoleWindow.Left}, Top={_consoleWindow.Top}");
        }
        else
        {
            // 右側空間不夠，嘗試左側
            double leftSideLeft = mainWindow.Left - consoleWidth - spacing;
            if (leftSideLeft >= screenLeft)
            {
                _consoleWindow.Left = leftSideLeft;
                _consoleWindow.Top = mainWindow.Top;
                _logger.Information($"ConsoleWindow 定位在 MainWindow 左側: Left={_consoleWindow.Left}, Top={_consoleWindow.Top}");
            }
            else
            {
                // 左右都沒空間，緊貼螢幕右邊緣
                _consoleWindow.Left = screenLeft + screenWidth - consoleWidth - spacing;
                _consoleWindow.Top = mainWindow.Top;
                _logger.Warning($"ConsoleWindow 緊貼螢幕右邊緣: Left={_consoleWindow.Left}, Top={_consoleWindow.Top}");
            }
        }

        // 垂直方向邊界檢查
        if (_consoleWindow.Top + consoleHeight > screenTop + screenHeight)
        {
            _consoleWindow.Top = screenTop + screenHeight - consoleHeight - spacing;
        }

        if (_consoleWindow.Top < screenTop)
        {
            _consoleWindow.Top = screenTop + spacing;
        }
    }

    /// <summary>
    /// 開啟腳本終端機（在 scripts 資料夾中）
    /// </summary>
    [RelayCommand]
    private void OpenScriptsTerminal()
    {
        try
        {
            string scriptsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts");

            // 確保 scripts 目錄存在
            if (!Directory.Exists(scriptsPath))
            {
                Directory.CreateDirectory(scriptsPath);
                _logger.Information($"Created scripts directory: {scriptsPath}");
            }

            // 顯示使用說明
            string instructions = "Scripts Terminal Usage:\n\n" +
                                "Available Scripts:\n" +
                                "• calculate_crc_from_csv.py - Calculate CRC-16 from exported register CSV\n\n" +
                                "Example:\n" +
                                "  python calculate_crc_from_csv.py <your_csv_file>\n\n" +
                                "How to get CSV file:\n" +
                                "1. Open Register View\n" +
                                "2. Right-click on register tree\n" +
                                "3. Select 'Dump Registers to CSV'\n" +
                                "4. Save the CSV file to the scripts folder\n" +
                                "5. Run the Python script in the terminal that's about to open\n\n" +
                                "Terminal will open in:\n" +
                                scriptsPath;

            var result = CustomMessageBox.Show(
                instructions,
                "Scripts Terminal - Instructions",
                MsgBoxButton.OKCancel,
                MsgBoxImage.Information);

            if (result != MsgBoxResult.OK)
            {
                _logger.Information("User cancelled opening scripts terminal");
                return;
            }

            // 開啟終端機
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/K cd /d \"{scriptsPath}\"",
                UseShellExecute = true,
                WorkingDirectory = scriptsPath
            };

            System.Diagnostics.Process.Start(startInfo);
            _logger.Information($"Opened terminal in scripts directory: {scriptsPath}");
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to open scripts terminal: {ex.Message}");
            CustomMessageBox.Show(
                $"Failed to open terminal:\n{ex.Message}",
                "Error",
                MsgBoxButton.OK,
                MsgBoxImage.Error);
        }
    }

    /// <summary>
    /// 將 PwmTestWindow 定位到 MainWindow 右側
    /// </summary>
    private void PositionPwmTestWindowToRightOfMainWindow()
    {
        if (_pwmTestWindow == null)
        {
            _logger.Warning("PositionPwmTestWindow: _pwmTestWindow is null");
            return;
        }

        var mainWindow = Application.Current.MainWindow;
        if (mainWindow == null)
        {
            _logger.Warning("PositionPwmTestWindow: MainWindow is null");
            return;
        }

        const int spacing = 10;
        var screenLeft = SystemParameters.VirtualScreenLeft;
        var screenTop = SystemParameters.VirtualScreenTop;
        var screenWidth = SystemParameters.VirtualScreenWidth;
        var screenHeight = SystemParameters.VirtualScreenHeight;

        double pwmWidth = _pwmTestWindow.ActualWidth > 0 ? _pwmTestWindow.ActualWidth : _pwmTestWindow.Width;
        double pwmHeight = _pwmTestWindow.ActualHeight > 0 ? _pwmTestWindow.ActualHeight : _pwmTestWindow.Height;
        double mainWidth = mainWindow.ActualWidth > 0 ? mainWindow.ActualWidth : mainWindow.Width;

        _logger.Debug($"PositionPwmTestWindow: MainWindow.Left={mainWindow.Left}, MainWindow.Width={mainWidth}, PwmTestWindow.Width={pwmWidth}");

        // 計算 MainWindow 右側位置
        double rightSideLeft = mainWindow.Left + mainWidth + spacing;
        double rightSideRight = rightSideLeft + pwmWidth;

        _logger.Debug($"PositionPwmTestWindow: rightSideLeft={rightSideLeft}, rightSideRight={rightSideRight}, screenWidth={screenWidth}");

        // 優先嘗試右側定位
        if (rightSideRight <= screenLeft + screenWidth)
        {
            _pwmTestWindow.Left = rightSideLeft;
            _pwmTestWindow.Top = mainWindow.Top;
            _logger.Information($"PwmTestWindow 定位在 MainWindow 右側: Left={_pwmTestWindow.Left}, Top={_pwmTestWindow.Top}");
        }
        else
        {
            // 右側空間不夠，嘗試左側
            double leftSideLeft = mainWindow.Left - pwmWidth - spacing;
            if (leftSideLeft >= screenLeft)
            {
                _pwmTestWindow.Left = leftSideLeft;
                _pwmTestWindow.Top = mainWindow.Top;
                _logger.Information($"PwmTestWindow 定位在 MainWindow 左側: Left={_pwmTestWindow.Left}, Top={_pwmTestWindow.Top}");
            }
            else
            {
                // 左右都沒空間，緊貼螢幕右邊緣
                _pwmTestWindow.Left = screenLeft + screenWidth - pwmWidth - spacing;
                _pwmTestWindow.Top = mainWindow.Top;
                _logger.Warning($"PwmTestWindow 緊貼螢幕右邊緣: Left={_pwmTestWindow.Left}, Top={_pwmTestWindow.Top}");
            }
        }

        // 垂直方向邊界檢查
        if (_pwmTestWindow.Top + pwmHeight > screenTop + screenHeight)
        {
            _pwmTestWindow.Top = screenTop + screenHeight - pwmHeight - spacing;
        }

        if (_pwmTestWindow.Top < screenTop)
        {
            _pwmTestWindow.Top = screenTop + spacing;
        }
    }

    [RelayCommand]
    private void OpenM8322caTest() => OpenWindow(_m8322caTestWindow, w => _m8322caTestWindow = w, () =>
    {
        var vm = _serviceProvider.GetRequiredService<M8322caViewModel>();
        vm.UpdateBinding();
        return new M8322caTestWindow(vm);
    });

    [RelayCommand]
    private void OpenUartHidApiTest() => OpenWindow(_uartHidApiTestWindow, w => _uartHidApiTestWindow = w);

    [RelayCommand]
    private void OpenMxxxxApiTest() => OpenWindow(_mxxxxApiTestWindow, w => _mxxxxApiTestWindow = w);

    [RelayCommand]
    private void OpenChipsEditor() => OpenWindow(_chipsEditorWindow, w => _chipsEditorWindow = w);

    [RelayCommand]
    private void OpenUsbConnection() => OpenWindow(_usbConnectionWindow, w => _usbConnectionWindow = w);

    [RelayCommand]
    private void OpenI2cTest() => OpenWindow(_i2cTestWindow, w => _i2cTestWindow = w);

    [RelayCommand]
    private void OpenHidTest() => OpenWindow(_hidTestWindow, w => _hidTestWindow = w);

    [RelayCommand]
    private void OpenUartTest() => OpenWindow(_uartTestWindow, w => _uartTestWindow = w);

    [RelayCommand]
    private void OpenUartCdc() => OpenWindow(_uartCdcWindow, w => _uartCdcWindow = w);

    [RelayCommand]
    private void OpenPwmTest()
    {
        if (_pwmTestWindow == null || !_pwmTestWindow.IsLoaded)
        {
            _pwmTestWindow = _serviceProvider.GetRequiredService<PwmTestWindow>();
            
            // 設定 Closed 事件：記住當前位置和大小
            _pwmTestWindow.Closed += (s, e) =>
            {
                if (_pwmTestWindow != null)
                {
                    _rememberedPwmLeft = _pwmTestWindow.Left;
                    _rememberedPwmTop = _pwmTestWindow.Top;
                    _rememberedPwmWidth = _pwmTestWindow.ActualWidth;
                    _rememberedPwmHeight = _pwmTestWindow.ActualHeight;
                    
                    _logger.Debug($"PwmTestWindow 關閉，記住位置和大小: " +
                                $"Left={_rememberedPwmLeft:F0}, Top={_rememberedPwmTop:F0}, " +
                                $"Width={_rememberedPwmWidth:F0}, Height={_rememberedPwmHeight:F0}");
                }
                _pwmTestWindow = null;
            };
            
            // 先顯示視窗
            _pwmTestWindow.Show();
            
            // 檢查是否有記住的位置和大小
            if (_rememberedPwmLeft.HasValue && _rememberedPwmTop.HasValue &&
                _rememberedPwmWidth.HasValue && _rememberedPwmHeight.HasValue)
            {
                // 使用記住的位置和大小
                _logger.Information($"PwmTestWindow 使用記住的位置和大小: " +
                                  $"Left={_rememberedPwmLeft:F0}, Top={_rememberedPwmTop:F0}, " +
                                  $"Width={_rememberedPwmWidth:F0}, Height={_rememberedPwmHeight:F0}");
                
                void RestoreRememberedPosition(object? sender, RoutedEventArgs e)
                {
                    if (_pwmTestWindow != null)
                    {
                        _pwmTestWindow.Left = _rememberedPwmLeft.Value;
                        _pwmTestWindow.Top = _rememberedPwmTop.Value;
                        _pwmTestWindow.Width = _rememberedPwmWidth.Value;
                        _pwmTestWindow.Height = _rememberedPwmHeight.Value;
                    }
                    if (_pwmTestWindow != null)
                        _pwmTestWindow.Loaded -= RestoreRememberedPosition;
                }
                _pwmTestWindow.Loaded += RestoreRememberedPosition;
                
                // 使用 Dispatcher 確保執行
                _pwmTestWindow.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_pwmTestWindow != null)
                    {
                        _pwmTestWindow.Left = _rememberedPwmLeft.Value;
                        _pwmTestWindow.Top = _rememberedPwmTop.Value;
                        _pwmTestWindow.Width = _rememberedPwmWidth.Value;
                        _pwmTestWindow.Height = _rememberedPwmHeight.Value;
                    }
                }), System.Windows.Threading.DispatcherPriority.ContextIdle);
            }
            else
            {
                // 第一次開啟，使用預設定位邏輯
                _logger.Information("PwmTestWindow 第一次開啟，使用預設位置（MainWindow 右側）");
                
                // 使用多重時機確保定位執行
                // 1. 立即執行一次（可能 ActualWidth 還是 0，但至少嘗試）
                PositionPwmTestWindowToRightOfMainWindow();
                
                // 2. 使用 Loaded 事件再執行一次（確保佈局完成）
                void OnPwmTestLoaded(object? sender, RoutedEventArgs e)
                {
                    PositionPwmTestWindowToRightOfMainWindow();
                    if (_pwmTestWindow != null)
                        _pwmTestWindow.Loaded -= OnPwmTestLoaded;
                }
                _pwmTestWindow.Loaded += OnPwmTestLoaded;
                
                // 3. 使用 Dispatcher 延遲執行（最後防線）
                _pwmTestWindow.Dispatcher.BeginInvoke(new Action(() =>
                {
                    PositionPwmTestWindowToRightOfMainWindow();
                }), System.Windows.Threading.DispatcherPriority.ContextIdle);
            }
        }
        else
        {
            _pwmTestWindow.Activate();
            if (_pwmTestWindow.WindowState == WindowState.Minimized)
                _pwmTestWindow.WindowState = WindowState.Normal;
        }
    }

    [RelayCommand]
    private void OpenCaptureTest() => OpenWindow(_captureTestWindow, w => _captureTestWindow = w);

    [RelayCommand]
    private void OpenGpioTest() => OpenWindow(_gpioTestWindow, w => _gpioTestWindow = w);

    [RelayCommand]
    private void OpenFirmwareUpdate() => OpenWindow(_firmwareUpdateWindow, w => _firmwareUpdateWindow = w);

    [RelayCommand]
    private void OpenPlotTest() => OpenWindow(_plotTestWindow, w => _plotTestWindow = w);

    [RelayCommand]
    private void OpenRpmPlot()
    {
        OpenWindow(_rpmPlotWindow, w => _rpmPlotWindow = w);
        if (_rpmPlotWindow != null)
        {
            var plotService = _serviceProvider.GetRequiredService<IPlotService>();
            _rpmPlotWindow.Closed += (s, e) => (plotService as PlotService)?.RaisePlotWindowClosed();
        }
    }

    // Generic Window Opener Helper
    private void OpenWindow<T>(T? windowInstance, Action<T?> setter, Func<T>? factory = null) where T : Window
    {
        if (windowInstance == null || !windowInstance.IsLoaded)
        {
            T newWindow = factory != null ? factory() : _serviceProvider.GetRequiredService<T>();
            setter(newWindow);
            newWindow.Closed += (s, e) => setter(null);
            newWindow.Show();
        }
        else
        {
            windowInstance.Activate();
            if (windowInstance.WindowState == WindowState.Minimized)
                windowInstance.WindowState = WindowState.Normal;
        }
    }

    public RegisterViewViewModel RegisterView => CurrentFamilyViewModel?.RegisterView ?? _registerViewViewModel;
    public ConsoleWindow? GetConsoleWindow() => _consoleWindow;

    // --- Layout Preview ---

    [RelayCommand]
    private void PreviewLayout()
    {
        // ... (Keep existing implementation logic) ...
        _logger.Information("Snapshotting UI Layout...");

        // 1. Find target container (Prioritize M8322CA window, then MainWindow, then any other open window)
        FrameworkElement? targetContainer = null;
        if (_m8322caTestWindow != null && _m8322caTestWindow.IsLoaded)
        {
            targetContainer = FindControlInWindow<ListBox>(_m8322caTestWindow, "CanvasListBox");
        }

        if (targetContainer == null && Application.Current.MainWindow != null)
        {
            targetContainer = FindControlInWindow<ListBox>(Application.Current.MainWindow, "CanvasListBox");
        }

        // Fallback: Search all open windows
        if (targetContainer == null)
        {
            foreach (Window window in Application.Current.Windows)
            {
                if (window == _m8322caTestWindow || window == Application.Current.MainWindow) continue;
                targetContainer = FindControlInWindow<ListBox>(window, "CanvasListBox");
                if (targetContainer != null) break;
            }
        }

        if (targetContainer == null)
        {
            CustomMessageBox.Show("Target container (CanvasListBox) not found.", "Error", MsgBoxButton.OK, MsgBoxImage.Warning);
            return;
        }

        try
        {
            string xaml = _layoutSerializationService.SerializeToXaml(targetContainer);
            var previewVm = _serviceProvider.GetRequiredService<LayoutPreviewViewModel>();
            previewVm.XamlContent = xaml;
            previewVm.StatusMessage = $"Captured {((ListBox)targetContainer).Items.Count} items.";

            var previewWindow = new LayoutPreviewWindow(previewVm) { Owner = Application.Current.MainWindow };
            previewWindow.ShowDialog();
        }
        catch (Exception ex)
        {
            _logger.Error($"Snapshot failed: {ex.Message}");
            CustomMessageBox.Show($"Snapshot failed: {ex.Message}", "Error", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    private T? FindControlInWindow<T>(DependencyObject parent, string name) where T : DependencyObject
    {
        T? firstMatch = null;
        FindControlInWindowCore(parent, name, ref firstMatch);
        return firstMatch;
    }

    /// <summary>
    /// 遞迴搜尋視覺樹，優先返回可見的控制項。
    /// 當多個 Tab 各自包含同名控制項時（例如多個 CanvasListBox），
    /// 確保返回目前可見的那一個。
    /// </summary>
    private void FindControlInWindowCore<T>(DependencyObject parent, string name, ref T? result) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T control && (child as FrameworkElement)?.Name == name)
            {
                // 優先選擇可見的控制項
                if (result == null || (child as FrameworkElement)?.IsVisible == true)
                {
                    result = control;
                    if ((child as FrameworkElement)?.IsVisible == true)
                        return; // 找到可見的就直接返回
                }
            }

            FindControlInWindowCore(child, name, ref result);
            // 如果已找到可見的控制項就停止搜尋
            if (result != null && (result as FrameworkElement)?.IsVisible == true)
                return;
        }
    }

    private void UpdateWindowTitle()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        string appVersionStr = $"v{version?.Major}.{version?.Minor}.{version?.Build}.{version?.Revision}";
        string baseTitle = $"GMT Test Tool {appVersionStr}";

        if (!string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion))
            WindowTitle = $"{baseTitle} - FW: {_usbConnectionViewModel.FirmwareVersion}";
        else
            WindowTitle = baseTitle;
    }

    [RelayCommand]
    private void ShowAbout()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        string appVersion = $"v{version?.Major}.{version?.Minor}.{version?.Build}.{version?.Revision}";
        string firmwareVersion = !string.IsNullOrEmpty(ConnectedFirmwareVersion)
            ? ConnectedFirmwareVersion
            : Application.Current.TryFindResource("About_NotConnected") as string ?? "Not Connected";

        _logger.Information($"[About] APP Version: {appVersion}, Firmware Version: {firmwareVersion}");

        string appLabel = Application.Current.TryFindResource("About_AppVersion") as string ?? "APP Version:";
        string fwLabel = Application.Current.TryFindResource("About_FirmwareVersion") as string ?? "Firmware Version:";
        string title = Application.Current.TryFindResource("About_Title") as string ?? "About GMT Test Tool";

        // Load GMT logo from embedded resource
        var logoImage = new Image { Height = 64, Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Center };
        try
        {
            var assembly = System.Reflection.Assembly.GetExecutingAssembly();
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("gmt_horizonaltal_logo.png", StringComparison.OrdinalIgnoreCase));
            if (resourceName != null)
            {
                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream != null)
                {
                    var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    logoImage.Source = bitmap;
                }
            }
        }
        catch { /* logo is optional */ }

        var dialog = new Window
        {
            Title = title,
            Width = 400,
            Height = 280,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            Icon = Application.Current.MainWindow?.Icon,
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Children =
                {
                    logoImage,
                    new TextBlock { Text = appLabel, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) },
                    new TextBox { Text = appVersion, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 12) },
                    new TextBlock { Text = fwLabel, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) },
                    new TextBox { Text = firmwareVersion, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 16) },
                    new Button { Content = "OK", Width = 80, HorizontalAlignment = HorizontalAlignment.Center, IsDefault = true }
                }
            }
        };

        if (dialog.Content is StackPanel panel && panel.Children[^1] is Button okButton)
        {
            okButton.Click += (s, e) => dialog.Close();
        }

        dialog.ShowDialog();
    }

    [RelayCommand]
    private void FinalizeUpdate()
    {
        IsFirmwareMismatch = false;
        _logger.Information("[MainVM] 韌體更新完成，解鎖系統。");
    }

    private async Task CheckForFirmwareUpdateAsync()
    {
        if (_isCheckingFirmware) return;
        _isCheckingFirmware = true;
        try
        {
            string currentFw = _usbConnectionViewModel.FirmwareVersion ?? string.Empty;
            var settings = SystemSettings.Load();
            string targetFw = settings.FirmwareVersion;

            if (currentFw != targetFw && !string.IsNullOrEmpty(currentFw))
            {
                var result = CustomMessageBox.Show(
                    $"偵測到韌體版本不符。\n當前版本: {currentFw}\n目標版本: {targetFw}\n\n必須更新韌體才能繼續使用，是否立即更新？",
                    "韌體強制更新", MsgBoxButton.YesNo, MsgBoxImage.Warning);

                if (result == MsgBoxResult.Yes)
                {
                    string firmwareFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "firmware");
                    string fileName = $"GMT_FW_{targetFw}.bin";
                    string firmwarePath = Path.Combine(firmwareFolder, fileName);

                    if (!File.Exists(firmwarePath))
                    {
                        var files = Directory.GetFiles(firmwareFolder, $"*{targetFw}*.bin");
                        if (files.Length > 0) firmwarePath = files[0];
                    }

                    if (File.Exists(firmwarePath))
                    {
                        _logger.Information($"[MainVM] 進入強制更新模式，目標路徑: {firmwarePath}");

                        // 確保 FirmwareUpdateVM 已初始化
                        if (FirmwareUpdateVM == null)
                        {
                            FirmwareUpdateVM = _serviceProvider.GetRequiredService<FirmwareUpdateViewModel>();
                        }

                        FirmwareUpdateVM.FirmwarePath = firmwarePath;
                        IsFirmwareMismatch = true;

                        // 執行韌體更新
                        _logger.Information("[MainVM] 開始執行自動韌體更新...");
                        _isFirmwareUpdating = true;  // 設定更新中旗標，禁用自動偵測
                        await FirmwareUpdateVM.StartUpdateCommand.ExecuteAsync(null);

                        // 更新完成後的處理流程
                        if (FirmwareUpdateVM.IsUpdateSuccess)
                        {
                            _logger.Information("[MainVM] 韌體更新完成，等待裝置重新連接並進入 Normal 模式...");

                            // 等待裝置重新連接並進入 Normal 模式（最多等待 30 秒）
                            // 裝置啟動流程：斷開 → BOOT mode → Normal mode
                            int reconnectWaitCount = 0;
                            bool isNormalMode = false;
                            int lastLogTime = 0;

                            while (reconnectWaitCount < 300)  // 30 秒
                            {
                                await Task.Delay(100);
                                reconnectWaitCount++;

                                // 每 2 秒輸出一次狀態
                                if (reconnectWaitCount % 20 == 0)
                                {
                                    int elapsedSeconds = reconnectWaitCount / 10;
                                    bool isConnected = _usbConnectionViewModel.IsConnected;
                                    string deviceName = _usbConnectionViewModel.ConnectedDeviceName ?? "未連接";
                                    _logger.Information($"[MainVM] 等待中... ({elapsedSeconds}秒) - 連接狀態: {isConnected}, 裝置: {deviceName}");
                                }

                                // 檢查是否已連接且為 Normal 模式
                                if (_usbConnectionViewModel.IsConnected)
                                {
                                    string deviceName = _usbConnectionViewModel.ConnectedDeviceName ?? "";
                                    if (deviceName.Equals("Normal", StringComparison.OrdinalIgnoreCase))
                                    {
                                        isNormalMode = true;
                                        _logger.Information($"[MainVM] 裝置已進入 Normal 模式！（等待時間: {reconnectWaitCount * 100}ms）");
                                        break;
                                    }
                                    else if (deviceName.Equals("Boot", StringComparison.OrdinalIgnoreCase))
                                    {
                                        // 只在第一次偵測到 BOOT 模式時記錄
                                        if (lastLogTime == 0 || reconnectWaitCount - lastLogTime > 20)
                                        {
                                            _logger.Debug($"[MainVM] 裝置在 BOOT 模式，等待切換到 Normal 模式... ({reconnectWaitCount * 100}ms)");
                                            lastLogTime = reconnectWaitCount;
                                        }
                                    }
                                }
                            }

                            if (isNormalMode)
                            {
                                _logger.Information("[MainVM] 裝置已進入 Normal 模式，等待韌體版本查詢...");

                                // 等待韌體版本查詢完成（最多等待 5 秒）
                                int versionWaitCount = 0;
                                while (string.IsNullOrEmpty(_usbConnectionViewModel.FirmwareVersion) && versionWaitCount < 50)
                                {
                                    await Task.Delay(100);
                                    versionWaitCount++;
                                }

                                // 驗證更新是否成功
                                string newFw = _usbConnectionViewModel.FirmwareVersion ?? string.Empty;
                                if (newFw == targetFw)
                                {
                                    _logger.Information($"[MainVM] 韌體更新成功！當前版本: {newFw}");
                                    IsFirmwareMismatch = false;
                                    CustomMessageBox.Show(
                                        $"韌體更新成功！\n當前版本: {newFw}",
                                        "更新成功", MsgBoxButton.OK, MsgBoxImage.Information);
                                }
                                else
                                {
                                    _logger.Warning($"[MainVM] 韌體版本仍不符！當前: {newFw}, 目標: {targetFw}");
                                    CustomMessageBox.Show(
                                        $"韌體更新後版本仍不符。\n當前版本: {newFw}\n目標版本: {targetFw}\n\n請檢查韌體檔案是否正確。",
                                        "更新失敗", MsgBoxButton.OK, MsgBoxImage.Error);
                                }
                            }
                            else
                            {
                                _logger.Warning("[MainVM] 裝置更新後未能進入 Normal 模式（可能卡在 BOOT 模式或未連接）");
                                CustomMessageBox.Show(
                                    "韌體更新完成，但裝置未能進入 Normal 模式。\n請手動重啟裝置或重新連接。",
                                    "連接失敗", MsgBoxButton.OK, MsgBoxImage.Warning);
                            }
                        }
                        else
                        {
                            _logger.Error("[MainVM] 韌體更新失敗");
                            IsFirmwareMismatch = false;
                        }

                        // 更新流程結束，恢復自動偵測
                        _isFirmwareUpdating = false;
                        _logger.Debug("[MainVM] 韌體更新流程結束，恢復自動版本檢查");
                    }
                    else
                    {
                        CustomMessageBox.Show($"找不到對應版本 {targetFw} 的韌體檔案。\n請檢查 firmware 資料夾。", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                    }
                }
                else
                {
                    // 使用者拒絕更新，不進入強制更新模式，允許繼續使用
                    IsFirmwareMismatch = false;
                    _logger.Information("[MainVM] 使用者跳過韌體更新，繼續進入系統。");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"FW Check Error: {ex.Message}");
            IsFirmwareMismatch = false;
        }
        finally
        {
            _isCheckingFirmware = false;
        }
    }
}
