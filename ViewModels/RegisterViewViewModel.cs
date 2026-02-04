using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.ComponentModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Win32;
using Microsoft.Extensions.DependencyInjection;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Views;
using GmtTestTool.Helpers;

using GmtTestTool.Interfaces;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Infrastructure;

namespace GmtTestTool.ViewModels;

/// <summary>
/// RegisterView 的 ViewModel（独立模块）
/// 负责所有与暂存器检视相关的功能
/// </summary>
public partial class RegisterViewViewModel : ObservableObject, IRegisterViewViewModel
{
    private readonly ILogger _logger;
    private readonly JsonParser _jsonParser;
    private readonly ConsoleViewModel _consoleViewModel;
    private readonly IHardwareControlService _hardwareControlService;
    private readonly UsbDeviceManager _usbDeviceManager;
    private readonly IServiceProvider _serviceProvider;
    private readonly I2cConfigService _i2cConfigService;
    private readonly UartConfigService _uartConfigService;
    private readonly RegisterTestViewModel _registerTestViewModel;
    private readonly IOperationModeService _operationModeService;
    private readonly IRegistryCacheService _registryCache;
    private readonly CommunityToolkit.Mvvm.Messaging.IMessenger _messenger;
    private readonly GmtTestTool.Services.Interfaces.ISnapshotService _snapshotService;
    private readonly GmtTestTool.Services.Interfaces.IChipSnapshotService _chipSnapshotService;
    private readonly GmtTestTool.Services.Interfaces.IChipStateService _chipStateService;
    private readonly GmtTestTool.Services.Interfaces.ICsvSnapshotService _csvSnapshotService;
    private readonly ChipModelCacheService _chipModelCacheService;
    private IHardwareInterface? _hardwareService;
    private string _currentFilePath = string.Empty;
    private ProtocolType _currentProtocol = ProtocolType.Unknown;
    private bool _isUpdatingFromService = false;  // 避免循環通知的標誌
    private RegisterAccessDemoWindow? _accessDemoWindow; // 程式化存取示範視窗
    private RegisterTestWindow? _registerTestWindow; // 暫存器測試視窗
    private bool _disableGlobalSync = false; // 禁用全域晶片同步（用於多視窗模式）
    private bool _isIndependentMode = false; // 獨立模式（不與全域 I2C 配置同步）
    private readonly Guid _instanceId = Guid.NewGuid(); // 此 ViewModel 的唯一識別碼（用於防止多視窗重複寫入）

    private TaggedFieldsDemoWindow? _taggedFieldsDemoWindow; // 欄位監控示範視窗
    private System.Threading.CancellationTokenSource? _loadingCts; // 用於取消之前的載入任務

    /// <summary>
    /// 主視窗 ViewModel，由 MainWindow 注入
    /// </summary>
    public MainViewModel? MainViewModel { get; set; }

    /// <summary>是否啟用快照加密 (AES)</summary>
    [ObservableProperty]
    private bool _isSnapshotEncryptionEnabled = true;

    /// <summary>加密 CheckBox 的顯示狀態 (UserMode 下隱藏)</summary>
    [ObservableProperty]
    private Visibility _encryptionCheckBoxVisibility = Visibility.Collapsed;

    /// <summary>是否隱藏晶片選擇工具列</summary>
    [ObservableProperty]
    private Visibility _chipSelectionToolbarVisibility = Visibility.Visible;

    /// <summary>是否為 GXXXX 多晶片模式</summary>
    [ObservableProperty]
    private bool _isGxxxxMultiChipMode = false;

    /// <summary>晶片選擇 ComboBox 的顯示狀態（在 GXXXX 多晶片模式下隱藏）</summary>
    [ObservableProperty]
    private Visibility _chipComboBoxVisibility = Visibility.Visible;

    /// <summary>重新載入按鈕的顯示狀態（在 GXXXX 多晶片模式下顯示）</summary>
    [ObservableProperty]
    private Visibility _reloadButtonVisibility = Visibility.Collapsed;

    /// <summary>搜尋文字</summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>狀態訊息</summary>
    [ObservableProperty]
    private string _statusMessage = "就緒";

    /// <summary>是否已連線硬體</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetVisibleRegistersCommand))]
    private bool _isConnected;

    /// <summary>可用的 Chip 清單</summary>
    public ObservableCollection<ChipInfo> AvailableChips { get; set; } = new();

    /// <summary>選中的 Chip</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetVisibleRegistersCommand))]
    private ChipInfo? _selectedChip;

    /// <summary>
    /// 當全域晶片狀態變更時，同步本地選中項
    /// </summary>
    private void OnGlobalChipChanged(string? chipName, object sender)
    {
        // 防護 1: 忽略自己發出的事件
        if (sender == this || chipName == null || _disableGlobalSync) return;

        // 防護 2: 如果當前已經是該晶片，直接返回（避免重複載入）
        if (SelectedChip?.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase) == true)
        {
            return;
        }

        // 防護 3: 在 AvailableChips 中尋找匹配的晶片
        var match = AvailableChips.FirstOrDefault(c => c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            _logger.Debug($"[RegisterView] 收到全域同步訊息，切換至晶片: {chipName}");
            SelectedChip = match;
        }
    }

    /// <summary>暫存器樹狀結構的根項目</summary>
    public ObservableCollection<RegisterItemViewModel> RegisterTree { get; set; } = new();

    /// <summary>樹狀檢視中選中的項目</summary>
    [ObservableProperty]
    private RegisterItemViewModel? _selectedTreeItem;

    /// <summary>連線狀態文字</summary>
    public string ConnectionStatus => IsConnected ? "已連線" : "未連線";

    /// <summary>目前載入的檔案名稱</summary>
    [ObservableProperty]
    private string _currentFileName = "未載入檔案";

    /// <summary>
    /// 取得目前應用程式版本
    /// </summary>
    public string AppVersion
    {
        get
        {
            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return $"v{version?.Major}.{version?.Minor}.{version?.Build}.{version?.Revision}";
        }
    }

    /// <summary>全域數值顯示格式</summary>
    [ObservableProperty]
    private NumericFormat _globalFormat = NumericFormat.Hex;

    /// <summary>允許編輯唯讀暫存器（測試模式）</summary>
    [ObservableProperty]
    private bool _allowEditReadOnly = false;

    /// <summary>是否顯示視圖（成功載入檔案後顯示）</summary>
    [ObservableProperty]
    private bool _isViewVisible = false;

    /// <summary>是否顯示右側資訊面板</summary>
    [ObservableProperty]
    private bool _isShowInfoPanel = false;

    /// <summary>是否啟用欄位連動計算邏輯 (預設開啟)</summary>
    [ObservableProperty]
    private bool _isLinkageEnabled = true;

    /// <summary>是否暫時抑制自動寫入 (用於避免連動邏輯觸發非預期的硬體寫入)</summary>
    [ObservableProperty]
    private bool _isSuppressingAutoWrite = false;

    // --- 非同步讀寫與中斷機制屬性 ---
    private System.Threading.CancellationTokenSource? _operationCts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    [NotifyCanExecuteChangedFor(nameof(ReadAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetVisibleRegistersCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelOperationCommand))]
    private bool _isReadingAll;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    [NotifyCanExecuteChangedFor(nameof(ReadAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetVisibleRegistersCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelOperationCommand))]
    private bool _isWritingAll;

    [ObservableProperty]
    private double _opProgress;

    /// <summary>硬體是否正在忙碌執行操作</summary>
    public bool IsBusy => IsReadingAll || IsWritingAll;

    /// <summary>是否可以取消當前操作</summary>
    public bool CanCancel => IsBusy;
    // --------------------------------


    /// <summary>自動寫入：當暫存器值變更時自動寫入硬體</summary>
    [ObservableProperty]
    private bool _autoWrite = false;

    /// <summary>自動驗證：寫入後自動讀取驗證</summary>
    [ObservableProperty]
    private bool _autoVerify = false;

    /// <summary>是否為後門模式或工程模式</summary>
    public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;

    /// <summary>是否純工程模式</summary>
    public bool IsEngineeringMode => _operationModeService.CurrentMode == OperationMode.EngineeringMode;

    /// <summary>
    /// 是否正在執行批次操作 (例如 ReadAll 或 ApplySnapshot)
    /// </summary>
    [ObservableProperty] private bool _isBatchOperating = false;

    /// <summary>是否正在載入晶片定義</summary>
    [ObservableProperty]
    private bool _isLoading = false;

    /// <summary>當前使用的協議（顯示用）</summary>
    public string CurrentProtocol
    {
        get
        {
            var protocolStr = _currentProtocol.ToDisplayString();
            if (_currentProtocol == ProtocolType.I2C)
            {
                if (Is8BitAddress)
                {
                    return $"{protocolStr} (0x{I2cDeviceAddress:X2} [8-bit])";
                }
                else
                {
                    return $"{protocolStr} (0x{(I2cDeviceAddress >> 1):X2} [7-bit])";
                }
            }
            return protocolStr;
        }
    }

    /// <summary>使用 Mock 服務（測試模式）</summary>
    [ObservableProperty]
    private bool _useMockService = false;

    /// <summary>原始檔案或載入配置的基準 CRC 值</summary>
    [ObservableProperty]
    private string _fileCrc = "FILE: 0x0000";

    /// <summary>當前晶片的暫存器即時 CRC 值 (Register)</summary>
    [ObservableProperty]
    private string _chipCrc = "REG: 0x0000";

    // ===== 硬體通訊參數 =====

    /// <summary>I2C EEPROM 頁大小（bytes）</summary>
    [ObservableProperty]
    private int _i2cBytesPerPage = 8;

    /// <summary>I2C 讀取指令間隔延遲（毫秒）</summary>
    [ObservableProperty]
    private int _i2cReadDelay = 10;

    /// <summary>I2C 寫入指令間隔延遲（毫秒）</summary>
    [ObservableProperty]
    private int _i2cWriteDelay = 10;

    /// <summary>I2C 讀取超時時間（毫秒）</summary>
    [ObservableProperty]
    private int _i2cReadTimeout = 100;

    /// <summary>I2C 寫入超時時間（毫秒）</summary>
    [ObservableProperty]
    private int _i2cWriteTimeout = 1000;

    /// <summary>I2C 暫存器位址寬度（8 或 16 位元）</summary>
    [ObservableProperty]
    private uint _i2cAddressSize = 8;

    /// <summary>I2C 數值寬度（位元數）</summary>
    [ObservableProperty]
    private uint _i2cValueSize = 8;

    /// <summary>I2C 設備地址（7 位元地址，最高位為 R/W）</summary>
    [ObservableProperty]
    private byte _i2cDeviceAddress = 0xA0;

    /// <summary>是否顯示為 8 位元位址模式</summary>
    [ObservableProperty]
    private bool _is8BitAddress = true;


    /// <summary>UART 讀取指令間隔延遲（毫秒）</summary>
    [ObservableProperty]
    private int _uartReadDelay = 10;

    /// <summary>UART 寫入指令間隔延遲（毫秒）</summary>
    [ObservableProperty]
    private int _uartWriteDelay = 10;

    /// <summary>UART 波特率</summary>
    [ObservableProperty]
    private int _uartBaudRate = 9600;

    /// <summary>UART 停止位 (1=One, 2=Two)</summary>
    [ObservableProperty]
    private int _uartStopBits = 1;

    /// <summary>UART 同位檢查 ("none", "odd", "even")</summary>
    [ObservableProperty]
    private string _uartParity = "none";

    /// <summary>UART 讀取超時 (ms)</summary>
    [ObservableProperty]
    private int _uartReadTimeout = 2000;

    /// <summary>UART 寫入超時 (ms)</summary>
    [ObservableProperty]
    private int _uartWriteTimeout = 1000;

    /// <summary>UART 每頁位元組數</summary>
    [ObservableProperty]
    private int _uartBytesPerPage = 8;

    /// <summary>
    /// 建構函式：使用 DI 注入所需服務
    /// </summary>
    public RegisterViewViewModel(
        ILogger logger,
        JsonParser jsonParser,
        ConsoleViewModel consoleViewModel,
        UsbDeviceManager usbDeviceManager,
        IServiceProvider serviceProvider,
        I2cConfigService i2cConfigService,
        UartConfigService uartConfigService,
        RegisterTestViewModel registerTestViewModel,
        IOperationModeService operationModeService,
        IHardwareControlService hardwareControlService,
        IRegistryCacheService registryCache,
        GmtTestTool.Services.Interfaces.ISnapshotService snapshotService,
        GmtTestTool.Services.Interfaces.IChipSnapshotService chipSnapshotService,
        GmtTestTool.Services.Interfaces.IChipStateService chipStateService,
        GmtTestTool.Services.Interfaces.ICsvSnapshotService csvSnapshotService,
        ChipModelCacheService chipModelCacheService,
        CommunityToolkit.Mvvm.Messaging.IMessenger messenger)
    {
        _logger = logger;
        _jsonParser = jsonParser;
        _consoleViewModel = consoleViewModel;
        _usbDeviceManager = usbDeviceManager;
        _serviceProvider = serviceProvider;
        _i2cConfigService = i2cConfigService;
        _uartConfigService = uartConfigService;
        _registerTestViewModel = registerTestViewModel;
        _operationModeService = operationModeService;
        _hardwareControlService = hardwareControlService;
        _registryCache = registryCache;
        _snapshotService = snapshotService;
        _chipSnapshotService = chipSnapshotService;
        _chipStateService = chipStateService;
        _csvSnapshotService = csvSnapshotService;
        _chipModelCacheService = chipModelCacheService;
        _messenger = messenger;

        // 初始化加密 UI 狀態
        UpdateEncryptionUiState();

        // 訂閱全域晶片變更事件
        _chipStateService.ChipChanged += OnGlobalChipChanged;

        // 訂閱操作模式變更事件
        _operationModeService.PropertyChanged += OnOperationModeChanged;

        // 訂閱 I2C 配置變更事件（實現與 I2C Test View 的雙向同步）
        _i2cConfigService.I2cConfigChanged += OnI2cConfigChanged;

        // 訂閱 UART 配置變更事件（實現與 UART Test View 的雙向同步）
        _uartConfigService.UartConfigChanged += OnUartConfigChanged;

        // 初始化硬體服務（預設 UART）
        _currentProtocol = ProtocolType.UART;
        _hardwareService = _hardwareControlService.CreateProtocolService(
            _currentProtocol,
            useMock: UseMockService,
            deviceAddress: null); // Explicitly pass null for address or omit if default

        // 訂閱 USB 連接狀態變更事件
        _usbDeviceManager.ConnectionStateChanged += OnUsbConnectionStateChanged;
        _usbDeviceManager.DeviceDisconnected += OnUsbDeviceDisconnected;

        // 同步當前的連接狀態（防止初始化時已連接但未收到事件）
        IsConnected = _usbDeviceManager.IsConnected;
        _logger.Debug($"RegisterViewViewModel 初始連接狀態: {IsConnected}");

        // 設定初始狀態訊息
        StatusMessage = "就緒";

        _logger.Debug("RegisterViewViewModel 已初始化");
        _logger.Debug($"使用硬體服務: {_hardwareService.GetType().Name}, 協議: {CurrentProtocol}");
    }

    /// <summary>
    /// 初始化：載入系統設定並自動載入晶片
    /// 此方法應在 MainWindow 載入後呼叫，避免在建構子中操作 UI 相關元件 (如 Owner 屬性)
    /// </summary>
    public async Task InitializeAsync()
    {
        try
        {
            // 載入硬體通訊參數（從 I2C 配置服務和 uartconfig.json）
            await LoadHardwareSettingsAsync();

            var settings = SystemSettings.Load();
            _logger.Information($"已載入系統設定：韌體版本={settings.FirmwareVersion}, 晶片系列={settings.ChipFamily}, 預設晶片={settings.ChipName}");

            // 執行自動載入邏輯
            await AutoLoadChipFromSettings(settings);

            // 確保 UI 命令狀態更新
            ReadAllCommand.NotifyCanExecuteChanged();
            WriteAllCommand.NotifyCanExecuteChanged();
            ResetVisibleRegistersCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            _logger.Warning($"無法載入系統設定：{ex.Message}");
        }
    }

    /// <summary>
    /// 設定為獨立模式（用於多視窗場景，禁用全域晶片同步）
    /// </summary>
    public void SetIndependentMode(bool independent = true)
    {
        _isIndependentMode = independent;
        _disableGlobalSync = independent;
        _logger.Debug($"RegisterViewViewModel 獨立模式: {independent}");
    }

    /// <summary>
    /// 隱藏晶片選擇工具列（用於 GXXXX 多晶片視圖）
    /// </summary>
    public void HideChipSelectionToolbar()
    {
        ChipSelectionToolbarVisibility = Visibility.Collapsed;
    }

    /// <summary>
    /// 顯示晶片選擇工具列（用於 GXXXX 多晶片視圖視窗關閉時恢復）
    /// </summary>
    public void ShowChipSelectionToolbar()
    {
        ChipSelectionToolbarVisibility = Visibility.Visible;
    }

    /// <summary>
    /// 設定為 GXXXX 多晶片模式（隱藏 ComboBox，顯示重新載入按鈕）
    /// </summary>
    /// <param name="isMultiChipMode">是否為多晶片模式</param>
    public void SetGxxxxMultiChipMode(bool isMultiChipMode)
    {
        IsGxxxxMultiChipMode = isMultiChipMode;
        ChipComboBoxVisibility = isMultiChipMode ? Visibility.Collapsed : Visibility.Visible;
        ReloadButtonVisibility = isMultiChipMode ? Visibility.Visible : Visibility.Collapsed;
        _logger.Debug($"RegisterViewViewModel GXXXX 多晶片模式: {isMultiChipMode}");
    }

    /// <summary>
    /// 根據系統設定自動載入晶片
    /// </summary>
    private async Task AutoLoadChipFromSettings(SystemSettings settings)
    {
        try
        {
            if (string.IsNullOrEmpty(settings.ChipFamily))
                return;

            // 根據 ChipFamily 構造 JSON 檔案路徑
            // EmbeddedResourceHelper 會優先從文件系統載入（允許用戶覆蓋），找不到則回退到嵌入式資源
            string jsonFileName = $"{settings.ChipFamily}.json";
            string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips", jsonFileName);

            _logger.Debug($"準備載入晶片定義檔：{jsonFileName}");

            // 優先讀取 system.json 指定的型號
            string? targetChipName = settings.ChipName;

            if (!string.IsNullOrEmpty(targetChipName))
            {
                _logger.Debug($"根據系統設定載入晶片名稱：{targetChipName}");
            }
            else
            {
                // 若 system.json 未指定，則嘗試從全域服務獲取 (它已經從註冊表載入)
                targetChipName = _chipStateService.CurrentChipName;
                if (!string.IsNullOrEmpty(targetChipName))
                {
                    _logger.Debug($"從全域狀態獲取到上次使用的晶片名稱：{targetChipName}");
                }
            }

            // 載入檔案
            await LoadFile(filePath);

            // 延遲 500ms，確保進度對話框已完全關閉
            await Task.Delay(500);

            // 在載入的 chips 中尋找 targetChipName 並選中
            if (!string.IsNullOrEmpty(targetChipName))
            {
                foreach (var chip in AvailableChips)
                {
                    if (chip.Name.Equals(targetChipName, StringComparison.OrdinalIgnoreCase))
                    {
                        SelectedChip = chip;
                        _logger.Debug($"自動選中晶片：{chip.Name}");
                        break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"自動載入晶片失敗：{ex.Message}");
        }
    }


    /// <summary>
    /// 從 I2C 配置服務和 uartconfig.json 載入硬體通訊參數
    /// </summary>
    private async Task LoadHardwareSettingsAsync()
    {
        try
        {
            // 從 I2C 配置服務載入配置（避免循環通知）
            _isUpdatingFromService = true;

            var i2cConfig = await _i2cConfigService.GetConfigAsync();
            I2cBytesPerPage = i2cConfig.BytesPerPage;
            I2cReadDelay = i2cConfig.ReadDelay;
            I2cWriteDelay = i2cConfig.WriteDelay;
            I2cReadTimeout = i2cConfig.ReadTimeout;
            I2cWriteTimeout = i2cConfig.WriteTimeout;
            I2cAddressSize = i2cConfig.AddressSize;
            I2cValueSize = i2cConfig.ValueSize;
            I2cDeviceAddress = i2cConfig.DeviceAddress;
            Is8BitAddress = i2cConfig.Is8BitAddress;

            _isUpdatingFromService = false;

            // 從 UART 配置服務載入配置（避免循環通知）
            _isUpdatingFromService = true;

            var uartConfig = _uartConfigService.CurrentConfig;
            UartReadDelay = uartConfig.ReadDelay;
            UartWriteDelay = uartConfig.WriteDelay;
            UartBaudRate = uartConfig.BaudRate;
            UartStopBits = uartConfig.StopBits;
            UartParity = uartConfig.Parity;
            UartReadTimeout = uartConfig.ReadTimeout;
            UartWriteTimeout = uartConfig.WriteTimeout;
            UartBytesPerPage = uartConfig.BytesPerPage;

            _isUpdatingFromService = false;

            // 同步到硬體服務
            SyncSettingsToHardwareService();
            // 應用 UART 硬體配置 (非同步)
            await ApplyUartSettingsAsync();
        }
        catch (Exception ex)
        {
            _logger.Error($"載入硬體設定失敗：{ex.Message}");
        }
    }

    /// <summary>
    /// 同步設定到硬體服務
    /// </summary>
    private void SyncSettingsToHardwareService()
    {
        if (_hardwareService == null)
            return;

        // 根據協議類型設定對應的參數
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DefaultReadDelay = I2cReadDelay;
            i2cService.DefaultWriteDelay = I2cWriteDelay;
            i2cService.BytesPerPage = I2cBytesPerPage;
            i2cService.DefaultReadTimeout = I2cReadTimeout;       // 新增：讀取超時
            i2cService.DefaultWriteTimeout = I2cWriteTimeout;     // 新增：寫入超時
            i2cService.AddressSize = I2cAddressSize;              // 新增：位址寬度
            i2cService.ValueSize = I2cValueSize;                  // 新增：數值寬度
            i2cService.DeviceAddress = I2cDeviceAddress;          // 新增：設備地址
        }
        else if (_hardwareService is UartOverHidService uartService)
        {
            uartService.DefaultReadDelay = UartReadDelay;
            uartService.DefaultWriteDelay = UartWriteDelay;
            uartService.DefaultReadTimeout = UartReadTimeout;
            uartService.DefaultWriteTimeout = UartWriteTimeout;
            // 注意：BaudRate, Parity, StopBits 需要透過 ApplyUartSettingsAsync 發送指令
        }
    }

    // ===== 屬性變更處理 =====

    /// <summary>I2C 頁大小變更時</summary>
    partial void OnI2cBytesPerPageChanged(int value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.BytesPerPage = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateBytesPerPageAsync(value, this);
        }
    }

    /// <summary>I2C 讀取延遲變更時</summary>
    partial void OnI2cReadDelayChanged(int value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DefaultReadDelay = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateReadDelayAsync(value, this);
        }
    }

    /// <summary>I2C 寫入延遲變更時</summary>
    partial void OnI2cWriteDelayChanged(int value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DefaultWriteDelay = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateWriteDelayAsync(value, this);
        }
    }

    /// <summary>I2C 讀取超時變更時</summary>
    partial void OnI2cReadTimeoutChanged(int value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DefaultReadTimeout = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateReadTimeoutAsync(value, this);
        }
    }

    /// <summary>I2C 寫入超時變更時</summary>
    partial void OnI2cWriteTimeoutChanged(int value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DefaultWriteTimeout = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateWriteTimeoutAsync(value, this);
        }
    }

    /// <summary>I2C 位址寬度變更時</summary>
    partial void OnI2cAddressSizeChanged(uint value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.AddressSize = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateAddressSizeAsync(value, this);
        }
    }

    /// <summary>I2C 數值寬度變更時</summary>
    partial void OnI2cValueSizeChanged(uint value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.ValueSize = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateValueSizeAsync(value, this);
        }
    }

    /// <summary>I2C 設備地址變更時</summary>
    partial void OnI2cDeviceAddressChanged(byte value)
    {
        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DeviceAddress = value;
        }

        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateDeviceAddressAsync(value, this);
        }

        OnPropertyChanged(nameof(CurrentProtocol));
    }

    /// <summary>I2C 地址模式變更時</summary>
    partial void OnIs8BitAddressChanged(bool value)
    {
        // 更新共享配置服務（避免循環通知）
        if (!_isUpdatingFromService)
        {
            _ = _i2cConfigService.UpdateIs8BitAddressAsync(value, this);
        }

        OnPropertyChanged(nameof(CurrentProtocol));
    }

    /// <summary>當選中的樹狀項目變更時</summary>
    partial void OnSelectedTreeItemChanged(RegisterItemViewModel? value)
    {
        // 如果選中的是 Peripheral 或其子項目，更新 I2C 設備地址
        if (_currentProtocol != ProtocolType.I2C)
            return;

        PeripheralModel? peripheral = null;

        if (value?.Type == RegisterItemViewModel.ItemType.Peripheral)
        {
            peripheral = value.Peripheral;
        }
        else if (value?.Type == RegisterItemViewModel.ItemType.Register)
        {
            peripheral = FindPeripheralForRegister(value);
        }
        else if (value?.Type == RegisterItemViewModel.ItemType.Field)
        {
            var (p, _) = FindRegisterInfoForField(value);
            peripheral = p;
        }

        // 如果找到周邊且有定義 I2C 設備地址，更新 UI 和同步到 I2C Test View
        if (peripheral?.I2cDeviceAddress != null)
        {
            I2cDeviceAddress = peripheral.I2cDeviceAddress.Value;
            // 降低日誌等級或過濾 Backdoor
            bool isBackdoor = peripheral.Tag.Contains("backdoor", StringComparison.OrdinalIgnoreCase);
            if (!isBackdoor)
            {
                _logger.Debug($"已根據周邊 {peripheral.Name} 更新 I2C 設備地址: 0x{peripheral.I2cDeviceAddress.Value:X2}");
            }
        }
    }

    /// <summary>UART 讀取延遲變更時</summary>
    partial void OnUartReadDelayChanged(int value)
    {
        if (_hardwareService is UartOverHidService uartService)
        {
            uartService.DefaultReadDelay = value;
        }
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateReadDelayAsync(value, sender: this);
        }
    }

    /// <summary>UART 寫入延遲變更時</summary>
    partial void OnUartWriteDelayChanged(int value)
    {
        if (_hardwareService is UartOverHidService uartService)
        {
            uartService.DefaultWriteDelay = value;
        }
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateWriteDelayAsync(value, sender: this);
        }
    }

    /// <summary>UART 讀取超時變更時</summary>
    partial void OnUartReadTimeoutChanged(int value)
    {
        if (_hardwareService is UartOverHidService uartService)
        {
            uartService.DefaultReadTimeout = value;
        }
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateReadTimeoutAsync(value, sender: this);
        }
    }

    /// <summary>UART 寫入超時變更時</summary>
    partial void OnUartWriteTimeoutChanged(int value)
    {
        if (_hardwareService is UartOverHidService uartService)
        {
            uartService.DefaultWriteTimeout = value;
        }
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateWriteTimeoutAsync(value, sender: this);
        }
    }

    /// <summary>UART 每頁位元組數變更時</summary>
    partial void OnUartBytesPerPageChanged(int value)
    {
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateBytesPerPageAsync(value, sender: this);
        }
    }

    /// <summary>UART 波特率變更時</summary>
    partial void OnUartBaudRateChanged(int value)
    {
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateBaudRateAsync(value, sender: this);
            _ = ApplyUartSettingsAsync();
        }
    }

    /// <summary>UART 停止位變更時</summary>
    partial void OnUartStopBitsChanged(int value)
    {
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateStopBitsAsync(value, sender: this);
            _ = ApplyUartSettingsAsync();
        }
    }

    /// <summary>UART 同位檢查變更時</summary>
    partial void OnUartParityChanged(string value)
    {
        if (!_isUpdatingFromService)
        {
            _ = _uartConfigService.UpdateParityAsync(value, sender: this);
            _ = ApplyUartSettingsAsync();
        }
    }

    /// <summary>
    /// 應用 UART 設定到硬體 (發送 Config 指令)
    /// </summary>
    private async Task ApplyUartSettingsAsync()
    {
        if (_hardwareService is IUartProtocolService uartService && IsConnected)
        {
            try
            {
                // 轉換 Parity
                int parity = UartParity.ToLower() switch
                {
                    "odd" => 1,
                    "even" => 2,
                    _ => 0 // none
                };

                // 轉換 StopBits (JSON: 1/2 -> Protocol: 0/1)
                int stopBits = (UartStopBits == 2) ? 1 : 0;

                await uartService.ConfigureAsync((uint)UartBaudRate, parity, stopBits);
                _logger.Notice($"已應用 UART 設定: Baud={UartBaudRate}, Parity={UartParity}, Stop={UartStopBits}");
            }
            catch (Exception ex)
            {
                _logger.Warning($"應用 UART 設定失敗: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 當 I2C 配置服務的配置變更時（實現與 I2C Test View 的雙向同步）
    /// </summary>

    private void OnI2cConfigChanged(object? sender, I2cConfigChangedEventArgs e)
    {
        // 如果是獨立模式，忽略全域 I2C 配置變更
        if (_isIndependentMode) return;

        _isUpdatingFromService = true;

        if (e.Config.Is8BitAddress != Is8BitAddress)
            Is8BitAddress = e.Config.Is8BitAddress;

        I2cBytesPerPage = e.Config.BytesPerPage;
        I2cReadDelay = e.Config.ReadDelay;
        I2cWriteDelay = e.Config.WriteDelay;
        I2cReadTimeout = e.Config.ReadTimeout;
        I2cWriteTimeout = e.Config.WriteTimeout;
        I2cAddressSize = e.Config.AddressSize;
        I2cValueSize = e.Config.ValueSize;
        I2cDeviceAddress = e.Config.DeviceAddress;

        _isUpdatingFromService = false;

        // 同步到硬體服務
        SyncSettingsToHardwareService();

        OnPropertyChanged(nameof(CurrentProtocol));

        _logger.Debug($"已同步 I2C 配置變更（來源: {sender?.GetType().Name ?? "Unknown"}，變更屬性: {e.ChangedProperty}）");
    }

    /// <summary>
    /// UART 配置變更事件處理（來自 UartConfigService，用於跨視圖同步）
    /// </summary>
    private void OnUartConfigChanged(object? sender, UartConfigChangedEventArgs e)
    {
        // 如果變更來自自己，則不處理（避免循環更新）
        if (sender == this) return;

        // 更新 UI（避免觸發儲存）
        _isUpdatingFromService = true;

        UartReadDelay = e.Config.ReadDelay;
        UartWriteDelay = e.Config.WriteDelay;
        UartBaudRate = e.Config.BaudRate;
        UartStopBits = e.Config.StopBits;
        UartParity = e.Config.Parity;
        UartReadTimeout = e.Config.ReadTimeout;
        UartWriteTimeout = e.Config.WriteTimeout;
        UartBytesPerPage = e.Config.BytesPerPage;

        _isUpdatingFromService = false;

        _logger.Debug($"已同步 UART 配置變更（來源: {sender?.GetType().Name ?? "Unknown"}）");
    }

    /// <summary>
    /// 當全域格式改變時，更新所有欄位的格式
    /// </summary>
    partial void OnGlobalFormatChanged(NumericFormat value)
    {
        UpdateAllFieldsFormat(value);
    }

    /// <summary>
    /// 遞迴更新所有欄位的格式
    /// </summary>
    private void UpdateAllFieldsFormat(NumericFormat format)
    {
        foreach (var peripheral in RegisterTree)
        {
            UpdateItemFormat(peripheral, format);
        }
    }

    /// <summary>
    /// 遞迴更新單一項目及其子項目的格式
    /// </summary>
    private void UpdateItemFormat(RegisterItemViewModel item, NumericFormat format)
    {
        // 如果是 Register，更新格式
        if (item.Type == RegisterItemViewModel.ItemType.Register && item.Register != null)
        {
            item.Register.Format = format;
        }

        // 如果是 Field 且 BitWidth > 1，更新格式
        if (item.Type == RegisterItemViewModel.ItemType.Field &&
            item.Field != null &&
            item.Field.BitWidth > 1)
        {
            item.Field.Format = format;
        }

        // 遞迴處理子項目
        foreach (var child in item.Children)
        {
            UpdateItemFormat(child, format);
        }
    }

    /// <summary>
    /// 設定默認展開狀態：Peripheral 展開，Register 折疊（不顯示 Field）
    /// </summary>
    private void SetDefaultExpandState()
    {
        foreach (var peripheral in RegisterTree)
        {
            peripheral.IsExpanded = true; // Peripheral 展開
            peripheral.IsFieldsExpanded = false; // Peripheral 的折疊控制默認未勾選

            foreach (var register in peripheral.Children)
            {
                register.IsExpanded = false; // Register 折疊，不顯示 Field
            }
        }
    }

    /// <summary>
    /// 展開到指定層級
    /// </summary>
    private void ExpandToLevel(ExpandLevel level)
    {
        foreach (var peripheral in RegisterTree)
        {
            ExpandItemToLevel(peripheral, level, 1);
        }
    }

    /// <summary>
    /// 遞迴展開項目到指定層級
    /// </summary>
    /// <param name="item">當前項目</param>
    /// <param name="targetLevel">目標層級</param>
    /// <param name="currentLevel">當前層級（1=Peripheral, 2=Register, 3=Field）</param>
    private void ExpandItemToLevel(RegisterItemViewModel item, ExpandLevel targetLevel, int currentLevel)
    {
        // 根據當前層級和目標層級決定是否展開
        if (currentLevel <= (int)targetLevel)
        {
            item.IsExpanded = true;

            // 遞迴處理子項目
            foreach (var child in item.Children)
            {
                ExpandItemToLevel(child, targetLevel, currentLevel + 1);
            }
        }
        else
        {
            item.IsExpanded = false;

            // 折疊所有子項目
            foreach (var child in item.Children)
            {
                SetItemExpanded(child, false);
            }
        }
    }

    /// <summary>
    /// 設定所有節點的展開狀態
    /// </summary>
    private void SetAllExpanded(bool isExpanded)
    {
        foreach (var peripheral in RegisterTree)
        {
            SetItemExpanded(peripheral, isExpanded);
        }
    }

    /// <summary>
    /// 遞迴設定單一項目及其子項目的展開狀態
    /// </summary>
    private void SetItemExpanded(RegisterItemViewModel item, bool isExpanded)
    {
        item.IsExpanded = isExpanded;

        // 遞迴處理所有子項目
        foreach (var child in item.Children)
        {
            SetItemExpanded(child, isExpanded);
        }
    }

    /// <summary>
    /// 當 IsConnected 改變時觸發
    /// </summary>
    partial void OnIsConnectedChanged(bool value)
    {
        OnPropertyChanged(nameof(ConnectionStatus));
        _logger.Debug($"IsConnected 已變更為 {value}");
    }

    /// <summary>
    /// 當 USB 連接狀態改變時的處理（由 UsbDeviceManager 事件觸發）
    /// </summary>
    private void OnUsbConnectionStateChanged(object? sender, HidConnectionState state)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            IsConnected = (state == HidConnectionState.Connected);
            _logger.Debug($"USB 連接狀態變更: {state}, IsConnected={IsConnected}");

            // 如果連接到 I2C 協定的 USB 裝置，自動啟用 AutoWrite 和 AutoVerify
            if (IsConnected)
            {
                UpdateAutoWriteAndVerifyForI2c();

                // 如果是 I2C 協定，自動初始化時鐘頻率
                if (_currentProtocol == ProtocolType.I2C)
                {
                    _ = InitializeI2cClockAsync();
                }
                // 如果是 UART 協定，自動配置 UART
                else if (_currentProtocol == ProtocolType.UART)
                {
                    _ = ApplyUartSettingsAsync();
                }
            }
        });
    }

    /// <summary>
    /// 當 USB 裝置斷開時的處理
    /// </summary>
    private void OnUsbDeviceDisconnected(object? sender, EventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            IsConnected = false;
            StatusMessage = "USB 裝置已斷開";
            _logger.Information("USB 裝置已斷開連接");
        });
    }

    /// <summary>
    /// 當使用 I2C 協定且 USB 已連接時，自動啟用 AutoWrite 和 AutoVerify
    /// </summary>
    private void UpdateAutoWriteAndVerifyForI2c()
    {
        // 檢查當前協定是否為 I2C 且 USB 已連接
        if (_currentProtocol == ProtocolType.I2C && IsConnected)
        {
            // 自動啟用 AutoWrite 和 AutoVerify
            if (!AutoWrite || !AutoVerify)
            {
                AutoWrite = true;
                AutoVerify = true;
                _logger.Notice("I2C 協定已連接，自動啟用 AutoWrite 和 AutoVerify");
            }
        }
    }

    /// <summary>
    /// 當使用 I2C 協定且連接成功時，自動初始化 I2C 時鐘頻率
    /// </summary>
    private async Task InitializeI2cClockAsync()
    {
        // 檢查當前協定是否為 I2C 且服務可用
        if (_currentProtocol == ProtocolType.I2C && _hardwareService is II2cService i2cService)
        {
            try
            {
                // 從配置檔案載入時鐘頻率
                var config = I2cConfig.LoadFromFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "i2cconfig.json"));
                await i2cService.SetClockAsync(config.Clock);
                _logger.Information($"已自動初始化 I2C 時鐘頻率: {config.Clock} Hz");
            }
            catch (ObjectDisposedException)
            {
                _logger.Debug("自動初始化 I2C 時鐘取消: 服務已釋放");
            }
            catch (OperationCanceledException)
            {
                _logger.Debug("自動初始化 I2C 時鐘取消: 操作已取消");
            }
            catch (Exception ex)
            {
                _logger.Warning($"自動初始化 I2C 時鐘失敗: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Force sync current I2C address to shared config service
    /// (Used when switching tabs in multi-chip mode)
    /// </summary>
    public async Task SyncI2cAddressToConfigServiceAsync()
    {
        if (_currentProtocol == ProtocolType.I2C && _hardwareService is II2cService i2cService)
        {
            var currentAddress = i2cService.DeviceAddress;
            _logger.Debug($"[MultiChip] Syncing I2C address to config service: 0x{currentAddress:X2}");

            _isUpdatingFromService = true; // Prevent circular updates
            I2cDeviceAddress = i2cService.DeviceAddress; // Triggers OnI2cDeviceAddressChanged
            _isUpdatingFromService = false;
        }
        await Task.CompletedTask;
    }

    /// <summary>
    /// 根據名稱選擇晶片 (供 MainViewModel 同步使用)
    /// </summary>
    public async Task SelectChipByNameAsync(string chipName, string familyName)
    {
        // 1. 決定目標 JSON 檔案名稱
        // 優先讀取 system.json 設定的 chipFamily (例如 MXXXX)，因為這對應到實際的檔名 (MXXXX.json)
        // 如果傳入的 familyName (例如 M8322) 與檔名不一致，我們應該信任 system.json
        var settings = SystemSettings.Load();
        string jsonFileName = !string.IsNullOrEmpty(settings.ChipFamily) ? settings.ChipFamily : familyName;
        string targetJsonFile = $"{jsonFileName}.json";

        string expectedFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips", targetJsonFile);

        // 優化：如果當前已載入的檔案路徑與目標一致，且 AvailableChips 不為空，則不需要重新載入
        // 這裡比較完整路徑，忽略大小寫
        bool needReload = AvailableChips.Count == 0 ||
                          !_currentFilePath.Equals(expectedFilePath, StringComparison.OrdinalIgnoreCase);

        if (needReload)
        {
            _logger.Information($"[Sync] 載入晶片定義檔: {targetJsonFile}...");
            try
            {
                await LoadFile(expectedFilePath);
            }
            catch (Exception ex)
            {
                _logger.Error($"載入 {targetJsonFile} 失敗: {ex.Message}");
                // 若載入失敗，嘗試 fallback 到傳入的 familyName (如果是 M8322.json 這種情況)
                if (jsonFileName != familyName)
                {
                    string fallbackFile = $"{familyName}.json";
                    _logger.Information($"[Sync] 嘗試 Fallback 載入: {fallbackFile}...");
                    string fallbackPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips", fallbackFile);
                    try { await LoadFile(fallbackPath); } catch { /* Ignore fallback error */ }
                }
            }
        }

        // 2. 搜尋並選中目標晶片
        var targetChip = AvailableChips.FirstOrDefault(c => c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
        if (targetChip != null)
        {
            // 重要：只在晶片真的不同時才設定，避免觸發不必要的事件循環
            if (SelectedChip != targetChip)
            {
                _logger.Debug($"[Sync] 切換晶片: {SelectedChip?.Name ?? "null"} → {chipName}");

                // 更新 SelectedChip (這會觸發 OnSelectedChipChanged，啟動一個背景任務並建立 _loadTcs)
                SelectedChip = targetChip;

                // 等待由 OnSelectedChipChanged 啟動的載入任務完成
                if (_loadTcs != null)
                {
                    _logger.Information($"[Sync] 已同步選中晶片: {chipName}，正在等待定義載入完成...");
                    await _loadTcs.Task;
                }
            }
            else
            {
                _logger.Debug($"[Sync] 晶片 {chipName} 已經是當前選中項，跳過重複選擇");
            }
        }
        else
        {
            _logger.Warning($"[Sync] 在 {targetJsonFile} 中找不到晶片: {chipName}");
        }
    }

    private System.Threading.Tasks.TaskCompletionSource<bool>? _loadTcs;

    private bool IsGxxxxFamily()
    {
        // 1. 檢查當前載入的檔案名稱
        if (!string.IsNullOrEmpty(_currentFilePath) &&
            Path.GetFileNameWithoutExtension(_currentFilePath).Equals("GXXXX", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 2. 備援：檢查當前選中晶片的名稱 (G 系列通常以 G 開頭)
        if (SelectedChip?.Name != null && SelectedChip.Name.StartsWith("G", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// 當 SelectedChip 改變時觸發
    /// </summary>
    partial void OnSelectedChipChanged(ChipInfo? value)
    {
        // 更新加密 UI 狀態
        UpdateEncryptionUiState();

        // 0. 同步到全域晶片狀態服務 (確保其他 ComboBox 聯動)
        // 若禁用全域同步，則不廣播晶片變更
        // 重要：只在晶片名稱真的改變時才廣播，避免循環觸發
        if (value != null && !_disableGlobalSync)
        {
            // 檢查是否真的需要廣播（避免重複廣播相同晶片）
            if (_chipStateService.CurrentChipName != value.Name)
            {
                _chipStateService.SelectChip(value.Name, this);
            }
        }

        // 1. 立即取消先前的載入任務
        _loadingCts?.Cancel();
        _loadingCts?.Dispose();
        _loadingCts = new System.Threading.CancellationTokenSource();
        var token = _loadingCts.Token;

        // 重置等待源
        _loadTcs?.TrySetResult(false);
        _loadTcs = new System.Threading.Tasks.TaskCompletionSource<bool>();

        // 立即設定為載入狀態並清空樹狀結構，防止其他元件讀取到過時或不完整的資料
        IsLoading = true;
        RegisterTree.Clear();

        if (value != null)
        {
            _logger.Debug($"晶片已切換為: {value.Name}，正在啟動載入程序...");

            // 切換協議
            SwitchProtocol(value);

            // 載入晶片 (在 UI 執行緒啟動，內部非同步執行)
            _ = StartLoadingSequenceAsync(token);
        }
        else
        {
            IsLoading = false;
            _loadTcs?.TrySetResult(true);
        }
    }

    private async Task StartLoadingSequenceAsync(System.Threading.CancellationToken token)
    {
        try
        {
            await LoadSelectedChip(token);
            _loadTcs?.TrySetResult(true);
        }
        catch (OperationCanceledException)
        {
            _loadTcs?.TrySetResult(false);
        }
        catch (Exception ex)
        {
            _logger.Error($"載入晶片序列發生錯誤: {ex.Message}");
            _loadTcs?.TrySetException(ex);
        }
    }

    /// <summary>
    /// 根據選中的 Chip 切換硬體協議
    /// </summary>
    private async void SwitchProtocol(ChipInfo chipInfo)
    {
        try
        {
            // 解析協議類型
            ProtocolType newProtocol = chipInfo.Protocol.ToProtocolType();

            // 如果協議沒變，不需要切換
            if (newProtocol == _currentProtocol)
            {
                _logger.Debug($"協議未變更: {CurrentProtocol}");
                return;
            }

            _logger.Information($"切換協議: {_currentProtocol.ToDisplayString()} → {newProtocol.ToDisplayString()}");

            // 記錄之前的連線狀態
            bool wasConnected = IsConnected;

            // 更新協議
            _currentProtocol = newProtocol;
            OnPropertyChanged(nameof(CurrentProtocol));

            // 創建新的硬體服務
            _hardwareService = _hardwareControlService.CreateProtocolService(
                _currentProtocol,
                useMock: UseMockService,
                deviceAddress: chipInfo.Address);

            // 設定硬體服務的格式資訊
            if (_hardwareService != null)
            {
                _hardwareService.AddressSize = chipInfo.AddressSize;
                _hardwareService.ValueSize = chipInfo.ValueSize;
                _logger.Debug($"已設定硬體服務格式: AddressSize={chipInfo.AddressSize}, ValueSize={chipInfo.ValueSize}");

                // 同步硬體通訊參數（延遲、頁大小等）
                SyncSettingsToHardwareService();
                _logger.Debug($"已同步硬體通訊參數至新服務");

                // 同步 I2C 設備地址到配置服務（特別是在多晶片模式下切換 Tab 時）
                if (newProtocol == ProtocolType.I2C && _hardwareService is II2cService i2cService)
                {
                    // 更新 I2cDeviceAddress 屬性，這會觸發 I2cConfigService 同步
                    _isUpdatingFromService = true; // 避免循環更新
                    I2cDeviceAddress = i2cService.DeviceAddress;
                    _isUpdatingFromService = false;
                    _logger.Debug($"已同步 I2C 設備地址至配置服務: 0x{i2cService.DeviceAddress:X2}");
                }
            }

            _logger.Notice($"已切換至 {CurrentProtocol} 協議，設備地址: {chipInfo.Address}");

            // 同步連接狀態：由於 USB 連接由 UsbDeviceManager 統一管理，
            // 切換協議不會影響底層連接，直接同步狀態即可
            IsConnected = _usbDeviceManager.IsConnected;
            _logger.Debug($"協議切換後連接狀態: IsConnected={IsConnected}");

            if (IsConnected)
            {
                StatusMessage = $"已切換至 {CurrentProtocol} 協議（連接中）";

                // 如果切換到 I2C 協定且 USB 已連接，自動啟用 AutoWrite 和 AutoVerify
                UpdateAutoWriteAndVerifyForI2c();

                // 如果切換到 UART 協定且 USB 已連接，應用 UART 設定
                if (_currentProtocol == ProtocolType.UART)
                {
                    await ApplyUartSettingsAsync();
                }
            }
            else
            {
                StatusMessage = $"已切換至 {CurrentProtocol} 協議（未連接）";
            }
        }
        catch (Exception ex)
        {
            _logger.Exception("切換協議失敗", ex);
            StatusMessage = $"切換協議失敗: {ex.Message}";
        }
    }

    /// <summary>
    /// 當 SearchText 改變時觸發
    /// </summary>
    partial void OnSearchTextChanged(string value)
    {
        FilterRegisters();
    }

    /// <summary>
    /// 取得目前所有暫存器的快照數據 (排除 backdoor)
    /// </summary>
    public ChipSnapshotModel GetSnapshotData(bool includeBackdoor = false)
    {
        var model = new ChipSnapshotModel
        {
            ChipTag = SelectedChip?.Name ?? string.Empty,
            ChipName = SelectedChip?.Name ?? string.Empty,
            SavedMode = _operationModeService.CurrentMode,
            Timestamp = DateTime.Now
        };

        // 遍歷樹狀結構
        foreach (var peripheralNode in RegisterTree)
        {
            // [Modified] 根據參數決定是否排除標記為 backdoor 的周邊
            if (!includeBackdoor && peripheralNode.Type == RegisterItemViewModel.ItemType.Peripheral &&
                peripheralNode.Peripheral?.Tag?.Equals(GlobalConstants.Security.BackdoorTag, StringComparison.OrdinalIgnoreCase) == true)
            {
                continue;
            }

            foreach (var registerNode in peripheralNode.Children)
            {
                if (registerNode.Type == RegisterItemViewModel.ItemType.Register && registerNode.Register != null)
                {
                    model.Registers.Add(new RegisterValueEntry
                    {
                        Name = registerNode.DisplayName,
                        Address = registerNode.Register.AddressOffset + (peripheralNode.Peripheral?.BaseAddress ?? 0),
                        Value = registerNode.Register.Value
                    });
                }
            }
        }

        return model;
    }

    /// <summary>
    /// 套用快照數據到暫存器樹
    /// </summary>
    public void ApplySnapshotData(ChipSnapshotModel snapshot)
    {
        if (snapshot?.Registers == null) return;

        try
        {
            // 1. 暫時抑制所有 Peripheral 的 CRC 更新
            foreach (var pNode in RegisterTree)
            {
                if (pNode.Peripheral != null) pNode.Peripheral.IsSuppressingCrcUpdate = true;
            }

            try
            {
                // 建立查找表 (位址 -> 數值)
                var valueMap = new Dictionary<uint, uint>();
                foreach (var entry in snapshot.Registers)
                {
                    if (!valueMap.ContainsKey(entry.Address))
                    {
                        valueMap.Add(entry.Address, entry.Value);
                    }
                }

                foreach (var peripheralNode in RegisterTree)
                {
                    uint baseAddr = peripheralNode.Peripheral?.BaseAddress ?? 0;
                    foreach (var registerNode in peripheralNode.Children)
                    {
                        if (registerNode.Type == RegisterItemViewModel.ItemType.Register && registerNode.Register != null)
                        {
                            uint absAddr = registerNode.Register.AddressOffset + baseAddr;
                            if (valueMap.TryGetValue(absAddr, out uint value))
                            {
                                // 直接更新數值，這會自動觸發欄位更新
                                registerNode.Register.Value = value;
                            }
                        }
                    }
                }
            }
            finally
            {
                // 2. 恢復並執行一次性更新
                foreach (var pNode in RegisterTree)
                {
                    if (pNode.Peripheral != null)
                    {
                        pNode.Peripheral.IsSuppressingCrcUpdate = false;
                        pNode.Peripheral.UpdateCrc();
                    }
                }
                // 更新全域 CRC
                UpdateChipCrc();
            }

            _logger.Information($"已套用快照數據：{snapshot.Registers.Count} 個暫存器");
        }
        catch (Exception ex)
        {
            _logger.Error($"套用快照數據失敗: {ex.Message}");
        }
    }

    /// <summary>
    /// 等待目前的載入任務完成
    /// </summary>
    public async Task WaitForLoadAsync()
    {
        while (IsLoading)
        {
            await Task.Delay(50);
        }
    }

    /// <summary>
    /// 更新當前晶片的暫存器即時 CRC 值 (REG)
    /// </summary>
    public void UpdateChipCrc()
    {
        try
        {
            if (RegisterTree.Count > 0)
            {
                string crc = _chipSnapshotService.CalculateStandardCrc(RegisterTree);
                ChipCrc = $"REG: 0x{crc}";
            }
            else
            {
                ChipCrc = "REG: 0x0000";
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"更新晶片即時 CRC 失敗: {ex.Message}");
            ChipCrc = "REG: ERROR";
        }
    }

    /// <summary>
    /// 更新當前晶片的基準 CRC 值 (FILE)
    /// 代表載入 JSON 或配置檔時的原始狀態
    /// </summary>
    public void UpdateFileCrc()
    {
        try
        {
            if (RegisterTree.Count > 0)
            {
                string crc = _chipSnapshotService.CalculateStandardCrc(RegisterTree);
                FileCrc = $"FILE: 0x{crc}";
            }
            else
            {
                FileCrc = "FILE: 0x0000";
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"更新晶片基準 CRC 失敗: {ex.Message}");
            FileCrc = "FILE: ERROR";
        }
    }

    private List<RegisterModel> GetNonBackdoorRegisters()
    {
        var allRegisters = new List<RegisterModel>();
        foreach (var peripheralNode in RegisterTree)
        {
            if (peripheralNode.Peripheral != null)
            {
                // 排除標記為 "backdoor" 的周邊暫存器
                if (peripheralNode.Peripheral.Tag != null &&
                    peripheralNode.Peripheral.Tag.Contains("backdoor", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                allRegisters.AddRange(peripheralNode.Peripheral.Registers);
            }
        }
        return allRegisters;
    }

    /// <summary>
    /// 載入 JSON 格式檔案
    /// </summary>
    [RelayCommand]
    public async Task LoadFile()
    {
        var openFileDialog = new OpenFileDialog
        {
            Title = "選擇暫存器定義檔案",
            Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*",
            FilterIndex = 1
        };

        // 如果有先前的路徑，設定為預設目錄
        if (!string.IsNullOrEmpty(_currentFilePath))
        {
            openFileDialog.InitialDirectory = Path.GetDirectoryName(_currentFilePath);
            openFileDialog.FileName = Path.GetFileName(_currentFilePath);
        }
        else
        {
            string chipsFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips");
            openFileDialog.InitialDirectory = Directory.Exists(chipsFolder) ? chipsFolder : AppDomain.CurrentDomain.BaseDirectory;
        }

        if (openFileDialog.ShowDialog() == true)
        {
            await LoadFile(openFileDialog.FileName);
        }
    }

    /// <summary>
    /// 程式化載入指定檔案
    /// </summary>

    /// <summary>
    /// 清除暫存器樹狀結構，並釋放資源
    /// </summary>
    public void ClearRegisterTree()
    {
        // 先取消訂閱事件，防止 Memory Leak
        UnsubscribeFromRegisterChanges();

        if (RegisterTree != null)
        {
            foreach (var item in RegisterTree)
            {
                item.Dispose();
            }
            RegisterTree.Clear();
        }
    }

    public async Task LoadFile(string filePath)
    {
        _currentFilePath = filePath;
        CurrentFileName = Path.GetFileName(_currentFilePath);
        await LoadAvailableChipsAsync();
    }

    /// <summary>
    /// 非同步載入可用的 Chip 清單（顯示進度視窗）
    /// </summary>
    private async Task LoadAvailableChipsAsync()
    {
        ProgressWindow? progressWindow = null;

        try
        {
            if (string.IsNullOrEmpty(_currentFilePath))
            {
                StatusMessage = "請先選擇檔案";
                _logger.Warning("未選擇檔案");
                IsViewVisible = false;
                return;
            }

            // 不檢查 File.Exists，因為檔案可能是嵌入式資源
            // EmbeddedResourceHelper 會自動處理文件系統優先、嵌入式資源備援的邏輯

            // 建立進度視窗
            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
            progressWindow.Owner = System.Windows.Application.Current.MainWindow;

            // 設定為滾動進度模式（無超時）
            progressWindow.ViewModel.SetRollingMode("正在載入晶片清單...");

            progressWindow.Show();

            _logger.Debug($"正在載入檔案: {_currentFilePath}");

            // 建立進度回報器（同時更新 UI 和輸出到 Console）
            var progress = new Progress<string>(message =>
            {
                progressWindow.ViewModel.UpdateMessage(message);
                StatusMessage = message;
                _logger.Debug($"[載入進度] {message}");  // 輸出到 ConsoleWindow
            });

            // 取得所有 Chip（async 版本）
            var chips = await _jsonParser.GetAvailableChipsAsync(_currentFilePath, progress);

            AvailableChips.Clear();
            foreach (var chip in chips)
            {
                AvailableChips.Add(chip);
                if (_operationModeService.CurrentMode != OperationMode.UserMode)
                {
                    _logger.Debug($"找到晶片: {chip.Name} ({chip.HardwareVersion})");
                }
            }

            // [Modified] 不要自動選擇第一個 Chip，讓 system.json 或註冊表決定
            // 只有當 AvailableChips 不為空時，才顯示視圖（但等待外部程式碼設定 SelectedChip）
            if (AvailableChips.Count > 0)
            {
                // SelectedChip = AvailableChips[0]; // REMOVED: 不要預設選第一個
                IsViewVisible = true;
            }
            else
            {
                // 沒有找到晶片，隱藏視圖
                IsViewVisible = false;
            }

            StatusMessage = $"從 {CurrentFileName} 找到 {chips.Count} 個 Chip 版本";
            _logger.Debug($"成功載入 {chips.Count} 個晶片版本");

            // 延遲關閉進度視窗讓使用者看到成功訊息
            await Task.Delay(300);
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入 Chip 清單失敗: {ex.Message}";
            _logger.Exception("載入晶片清單失敗", ex);
            // 載入失敗，隱藏視圖
            IsViewVisible = false;

            // 顯示錯誤訊息 1 秒
            if (progressWindow != null)
            {
                progressWindow.ViewModel.UpdateMessage($"載入失敗: {ex.Message}");
                await Task.Delay(1000);
            }
        }
        finally
        {
            // 關閉進度視窗
            progressWindow?.Close();
        }
    }

    [RelayCommand]
    private async Task LoadSelectedChip(System.Threading.CancellationToken token = default)
    {
        ProgressWindow? progressWindow = null;
        IsLoading = true;

        try
        {
            if (SelectedChip == null)
            {
                StatusMessage = "請先選擇 Chip 版本";
                _logger.Warning("未選擇晶片版本");
                return;
            }

            if (string.IsNullOrEmpty(_currentFilePath))
            {
                StatusMessage = "請先選擇檔案";
                _logger.Warning("未選擇檔案");
                return;
            }

            // 建立進度視窗
            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
            progressWindow.Owner = System.Windows.Application.Current.MainWindow;
            progressWindow.ViewModel.SetRollingMode($"正在載入 {SelectedChip.Name}...");
            progressWindow.Show();

            StatusMessage = $"正在載入 {SelectedChip.Name} 暫存器定義...";
            _logger.Debug($"正在解析晶片 {SelectedChip.Name} 的暫存器定義");

            // 建立進度回報器
            var progress = new Progress<string>(message =>
            {
                progressWindow.ViewModel.UpdateMessage(message);
                StatusMessage = message;
                _logger.Debug($"[載入進度] {message}");
            });

            // 解析指定 Chip 的檔案（async 版本）
            // 獨立模式：不使用 Cache，避免多個 ViewModel 訂閱同一個 RegisterModel 造成重複操作
            // 共享模式：使用 Cache 確保多視窗共享同一份 RegisterModel
            List<PeripheralModel> peripherals;
            if (_isIndependentMode)
            {
                _logger.Debug($"[獨立模式] 載入獨立的 RegisterModel 實例（不使用快取）for chip: {SelectedChip.Name}");
                peripherals = await _jsonParser.ParseJsonFileAsync(_currentFilePath, SelectedChip.Name, progress);
            }
            else
            {
                _logger.Debug($"[共享模式] 使用快取的 RegisterModel 實例 for chip: {SelectedChip.Name}");
                peripherals = await _chipModelCacheService.GetOrLoadChipDataAsync(
                    SelectedChip.Name,
                    _currentFilePath,
                    _jsonParser,
                    progress);
                _logger.Debug($"[共享模式] 取得 {peripherals.Count} 個 Peripherals for chip: {SelectedChip.Name}");
            }

            // 檢查任務是否已被取消
            if (token.IsCancellationRequested)
            {
                _logger.Debug($"載入任務 {SelectedChip.Name} 已被取消（檢測點 1）");
                return;
            }

            _logger.Debug($"解析完成，正在建立 ViewModel 樹狀結構...");

            // 1. 在背景執行緒建立所有 ViewModel
            uint addressSize = SelectedChip.AddressSize;
            var treeResult = await Task.Run(() =>
            {
                var tempTree = new List<RegisterItemViewModel>();
                foreach (var peripheral in peripherals)
                {
                    // 這裡執行耗時的物件建立與欄位解析
                    tempTree.Add(RegisterItemViewModel.FromPeripheral(peripheral, addressSize, _logger, ReadSingleRegister, WriteSingleRegister, OnRegisterValueChanged));
                }
                return tempTree;
            }, token);

            // 再次檢查取消狀態
            if (token.IsCancellationRequested)
            {
                _logger.Debug($"載入任務 {SelectedChip.Name} 已被取消（檢測點 2）");
                return;
            }

            // 2. 更新 RegisterTree (回到 UI 執行緒)
            _logger.Debug($"正在將 {treeResult.Count} 個模組更新至 UI 樹...");

            // 為了提升效能，在大量更新前先清空，並釋放舊資源
            ClearRegisterTree();
            foreach (var item in treeResult)
            {
                RegisterTree.Add(item);
            }

            _logger.Debug($"暫存器樹狀結構建立完成，共 {RegisterTree.Count} 個周邊模組");

            // 訂閱所有 Register 的值變更事件（用於更新全域 CRC）
            SubscribeToRegisterChanges();

            // 套用全域格式到所有欄位
            UpdateAllFieldsFormat(GlobalFormat);

            // 設定默認展開狀態：展開 Peripheral 和 Register，但折疊 Field
            SetDefaultExpandState();

            // 應用過濾規則（隱藏 UserMode 下的 backdoor）
            FilterRegisters();

            // 設定硬體服務的格式資訊
            if (_hardwareService != null)
            {
                _hardwareService.AddressSize = SelectedChip.AddressSize;
                _hardwareService.ValueSize = SelectedChip.ValueSize;
                _logger.Debug($"已設定硬體服務格式: AddressSize={SelectedChip.AddressSize}, ValueSize={SelectedChip.ValueSize}");
            }

            // 如果是 I2C 協議，從 chip JSON 載入 I2C 配置參數（chip 配置優先）
            if (SelectedChip.Protocol.Equals("i2c", StringComparison.OrdinalIgnoreCase))
            {
                byte? deviceAddress = null;

                // 解析設備地址（如果有提供）
                if (!string.IsNullOrEmpty(SelectedChip.Address))
                {
                    try
                    {
                        if (SelectedChip.Address.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                        {
                            deviceAddress = Convert.ToByte(SelectedChip.Address, 16);
                        }
                        else
                        {
                            deviceAddress = byte.Parse(SelectedChip.Address);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Warning($"無法解析 chip 的設備地址 '{SelectedChip.Address}': {ex.Message}");
                    }
                }

                // 處理 AddressMode (7-bit vs 8-bit)
                if (deviceAddress.HasValue && !SelectedChip.Is8BitAddress)
                {
                    byte originalAddr = deviceAddress.Value;
                    deviceAddress = (byte)(originalAddr << 1);
                    _logger.Debug($"I2C 地址從 7-bit (0x{originalAddr:X2}) 轉換為 8-bit (0x{deviceAddress:X2})");
                }

                if (_isIndependentMode)
                {
                    // 獨立模式：僅更新本地硬體服務，不影響全域配置
                    if (deviceAddress.HasValue) I2cDeviceAddress = deviceAddress.Value;
                    I2cAddressSize = SelectedChip.AddressSize;
                    I2cValueSize = SelectedChip.ValueSize;
                    Is8BitAddress = SelectedChip.Is8BitAddress;

                    // 手動同步到硬體服務
                    SyncSettingsToHardwareService();

                    _logger.Debug($"[IndependentMode] 已更新本地 I2C 配置 (不影響全域): Address=0x{I2cDeviceAddress:X2}");
                }
                else
                {
                    // 應用 chip 配置到 I2C 配置服務（批次更新以減少事件觸發）
                    await _i2cConfigService.UpdateMultipleAsync(
                        deviceAddress: deviceAddress,
                        addressSize: SelectedChip.AddressSize,
                        valueSize: SelectedChip.ValueSize,
                        is8BitAddress: SelectedChip.Is8BitAddress,
                        sender: this
                    );
                }

                _logger.Debug($"已從 chip JSON 載入 I2C 配置: Address={SelectedChip.Address}, AddressSize={SelectedChip.AddressSize}bit, ValueSize={SelectedChip.ValueSize}bit");
            }

            var totalRegisters = peripherals.Sum(p => p.Registers.Count);
            StatusMessage = $"成功載入 {SelectedChip.Name}: {peripherals.Count} 個周邊模組，共 {totalRegisters} 個暫存器";
            _logger.Debug($"成功載入 {SelectedChip.Name}: {peripherals.Count} 個周邊，共 {totalRegisters} 個暫存器");
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入失敗: {ex.Message}";
            _logger.Exception("載入暫存器定義失敗", ex);

            // 顯示錯誤訊息 1 秒
            if (progressWindow != null)
            {
                progressWindow.ViewModel.UpdateMessage($"載入失敗: {ex.Message}");
                await Task.Delay(1000);
            }
        }
        finally
        {
            // 關閉進度視窗
            progressWindow?.Close();
            IsLoading = false;
        }

        // 更新全域 CRC (僅即時)
        UpdateChipCrc();

        // 發送載入完成訊息 (在 IsLoading = false 之後發送)
        if (SelectedChip != null)
        {
            _messenger.Send(new ChipLoadedMessage(SelectedChip.Name));
        }
    }

    /// <summary>
    /// 當操作模式變更時觸發
    /// </summary>
    private void OnOperationModeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
        {
            // 重新應用過濾邏輯
            FilterRegisters();
            // 更新加密 UI 狀態
            UpdateEncryptionUiState();
            // 通知屬性變更
            OnPropertyChanged(nameof(IsBackDoorOrEngineeringMode));
            OnPropertyChanged(nameof(IsEngineeringMode));
        }
    }

    /// <summary>
    /// 更新加密 UI 狀態 (UserMode 強制加密且隱藏 CheckBox)
    /// </summary>
    private void UpdateEncryptionUiState()
    {
        bool isGxxxx = IsGxxxxFamily();

        if (_operationModeService.CurrentMode == OperationMode.UserMode)
        {
            // UserMode: 除了 GXXXX 系列外，強制加密並隱藏 CheckBox
            IsSnapshotEncryptionEnabled = !isGxxxx;
            EncryptionCheckBoxVisibility = Visibility.Collapsed;
        }
        else
        {
            // 非 UserMode: 顯示 CheckBox，保留當前選擇 (或預設)
            // 如果是 GXXXX，預設不勾選加密
            if (isGxxxx) IsSnapshotEncryptionEnabled = false;
            EncryptionCheckBoxVisibility = Visibility.Visible;
        }
    }

    #region Register Config Commands (formerly Snapshot)

    [RelayCommand]
    public async Task SaveRegisterConfigAsync()
    {
        try
        {
            if (RegisterTree.Count == 0)
            {
                CustomMessageBox.Show("目前沒有暫存器數據可供儲存。", "提示", MsgBoxButton.OK, MsgBoxImage.Information);
                return;
            }

            bool encrypt = IsSnapshotEncryptionEnabled;
            bool isGxxxx = IsGxxxxFamily();
            bool includeBackdoor = false;

            // 新規則：Non User Mode: ask if save backdoor registers (Default is No)
            if (_operationModeService.CurrentMode != OperationMode.UserMode)
            {
                var result = CustomMessageBox.Show("是否要包含後門 (Backdoor) 暫存器的數值？", "儲存選項", MsgBoxButton.YesNo, MsgBoxImage.Question);
                includeBackdoor = (result == MsgBoxResult.Yes);
                _logger.Information($"[Snapshot] 使用者選擇{(includeBackdoor ? "包含" : "排除")}後門暫存器");
            }

            // 新規則：Non User Mode, ask if encrypted (GXXXX 系列不詢問且預設不加密)
            if (_operationModeService.CurrentMode != OperationMode.UserMode && !isGxxxx)
            {
                var result = CustomMessageBox.Show("是否要對快照檔案進行加密 (AES)？", "儲存選項", MsgBoxButton.YesNo, MsgBoxImage.Question);
                encrypt = (result == MsgBoxResult.Yes);
                // 同步 UI 狀態
                IsSnapshotEncryptionEnabled = encrypt;
            }
            else if (isGxxxx)
            {
                encrypt = false;
                IsSnapshotEncryptionEnabled = false;
            }

            // 使用新服務產生建議檔名與計算 CRC
            string chipName = SelectedChip?.Name ?? "Chip";
            string suggestedName = _chipSnapshotService.GenerateSuggestedFileName(chipName, _operationModeService.CurrentMode, RegisterTree);
            string crcHex = _chipSnapshotService.CalculateStandardCrc(RegisterTree);

            var saveFileDialog = new SaveFileDialog
            {
                Filter = GlobalConstants.CONFIG_FILE_FILTER,
                FileName = suggestedName
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                string fwVersion = MainViewModel?.ConnectedFirmwareVersion ?? "Unknown";

                // [Fix] 若韌體版本為 Unknown 且硬體已連線，嘗試重新查詢一次 (避免非同步初始化尚未完成)
                if (fwVersion == "Unknown" && IsConnected && MainViewModel != null)
                {
                    _logger.Information("[Snapshot] 韌體版本目前為 Unknown，嘗試即時查詢...");
                    await MainViewModel.RefreshFirmwareVersionAsync();
                    fwVersion = MainViewModel.ConnectedFirmwareVersion ?? "Unknown";
                }

                // Get extended attributes if current chip extender is available
                IDictionary<string, object?>? extendedAttributes = null;
                if (MainViewModel?.CurrentFamilyViewModel?.CurrentChip is IChipSnapshotExtender extender)
                {
                    extendedAttributes = extender.GetExtendedAttributes();
                    var definitions = extender.GetExtendedAttributeDefinitions();

                    if (definitions != null && definitions.Any())
                    {
                        var missingList = new List<string>();
                        foreach (var def in definitions)
                        {
                            if (!extendedAttributes.ContainsKey(def.Key) || extendedAttributes[def.Key] == null)
                            {
                                missingList.Add(def.Value);
                            }
                        }

                        if (missingList.Any())
                        {
                            string fields = string.Join("、", missingList);
                            _logger.Warning($"[Snapshot] 儲存時偵測到擴展屬性缺失: {fields}");
                            CustomMessageBox.Show($"提醒：以下擴展屬性尚未選擇，將以空值儲存：\n- {fields}", "資料不完整", MsgBoxButton.OK, MsgBoxImage.Warning);
                        }
                    }

                    _logger.Information($"[Snapshot] 正在收集擴展屬性 ({extendedAttributes?.Count ?? 0} 項)...");
                }

                // 執行存檔 (包含 Metadata: chipTag, appVersion, fwVersion)
                bool success = await _chipSnapshotService.SaveSnapshotAsync(
                    saveFileDialog.FileName,
                    RegisterTree,
                    crcHex,
                    chipName,
                    AppVersion,
                    fwVersion,
                    encrypt,
                    extendedAttributes,
                    includeBackdoor);

                if (success)
                {
                    _logger.Information($"暫存器配置已儲存至：{saveFileDialog.FileName} (加密: {encrypt})");
                }
                else
                {
                    CustomMessageBox.Show("儲存快照失敗，請檢查日誌。", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"儲存配置失敗：{ex.Message}");
            CustomMessageBox.Show($"儲存失敗：{ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    [RelayCommand]
    public async Task LoadRegisterConfigAsync()
    {
        try
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = GlobalConstants.CONFIG_FILE_FILTER
            };

            if (openFileDialog.ShowDialog() == true)
            {
                IsBatchOperating = true;
                try
                {
                    string selectedFilePath = openFileDialog.FileName;
                    ChipSnapshotModel? snapshot = null;
                    bool isEncrypted = false;

                    // 檢查是否為 CSV 格式
                    string fileExtension = Path.GetExtension(selectedFilePath).ToLowerInvariant();
                    if (fileExtension == ".csv")
                    {
                        // 顯示 MessageBox 通知用戶這是舊格式
                        var confirmResult = CustomMessageBox.Show(
                            "偵測到舊版 CSV 格式的暫存器配置檔。\n\n此格式已過時，系統將自動轉換為新的 JSON 格式。\n\n是否要繼續轉換並載入？",
                            "舊格式檔案",
                            MsgBoxButton.YesNo,
                            MsgBoxImage.Question);

                        if (confirmResult != MsgBoxResult.Yes)
                        {
                            _logger.Information("使用者取消 CSV 轉換操作");
                            return;
                        }

                        // 解析 CSV 檔案
                        _logger.Information($"開始解析舊版 CSV 檔案: {selectedFilePath}");
                        snapshot = await _csvSnapshotService.ParseCsvFileAsync(selectedFilePath);

                        if (snapshot == null)
                        {
                            CustomMessageBox.Show("無法解析 CSV 檔案，格式不正確。", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                            return;
                        }

                        // 注入當前版本資訊
                        snapshot.AppVersion = AppVersion;
                        try
                        {
                            snapshot.FirmwareVersion = SystemSettings.Load().FirmwareVersion;
                        }
                        catch
                        {
                            snapshot.FirmwareVersion = "Unknown";
                        }

                        // 判斷晶片類型並決定加密方式
                        bool shouldEncrypt = DetermineEncryptionForCsvConversion(snapshot.ChipTag);

                        // 提示用戶選擇存檔位置（使用重新計算的 CRC 生成建議檔名）
                        var saveFileDialog = new SaveFileDialog
                        {
                            Filter = shouldEncrypt ? "Encrypted JSON (*.enc)|*.enc" : "JSON Files (*.json)|*.json",
                            FileName = GenerateConvertedFileName(snapshot, shouldEncrypt),
                            DefaultExt = shouldEncrypt ? ".enc" : ".json"
                        };

                        if (saveFileDialog.ShowDialog() != true)
                        {
                            _logger.Information("使用者取消 CSV 轉換存檔操作");
                            return;
                        }

                        // 儲存為 JSON 格式
                        string outputPath = saveFileDialog.FileName;
                        _logger.Information($"正在將 CSV 轉換為 JSON 格式: {outputPath} (加密: {shouldEncrypt})");

                        if (shouldEncrypt)
                        {
                            await _snapshotService.SaveToEncryptedAsync(outputPath, snapshot);
                        }
                        else
                        {
                            await _snapshotService.SaveToPlainJsonAsync(outputPath, snapshot);
                        }

                        _logger.Information($"CSV 轉換完成: {outputPath}");
                        CustomMessageBox.Show($"轉換成功！\n\n新檔案已儲存至：\n{outputPath}", "轉換完成", MsgBoxButton.OK, MsgBoxImage.Information);

                        // 更新檔案路徑為新的 JSON 檔案，繼續載入流程
                        selectedFilePath = outputPath;
                        isEncrypted = shouldEncrypt;
                    }
                    else
                    {
                        // 原有的 JSON/ENC 載入流程
                        (snapshot, isEncrypted) = await _snapshotService.LoadSnapshotAsync(selectedFilePath);
                    }

                    // 以下為共用的載入流程（無論來源是 CSV 轉換還是直接載入）
                    if (snapshot == null)
                    {
                        CustomMessageBox.Show("無法載入配置檔案，格式不正確或解密失敗。", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                        return;
                    }

                    // 安全檢查
                    bool isUserMode = _operationModeService.CurrentMode == OperationMode.UserMode;

                    // Chip Tag 比對
                    if (snapshot.ChipTag != SelectedChip?.Name)
                    {
                        if (isUserMode)
                        {
                            CustomMessageBox.Show("晶片版本不合", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                            return;
                        }
                        else
                        {
                            // Engineering/Backdoor Mode: 提示差異並詢問切換
                            string msg = $"檔案中的晶片標記 ({snapshot.ChipTag}) 與目前選擇的晶片 ({SelectedChip?.Name}) 不符。\n\n是否要自動切換至 '{snapshot.ChipTag}' 並載入數據？";
                            var result = CustomMessageBox.Show(msg, "晶片不匹配", MsgBoxButton.YesNo, MsgBoxImage.Question);

                            if (result == MsgBoxResult.Yes)
                            {
                                _logger.Information(string.Format(GlobalConstants.MSG_CONFIG_AUTO_SWITCHING, snapshot.ChipName));

                                // 執行全域切換 (包含 UI 導航)
                                bool switchSuccess = false;
                                if (MainViewModel != null)
                                {
                                    switchSuccess = await MainViewModel.GlobalSelectChipAsync(snapshot.ChipTag);
                                }

                                if (switchSuccess)
                                {
                                    // 等待一小段時間讓 UI 樹建立
                                    await WaitForLoadAsync();
                                }
                                else
                                {
                                    CustomMessageBox.Show($"無法自動切換至晶片：{snapshot.ChipTag}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                                    return;
                                }
                            }
                            else
                            {
                                // 使用者選擇不切換，終止載入
                                return;
                            }
                        }
                    }

                    // 1. 套用暫存器數值
                    ApplySnapshotData(snapshot);

                    // 2. 執行晶片專屬後置處理與擴展屬性套用
                    if (MainViewModel?.CurrentFamilyViewModel?.CurrentChip is IChipSnapshotExtender extender)
                    {
                        // 先執行非同步後置任務 (建立動態列表、執行計算等)
                        _logger.Information("[Snapshot] 正在執行晶片專屬後置載入任務...");
                        await extender.OnPostLoadActionAsync();

                        var definitions = extender.GetExtendedAttributeDefinitions();
                        var actualAttrs = snapshot.ExtendedAttributes ?? new Dictionary<string, object?>();

                        // 檢查缺失項
                        if (definitions != null && definitions.Any())
                        {
                            var missingList = new List<string>();
                            foreach (var def in definitions)
                            {
                                if (!actualAttrs.ContainsKey(def.Key) || actualAttrs[def.Key] == null)
                                {
                                    missingList.Add(def.Value);
                                }
                            }

                            if (missingList.Any())
                            {
                                string fields = string.Join("、", missingList);
                                _logger.Warning($"[Snapshot] 載入時偵測到擴展屬性缺失: {fields}");
                                CustomMessageBox.Show($"提醒：載入的配置檔案中缺失以下擴展屬性：\n- {fields}", "載入提示", MsgBoxButton.OK, MsgBoxImage.Information);
                            }
                        }

                        // 套用擴展屬性 (例如設定 ComboBox 的 SelectedIndex)
                        if (actualAttrs.Any())
                        {
                            var attrInfo = string.Join(", ", actualAttrs.Select(kv => $"{kv.Key}={kv.Value}"));
                            _logger.Information($"[Snapshot] 正在套用擴展屬性 ({actualAttrs.Count} 項): {attrInfo}");
                            extender.ApplyExtendedAttributes(actualAttrs);
                        }
                    }

                    // 3. 更新 CRC：載入配置後，基準 CRC (FILE) 也應同步更新為載入的數值
                    UpdateFileCrc();
                    UpdateChipCrc();

                    // CRC 驗證：直接從更新後的 FileCrc 提取計算結果進行比對
                    string currentCrcHex = FileCrc.Replace("FILE: 0x", "");
                    uint currentCrc = uint.Parse(currentCrcHex, System.Globalization.NumberStyles.HexNumber);

                    if (snapshot.RegisterCrc != 0 && currentCrc != snapshot.RegisterCrc)
                    {
                        _logger.Warning($"[Snapshot] 檔案 CRC (0x{snapshot.RegisterCrc:X4}) 與實際載入數據重算結果 (0x{currentCrc:X4}) 不符。");
                    }

                    _logger.Information($"配置載入成功，CRC 校驗通過 (0x{currentCrc:X4})。");
                }
                finally
                {
                    IsBatchOperating = false;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"載入配置失敗：{ex.Message}");
            CustomMessageBox.Show($"載入失敗：{ex.Message}", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
        }
    }

    /// <summary>
    /// 判斷 CSV 轉換時是否應該加密
    /// </summary>
    /// <param name="chipTag">晶片標記</param>
    /// <returns>是否加密</returns>
    private bool DetermineEncryptionForCsvConversion(string chipTag)
    {
        // 判斷是否為 GXXXX 晶片（以 'G' 開頭）
        bool isGxxxxChip = chipTag.StartsWith("G", StringComparison.OrdinalIgnoreCase);

        if (isGxxxxChip)
        {
            // GXXXX 晶片：永遠存為純文字 JSON
            _logger.Information($"[CSV 轉換] 偵測到 GXXXX 晶片 ({chipTag})，將儲存為純文字 JSON");
            return false;
        }

        // MXXXX 晶片：根據模式決定
        var currentMode = _operationModeService.CurrentMode;

        if (currentMode == OperationMode.UserMode)
        {
            // User mode：強制加密
            _logger.Information($"[CSV 轉換] User Mode 下，將強制加密儲存");
            return true;
        }
        else
        {
            // BackDoor/Engineer mode：詢問用戶
            var encryptChoice = CustomMessageBox.Show(
                "請選擇轉換後的檔案格式：\n\n【是】：加密 JSON (.enc)\n【否】：純文字 JSON (.json)",
                "選擇存檔格式",
                MsgBoxButton.YesNo,
                MsgBoxImage.Question);

            bool encrypt = (encryptChoice == MsgBoxResult.Yes);
            _logger.Information($"[CSV 轉換] 使用者選擇: {(encrypt ? "加密" : "純文字")}");
            return encrypt;
        }
    }

    /// <summary>
    /// 生成轉換後的檔名（基於重新計算的 CRC）
    /// </summary>
    /// <param name="snapshot">快照模型（包含暫存器數值）</param>
    /// <param name="isEncrypted">是否加密</param>
    /// <returns>建議的檔名</returns>
    private string GenerateConvertedFileName(ChipSnapshotModel snapshot, bool isEncrypted)
    {
        try
        {
            // 重新計算 CRC（基於實際暫存器數值）
            string crcHex = _chipSnapshotService.CalculateStandardCrc(snapshot.Registers);

            // 決定前綴（根據操作模式）
            string chipTag = snapshot.ChipTag;
            string prefix;
            if (_operationModeService.CurrentMode == OperationMode.UserMode)
            {
                // UserMode: 移除末尾兩個大寫字母（如 M8322CA -> M8322）
                prefix = GetBaseChipName(chipTag);
            }
            else
            {
                // Engineering/Backdoor Mode: 使用完整晶片 Tag
                prefix = chipTag;
            }

            // 生成時間戳記
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

            // 組合檔名
            string extension = isEncrypted ? ".enc" : ".json";
            return $"{prefix}_{crcHex}_{timestamp}{extension}";
        }
        catch (Exception ex)
        {
            _logger.Warning($"[CSV 轉換] 生成檔名失敗: {ex.Message}，使用預設檔名");
            return isEncrypted ? "converted.enc" : "converted.json";
        }
    }

    /// <summary>
    /// 擷取不含版本後綴的主型號（例如 M8322CA -> M8322）
    /// </summary>
    private string GetBaseChipName(string chipName)
    {
        if (string.IsNullOrEmpty(chipName)) return string.Empty;

        // 規則：若末尾是兩個大寫字母（AA, BA, CA, etc.）則移除
        if (chipName.Length > 2)
        {
            string suffix = chipName.Substring(chipName.Length - 2);
            if (suffix.All(c => char.IsUpper(c) && char.IsLetter(c)))
            {
                return chipName.Substring(0, chipName.Length - 2);
            }
        }
        return chipName;
    }

    #endregion

    /// <summary>
    /// 檢查是否為 Backdoor 周邊
    /// </summary>
    private bool IsBackdoorPeripheral(RegisterItemViewModel item)
    {
        return item.Type == RegisterItemViewModel.ItemType.Peripheral &&
               item.Peripheral?.Tag?.Contains("backdoor", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// 過濾暫存器（依搜尋文字和操作模式）
    /// </summary>
    private void FilterRegisters()
    {
        bool isUserMode = _operationModeService.CurrentMode == OperationMode.UserMode;
        bool isSearching = !string.IsNullOrWhiteSpace(SearchText);

        foreach (var item in RegisterTree)
        {
            // 如果是 UserMode 且是 backdoor 周邊，強制隱藏
            if (isUserMode && IsBackdoorPeripheral(item))
            {
                SetVisibility(item, false);
                continue;
            }

            if (isSearching)
            {
                // 過濾搜尋
                FilterItem(item, SearchText);
            }
            else
            {
                // 顯示全部（除了被強制隱藏的）
                SetVisibility(item, true);
            }
        }
    }

    /// <summary>
    /// 遞迴過濾項目
    /// </summary>
    private bool FilterItem(RegisterItemViewModel item, string searchText)
    {
        // 1. 檢查當前項目本身是否匹配
        bool selfMatches =
            item.DisplayName.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
            item.AddressInfo.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
            (item.Description != null && item.Description.Contains(searchText, StringComparison.OrdinalIgnoreCase)) ||
            (item.Type == RegisterItemViewModel.ItemType.Peripheral && item.Peripheral?.Tag != null && item.Peripheral.Tag.Contains(searchText, StringComparison.OrdinalIgnoreCase)) ||
            (item.Type == RegisterItemViewModel.ItemType.Register && item.Register?.Tag != null && item.Register.Tag.Contains(searchText, StringComparison.OrdinalIgnoreCase)) ||
            (item.Field?.Tag != null && item.Field.Tag.Contains(searchText, StringComparison.OrdinalIgnoreCase));

        // 2. 遞迴檢查子項目，並收集是否有任何子項目匹配
        bool anyChildMatches = false;
        foreach (var child in item.Children)
        {
            if (FilterItem(child, searchText))
            {
                anyChildMatches = true;
            }
        }

        // 3. 決定當前項目的可見性：
        // - 如果自己匹配，則可見
        // - 如果任何子項目匹配，則自己也必須可見（以顯示匹配的子項）
        bool isVisible = selfMatches || anyChildMatches;
        item.IsVisible = isVisible;

        // 如果是因為子項目匹配而顯示，自動展開以顯示結果
        if (anyChildMatches && !string.IsNullOrWhiteSpace(searchText))
        {
            item.IsExpanded = true;
        }

        return isVisible;
    }

    /// <summary>
    /// 設定項目及其子項目的可見性
    /// </summary>
    private void SetVisibility(RegisterItemViewModel item, bool isVisible)
    {
        item.IsVisible = isVisible;
        foreach (var child in item.Children)
        {
            SetVisibility(child, isVisible);
        }
    }

    /// <summary>
    /// 中斷當前正在執行的讀取或寫入操作
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void CancelOperation()
    {
        if (_operationCts != null && !_operationCts.IsCancellationRequested)
        {
            _logger.Information("使用者要求中斷當前硬體操作...");
            _operationCts.Cancel();
            StatusMessage = "正在中斷中...";
        }
    }

    /// <summary>
    /// 讀取所有暫存器（非同步版本，支援中斷）
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsConnected))]
    private async Task ReadAll()
    {
        if (_hardwareService == null || IsBusy)
            return;

        IsBatchOperating = true;
        _operationCts = new System.Threading.CancellationTokenSource();
        IsReadingAll = true;
        OpProgress = 0;

        ProgressWindow? progressWindow = null;

        try
        {
            // 決定要讀取的周邊範圍
            var currentPeripheral = GetCurrentPeripheralNode();
            IEnumerable<RegisterItemViewModel> peripheralsToProcess;
            string progressTitle;

            if (currentPeripheral != null)
            {
                peripheralsToProcess = new List<RegisterItemViewModel> { currentPeripheral };
                progressTitle = $"正在讀取 {currentPeripheral.DisplayName}...";
            }
            else
            {
                // 讀取所有「可見」的周邊
                peripheralsToProcess = RegisterTree.Where(p => p.IsVisible).ToList();
                progressTitle = "正在讀取所有暫存器...";
            }

            // 建立進度視窗
            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
            progressWindow.Owner = System.Windows.Application.Current.MainWindow;
            progressWindow.ViewModel.SetRollingMode(progressTitle);
            progressWindow.Show();

            StatusMessage = progressTitle;
            _logger.Information($"開始非同步讀取暫存器，目標: {(currentPeripheral != null ? currentPeripheral.DisplayName : "所有可見周邊")}");

            // 暫時抑制所有 Peripheral 的 CRC 更新
            foreach (var pNode in RegisterTree)
            {
                if (pNode.Peripheral != null) pNode.Peripheral.IsSuppressingCrcUpdate = true;
            }

            string addressFormat = GetHexFormat(SelectedChip?.AddressSize ?? 8);
            string valueFormat = GetHexFormat(SelectedChip?.ValueSize ?? 8);

            int readCount = 0;
            int totalRegisters = 0;
            int mismatchCount = 0;

            foreach (var peripheralItem in peripheralsToProcess)
            {
                if (peripheralItem.Peripheral != null)
                    totalRegisters += peripheralItem.Children.Count;
            }

            foreach (var peripheralItem in peripheralsToProcess)
            {
                _operationCts.Token.ThrowIfCancellationRequested();

                if (peripheralItem.Peripheral == null) continue;
                UpdateI2cDeviceAddressForPeripheral(peripheralItem.Peripheral);

                uint baseAddress = peripheralItem.Peripheral.BaseAddress;
                var registerList = peripheralItem.Children
                    .Where(r => r.Register != null)
                    .OrderBy(r => r.Register!.AddressOffset)
                    .ToList();

                // 批次分組邏輯
                var groups = new List<List<RegisterItemViewModel>>();
                List<RegisterItemViewModel> currentGroup = new();

                foreach (var regItem in registerList)
                {
                    if (currentGroup.Count == 0) currentGroup.Add(regItem);
                    else
                    {
                        uint lastOffset = currentGroup[^1].Register!.AddressOffset;
                        if (regItem.Register!.AddressOffset == lastOffset + 1) currentGroup.Add(regItem);
                        else { groups.Add(currentGroup); currentGroup = new List<RegisterItemViewModel> { regItem }; }
                    }
                }
                if (currentGroup.Count > 0) groups.Add(currentGroup);

                foreach (var group in groups)
                {
                    _operationCts.Token.ThrowIfCancellationRequested();

                    if (group.Count >= 2)
                    {
                        uint startAddress = baseAddress + group[0].Register!.AddressOffset;
                        uint[] values = await _hardwareService.ReadMultipleRegistersAsync(startAddress, group.Count, _operationCts.Token);

                        for (int i = 0; i < group.Count; i++)
                        {
                            var reg = group[i].Register!;
                            uint oldValue = reg.Value;
                            reg.SetValueFromHardware(values[i]);
                            if (oldValue != values[i]) mismatchCount++;

                            // I2C protocol: log each register in batch read
                            if (_currentProtocol == ProtocolType.I2C)
                            {
                                uint address = baseAddress + reg.AddressOffset;
                                _logger.Information($"[I2C Read] 0x{address:X4} = 0x{values[i]:X2}");
                            }
                        }
                        readCount += group.Count;
                    }
                    else
                    {
                        var reg = group[0].Register!;
                        uint address = baseAddress + reg.AddressOffset;
                        uint oldValue = reg.Value;
                        uint value = await _hardwareService.ReadRegisterAsync(address, _operationCts.Token);
                        reg.SetValueFromHardware(value);
                        if (oldValue != value) mismatchCount++;
                        readCount++;

                        // I2C protocol: log individual register read
                        if (_currentProtocol == ProtocolType.I2C)
                        {
                            _logger.Information($"[I2C Read] 0x{address:X4} = 0x{value:X2}");
                        }
                    }

                    OpProgress = (double)readCount * 100 / totalRegisters;
                    progressWindow.ViewModel.UpdateMessage($"正在讀取... {readCount}/{totalRegisters}");
                    StatusMessage = $"正在讀取... {readCount}/{totalRegisters} ({(int)OpProgress}%)";
                }
            }

            // 恢復並執行一次性更新
            foreach (var pNode in RegisterTree)
            {
                if (pNode.Peripheral != null)
                {
                    pNode.Peripheral.IsSuppressingCrcUpdate = false;
                    pNode.Peripheral.UpdateCrc();
                }
            }
            UpdateChipCrc();

            string resultMsg = $"已讀取 {readCount} 個暫存器 (發現 {mismatchCount} 個不匹配)";
            StatusMessage = resultMsg;
            _logger.Notice(resultMsg);
            progressWindow.ViewModel.UpdateMessage("讀取完成");
            await Task.Delay(500);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "操作已由使用者取消";
            _logger.Warning("暫存器讀取操作已中斷");
        }
        catch (Exception ex)
        {
            StatusMessage = $"讀取失敗: {ex.Message}";
            _logger.Exception("讀取暫存器失敗", ex);
        }
        finally
        {
            progressWindow?.Close();
            IsReadingAll = false;
            IsBatchOperating = false;
            _operationCts?.Dispose();
            _operationCts = null;
        }
    }

    /// <summary>
    /// 寫入所有暫存器（非同步版本，支援中斷，遵循分頁與延遲規範）
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
    private async Task WriteAll()
    {
        await PerformBatchWriteAsync("全部寫入", false);
    }

    /// <summary>重置值 (Hex 字串)</summary>
    [ObservableProperty]
    private string _resetValueHex = "0";

    /// <summary>
    /// 重置所有可見暫存器為指定值並同步至硬體 (未連線時僅更新本地數值)
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanResetRegisters))]
    private async Task ResetVisibleRegisters()
    {
        await PerformBatchWriteAsync("批次重置", true);
    }

    /// <summary>
    /// 將所有暫存器的當前值設為參考基準 (清除紅字)
    /// </summary>
    public void SyncAllReferences()
    {
        foreach (var p in RegisterTree)
            foreach (var r in p.Children) r.SaveCurrentValueAsReference();
    }

    /// <summary>
    /// 核心批次寫入引擎：整合分頁邏輯、指令延遲與進度顯示
    /// </summary>
    /// <param name="operationName">操作名稱</param>
    /// <param name="isResetMode">是否為重置模式</param>
    private async Task PerformBatchWriteAsync(string operationName, bool isResetMode)
    {
        if (IsBusy || SelectedChip == null) return;

        // 記錄執行前的連動狀態
        _logger.Information($"[Batch] 開始執行 {operationName}，目前欄位連動狀態: {(IsLinkageEnabled ? "開啟" : "關閉")}");

        bool writeToHardware = IsConnected && _hardwareService != null;

        if (!writeToHardware && !isResetMode)
        {
            StatusMessage = "硬體未連線，無法執行全部寫入";
            return;
        }

        _operationCts = new System.Threading.CancellationTokenSource();

        IsWritingAll = true;

        OpProgress = 0;



        ProgressWindow? progressWindow = null;



        try

        {

            IEnumerable<RegisterItemViewModel> peripheralsToProcess;
            var currentPeripheral = GetCurrentPeripheralNode();

            if (currentPeripheral != null)
                peripheralsToProcess = new List<RegisterItemViewModel> { currentPeripheral };
            else
                peripheralsToProcess = RegisterTree.Where(p => p.IsVisible).ToList();

            string progressTitle = isResetMode ? "正在執行批次重置..." : "正在執行全部寫入...";
            if (!writeToHardware) progressTitle += " (僅本地)";

            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
            progressWindow.Owner = System.Windows.Application.Current.MainWindow;
            progressWindow.ViewModel.SetRollingMode(progressTitle);
            progressWindow.Show();

            StatusMessage = progressTitle;
            _logger.Information($"[Batch] 開始 {operationName}, 硬體寫入: {writeToHardware}");

            // 1. 數據預處理
            uint resetValue = 0;
            if (isResetMode) { try { resetValue = Convert.ToUInt32(ResetValueHex.Trim().Replace("0x", ""), 16); } catch { } }

            var peripheralsList = peripheralsToProcess.ToList();
            int totalRegisters = 0;
            foreach (var p in peripheralsList)
            {
                if (p.Peripheral != null)
                {
                    var regs = p.Children.Where(r => r.Register != null && !r.Register.IsReadOnly).ToList();
                    totalRegisters += regs.Count;
                    if (isResetMode) foreach (var r in regs) r.Register!.Value = resetValue;
                }
            }

            if (totalRegisters == 0) { StatusMessage = "沒有可操作的暫存器"; return; }

            if (!writeToHardware)
            {
                foreach (var p in peripheralsList) foreach (var r in p.Children) r.SaveCurrentValueAsReference();
                StatusMessage = $"{operationName}完成 (僅本地數值)";
                return;
            }

            // 2. 寫入階段
            int processedCount = 0;
            int bytesInCurrentPage = 0;
            int pageSize = _currentProtocol == ProtocolType.I2C ? I2cBytesPerPage : UartBytesPerPage;
            int writeDelay = _currentProtocol == ProtocolType.I2C ? I2cWriteDelay : UartWriteDelay;

            foreach (var pItem in peripheralsList)
            {
                if (pItem.Peripheral == null) continue;
                UpdateI2cDeviceAddressForPeripheral(pItem.Peripheral);

                var writableRegs = pItem.Children.Where(r => r.Register != null && !r.Register.IsReadOnly)
                                    .OrderBy(r => r.Register!.AddressOffset).ToList();

                int i = 0;
                while (i < writableRegs.Count)
                {
                    _operationCts.Token.ThrowIfCancellationRequested();
                    var batch = new List<RegisterItemViewModel> { writableRegs[i] };
                    int currentBatchBytes = (int)(writableRegs[i].Register!.Size / 8);

                    while (i + 1 < writableRegs.Count &&
                           writableRegs[i + 1].Register!.AddressOffset == writableRegs[i].Register!.AddressOffset + 1 &&
                           (bytesInCurrentPage + currentBatchBytes + (int)(writableRegs[i + 1].Register!.Size / 8)) <= pageSize)
                    {
                        i++; batch.Add(writableRegs[i]);
                        currentBatchBytes += (int)(writableRegs[i].Register!.Size / 8);
                    }

                    uint startAddr = pItem.Peripheral.BaseAddress + batch[0].Register!.AddressOffset;
                    uint[] values = batch.Select(r => r.Register!.Value).ToArray();

                    if (batch.Count == 1)
                    {
                        await _hardwareService!.WriteRegisterAsync(startAddr, values[0], _operationCts.Token);

                        // I2C protocol: log individual register write
                        if (_currentProtocol == ProtocolType.I2C)
                        {
                            _logger.Information($"[I2C Write] 0x{startAddr:X4} = 0x{values[0]:X2}");
                        }
                    }
                    else
                    {
                        await _hardwareService!.WriteMultipleRegistersAsync(startAddr, values, _operationCts.Token);

                        // I2C protocol: log each register in batch write
                        if (_currentProtocol == ProtocolType.I2C)
                        {
                            for (int j = 0; j < batch.Count; j++)
                            {
                                uint address = pItem.Peripheral.BaseAddress + batch[j].Register!.AddressOffset;
                                _logger.Information($"[I2C Write] 0x{address:X4} = 0x{values[j]:X2}");
                            }
                        }
                    }

                    foreach (var node in batch) node.SaveCurrentValueAsReference();

                    processedCount += batch.Count;
                    bytesInCurrentPage += currentBatchBytes;

                    if (bytesInCurrentPage >= pageSize) { await Task.Delay(writeDelay, _operationCts.Token); bytesInCurrentPage = 0; }
                    else await Task.Delay(5, _operationCts.Token);

                    OpProgress = (double)processedCount * 50 / totalRegisters;
                    progressWindow.ViewModel.UpdateMessage($"寫入中... {processedCount}/{totalRegisters}");
                    i++;
                }
            }

            // 3. 驗證階段
            if (AutoVerify && !_operationCts.Token.IsCancellationRequested)
            {
                int verifiedCount = 0;
                foreach (var pItem in peripheralsList)
                {
                    if (pItem.Peripheral == null) continue;
                    UpdateI2cDeviceAddressForPeripheral(pItem.Peripheral);

                    var regsToVerify = pItem.Children.Where(r => r.Register != null && !r.Register.IsReadOnly)
                                        .OrderBy(r => r.Register!.AddressOffset).ToList();

                    int i = 0;
                    while (i < regsToVerify.Count)
                    {
                        _operationCts.Token.ThrowIfCancellationRequested();
                        var batch = new List<RegisterItemViewModel> { regsToVerify[i] };
                        while (i + 1 < regsToVerify.Count && regsToVerify[i + 1].Register!.AddressOffset == regsToVerify[i].Register!.AddressOffset + 1 && batch.Count < 8)
                        {
                            i++; batch.Add(regsToVerify[i]);
                        }

                        uint startAddr = pItem.Peripheral.BaseAddress + batch[0].Register!.AddressOffset;
                        try
                        {
                            if (batch.Count == 1)
                            {
                                uint readback = await _hardwareService!.ReadRegisterAsync(startAddr, _operationCts.Token);
                                if (readback != batch[0].Register!.Value)
                                {
                                    // SetValueFromHardware 會自動觸發 CheckValueChange()，將 ValueColor 設為紅色
                                    batch[0].Register!.SetValueFromHardware(readback);
                                }
                            }
                            else
                            {
                                uint[] readbacks = await _hardwareService!.ReadMultipleRegistersAsync(startAddr, batch.Count, _operationCts.Token);
                                for (int j = 0; j < batch.Count; j++)
                                {
                                    if (readbacks[j] != batch[j].Register!.Value)
                                    {
                                        // SetValueFromHardware 會自動觸發 CheckValueChange()，將 ValueColor 設為紅色
                                        batch[j].Register!.SetValueFromHardware(readbacks[j]);
                                    }
                                }
                            }

                        }
                        catch { }

                        verifiedCount += batch.Count;
                        OpProgress = 50 + ((double)verifiedCount * 50 / totalRegisters);
                        progressWindow.ViewModel.UpdateMessage($"驗證中... {verifiedCount}/{totalRegisters}");
                        i++; await Task.Delay(5, _operationCts.Token);
                    }
                }
            }

            StatusMessage = $"{operationName}硬體操作完成，正在執行最終同步...";
            progressWindow.ViewModel.UpdateMessage("完成");
            await Task.Delay(300);
        }
        catch (Exception ex)
        {
            StatusMessage = $"{operationName}發生錯誤: {ex.Message}";
            _logger.Error(StatusMessage);
        }
        finally
        {
            if (progressWindow != null) { progressWindow.Close(); progressWindow = null; }
            IsWritingAll = false;
            _operationCts?.Dispose(); _operationCts = null;
        }

        // 記錄執行後的連動狀態
        _logger.Information($"[Batch] {operationName} 硬體操作結束，目前欄位連動狀態: {(IsLinkageEnabled ? "開啟" : "關閉")}");

        // 4. 延遲彈窗通知：確保連動刷新完全結束後再掃描

        _ = System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            // 掃描全樹找出最終不匹配的數量（透過 IsValueChanged 判斷）
            var allRegs = RegisterTree.SelectMany(p => p.Children).Where(r => r.Type == RegisterItemViewModel.ItemType.Register).ToList();
            var mismatchedRegs = allRegs.Where(r => r.IsValueChanged).ToList();
            int totalMismatches = mismatchedRegs.Count;

            _logger.Information($"[Batch] 全部流程結束。UI 呈現失敗項總數: {totalMismatches}");

            // 列出所有不匹配項目的詳細資訊
            if (totalMismatches > 0)
            {
                _logger.Warning("=== 不匹配項目列表 ===");
                foreach (var reg in mismatchedRegs)
                {
                    // 取得周邊名稱和位址
                    var peripheral = RegisterTree.FirstOrDefault(p => p.Children.Contains(reg));
                    string peripheralName = peripheral?.DisplayName ?? "Unknown";

                    if (reg.Register == null) continue;

                    // 根據隱私設定決定是否顯示位址和數值
                    if (ShouldHideRegisterDetails())
                    {
                        _logger.Warning($"  [{peripheralName}] {reg.Register.Name}");
                    }
                    else
                    {
                        uint address = reg.Register.AddressOffset + (peripheral?.Peripheral?.BaseAddress ?? 0);
                        string addressStr = address.ToString($"X{SelectedChip?.AddressSize / 4 ?? 2}");
                        string resetVal = reg.Register.ResetValue.ToString($"X{SelectedChip?.ValueSize / 4 ?? 2}");
                        string currentVal = reg.Register.Value.ToString($"X{SelectedChip?.ValueSize / 4 ?? 2}");
                        _logger.Warning($"  [{peripheralName}] {reg.Register.Name} @ 0x{addressStr}: 預設=0x{resetVal}, 當前=0x{currentVal}");
                    }
                }
                _logger.Warning("=== 不匹配項目列表結束 ===");
            }

            string summary = (totalMismatches > 0)
                ? $"操作完成，但發現 {totalMismatches} 個項目不匹配！\n\n不匹配項已標記為紅色（包含驗證失敗或連動變更）。"
                : "操作完成，所有暫存器驗證通過且與連動邏輯同步。";

            // 更新最終狀態列 (這一步在 UI 執行緒執行)
            StatusMessage = (totalMismatches > 0)
                ? $"{operationName}完成：發現 {totalMismatches} 個項目不匹配"
                : $"{operationName}完成：驗證通過";

            CustomMessageBox.Show(summary, $"{operationName} 結果", MsgBoxButton.OK, (totalMismatches > 0 ? MsgBoxImage.Warning : MsgBoxImage.Information));
        }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private bool CanResetRegisters() => SelectedChip != null && !IsBusy;

    /// <summary>
    /// 重置所有暫存器的顏色（設為黑色）
    /// </summary>
    [RelayCommand]
    private void ResetColor()
    {
        foreach (var peripheralItem in RegisterTree)
        {
            if (peripheralItem.Peripheral == null) continue;

            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Register != null)
                {
                    // 呼叫 RegisterItemViewModel 的 SaveCurrentValueAsReference 方法
                    // 這會重置 _previousValue 為當前值，並將顏色設為黑色
                    registerItem.SaveCurrentValueAsReference();
                }
            }
        }
        StatusMessage = "已重置所有暫存器顏色";
        _logger.Information("使用者手動重置所有暫存器顏色");
    }

    /// <summary>
    /// 設定全域數值顯示格式指令
    /// </summary>
    /// <param name="formatIndex">格式索引 (0:Binary, 1:Hex, 2:Decimal)</param>
    [RelayCommand]
    private void SetGlobalFormat(string formatIndex)
    {
        if (int.TryParse(formatIndex, out int index))
        {
            GlobalFormat = (NumericFormat)index;
            _logger.Information($"全域顯示格式已變更為: {GlobalFormat}");
        }
    }

    /// <summary>
    /// 判斷硬體命令是否可執行
    /// </summary>
    private bool CanExecuteHardwareCommands() => IsConnected && SelectedChip != null;

    /// <summary>
    /// 讀取單一暫存器並比較值（用於 [R] 按鈕）
    /// </summary>
    public async Task ReadSingleRegister(RegisterItemViewModel registerItem, System.Threading.CancellationToken token = default)
    {
        if (_hardwareService == null || registerItem.Register == null)
            return;

        try
        {
            // 找到對應的 Peripheral
            PeripheralModel? peripheral = FindPeripheralForRegister(registerItem);
            if (peripheral == null)
            {
                _logger.Warning($"無法找到暫存器 {registerItem.Register.Name} 的 Peripheral");
                return;
            }

            // 更新 I2C 設備地址（如果是 I2C 協議）
            UpdateI2cDeviceAddressForPeripheral(peripheral);

            uint address = peripheral.BaseAddress + registerItem.Register.AddressOffset;

            // 取得顯示格式
            string addressFormat = GetHexFormat(SelectedChip?.AddressSize ?? 8);
            string valueFormat = GetHexFormat(SelectedChip?.ValueSize ?? 8);

            // 讀取硬體值
            uint hardwareValue = await _hardwareService.ReadRegisterAsync(address, token);

            // MXXXX 晶片在 User Mode 下隱藏位址和數值
            if (ShouldHideRegisterDetails())
            {
                _logger.Information($"[R] 讀取暫存器 {registerItem.Register.Name}");
            }
            else
            {
                _logger.Information($"[R] 讀取 0x{address.ToString(addressFormat)} = 0x{hardwareValue.ToString(valueFormat)}");
            }

            // 儲存當前 GUI 值作為參考值
            registerItem.SaveCurrentValueAsReference();

            // 更新 GUI 值（使用 SetValueFromHardware 避免觸發 AutoWrite）
            registerItem.Register.SetValueFromHardware(hardwareValue);

            // 檢查值是否變更並標記
            registerItem.CheckValueChange();

            if (registerItem.IsValueChanged)
            {
                _logger.Notice($"[R] 暫存器 {registerItem.Register.Name} 值已變更（GUI 值與硬體值不同）");
            }
        }
        catch (OperationCanceledException)
        {
            _logger.Debug($"[R] 讀取暫存器 {registerItem.Register.Name} 已取消");
        }
        catch (Exception ex)
        {
            _logger.Exception($"讀取暫存器失敗: {registerItem.Register.Name}", ex);
            StatusMessage = $"讀取失敗: {ex.Message}";
        }
    }

    /// <summary>
    /// 寫入單一暫存器（用於 [W] 按鈕，強制寫入不檢查 AutoWrite）
    /// </summary>
    public async Task WriteSingleRegister(RegisterItemViewModel registerItem, System.Threading.CancellationToken token = default)
    {
        if (_hardwareService == null || registerItem.Register == null)
            return;

        // 檢查是否為唯讀暫存器
        if (registerItem.Register.IsReadOnly && !AllowEditReadOnly)
        {
            _logger.Warning($"[W] 無法寫入唯讀暫存器: {registerItem.Register.Name}");
            StatusMessage = $"無法寫入唯讀暫存器: {registerItem.Register.Name}";
            return;
        }

        try
        {
            // 找到對應的 Peripheral
            PeripheralModel? peripheral = FindPeripheralForRegister(registerItem);
            if (peripheral == null)
            {
                _logger.Warning($"無法找到暫存器 {registerItem.Register.Name} 的 Peripheral");
                return;
            }

            // 更新 I2C 設備地址（如果是 I2C 協議）
            UpdateI2cDeviceAddressForPeripheral(peripheral);

            uint address = peripheral.BaseAddress + registerItem.Register.AddressOffset;
            uint value = registerItem.Register.Value;

            // 取得顯示格式
            string addressFormat = GetHexFormat(SelectedChip?.AddressSize ?? 8);
            string valueFormat = GetHexFormat(SelectedChip?.ValueSize ?? 8);

            // 強制寫入（不檢查 AutoWrite）
            // MXXXX 晶片在 User Mode 下隱藏位址和數值
            if (ShouldHideRegisterDetails())
            {
                _logger.Information($"[W] 寫入暫存器 {registerItem.Register.Name}");
            }
            else
            {
                _logger.Information($"[W] 寫入 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
            }
            await _hardwareService.WriteRegisterAsync(address, value, token);

            // 儲存當前值作為參考值（寫入成功後，不應標記為變更）
            registerItem.SaveCurrentValueAsReference();

            // 如果啟用 AutoVerify，寫入後讀取驗證 (排除 Backdoor 周邊)
            bool isBackdoor = peripheral.Tag.Contains("backdoor", StringComparison.OrdinalIgnoreCase);
            if (AutoVerify && !isBackdoor)
            {
                await Task.Delay(10, token); // 短暫延遲讓硬體穩定
                await ReadSingleRegister(registerItem, token);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.Debug($"[W] 寫入暫存器 {registerItem.Register.Name} 已取消");
        }
        catch (Exception ex)
        {
            _logger.Exception($"寫入暫存器失敗: {registerItem.Register.Name}", ex);
            StatusMessage = $"寫入失敗: {ex.Message}";
        }
    }

    /// <summary>
    /// 找到 RegisterItemViewModel 對應的 Peripheral
    /// </summary>
    private PeripheralModel? FindPeripheralForRegister(RegisterItemViewModel registerItem)
    {
        foreach (var peripheralItem in RegisterTree)
        {
            if (peripheralItem.Peripheral != null)
            {
                foreach (var regItem in peripheralItem.Children)
                {
                    if (regItem == registerItem)
                    {
                        return peripheralItem.Peripheral;
                    }
                }
            }
        }
        return null;
    }

    /// <summary>
    /// 取得目前選中項目所屬的 Peripheral 節點
    /// </summary>
    private RegisterItemViewModel? GetCurrentPeripheralNode()
    {
        var current = SelectedTreeItem;
        while (current != null)
        {
            if (current.Type == RegisterItemViewModel.ItemType.Peripheral)
                return current;
            current = current.Parent;
        }
        return null;
    }

    /// <summary>
    /// 取得周邊的有效 I2C 設備地址
    /// </summary>
    /// <param name="peripheral">周邊模組（可為 null）</param>
    /// <returns>I2C 設備地址（8-bit 格式）</returns>
    /// <remarks>
    /// 優先順序：
    /// 1. 如果 peripheral 有定義 I2cDeviceAddress，使用該值
    /// 2. 否則使用 i2cconfig.json 中的 deviceAddress 設定
    /// </remarks>
    private byte GetEffectiveI2cDeviceAddress(PeripheralModel? peripheral)
    {
        return peripheral?.I2cDeviceAddress ?? I2cDeviceAddress;
    }

    /// <summary>
    /// 取得 "General" 標籤的周邊作為預設周邊
    /// </summary>
    /// <returns>General 周邊，若不存在則返回 null</returns>
    private PeripheralModel? GetDefaultPeripheral()
    {
        foreach (var peripheralItem in RegisterTree)
        {
            if (peripheralItem.Peripheral != null &&
                string.Equals(peripheralItem.Peripheral.Tag, "General", StringComparison.OrdinalIgnoreCase))
            {
                return peripheralItem.Peripheral;
            }
        }
        return RegisterTree.FirstOrDefault()?.Peripheral;
    }

    /// <summary>
    /// 更新 I2C 設備地址（根據當前選中的周邊）
    /// </summary>
    /// <param name="peripheral">目標周邊（若為 null 則使用 General 周邊）</param>
    private void UpdateI2cDeviceAddressForPeripheral(PeripheralModel? peripheral)
    {
        if (_currentProtocol != ProtocolType.I2C)
            return;

        // 如果沒有指定周邊，使用 General 周邊
        peripheral ??= GetDefaultPeripheral();

        byte effectiveAddress = GetEffectiveI2cDeviceAddress(peripheral);

        // 更新 I2C 設備地址
        if (_hardwareService is II2cService i2cService)
        {
            // Only log if address actually changed to reduce log noise
            if (i2cService.DeviceAddress != effectiveAddress)
            {
                i2cService.DeviceAddress = effectiveAddress;
                _logger.Debug($"已更新 I2C 設備地址: 0x{effectiveAddress:X2} (周邊: {peripheral?.Name ?? "Default"})");
            }
        }
    }

    /// <summary>
    /// 找到 Field 項目所屬的周邊與暫存器資訊
    /// </summary>
    private (PeripheralModel? Peripheral, RegisterModel? Register) FindRegisterInfoForField(RegisterItemViewModel fieldItem)
    {
        foreach (var peripheralItem in RegisterTree)
        {
            if (peripheralItem.Peripheral == null) continue;

            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Register == null) continue;

                foreach (var child in registerItem.Children)
                {
                    if (child == fieldItem)
                    {
                        return (peripheralItem.Peripheral, registerItem.Register);
                    }
                }
            }
        }
        return (null, null);
    }

    /// <summary>
    /// 根據位元大小計算十六進位顯示格式
    /// </summary>
    /// <param name="sizeInBits">位元數</param>
    /// <returns>十六進位格式字串（例如 "X2", "X4", "X8"）</returns>
    private static string GetHexFormat(uint sizeInBits)
    {
        // 計算需要的十六進位位數：每 4 位元 = 1 個十六進位字元
        int hexDigits = (int)((sizeInBits + 3) / 4); // 向上取整
        return $"X{hexDigits}";
    }

    /// <summary>
    /// 儲存暫存器定義為 JSON 檔案（可選擇儲存所有 devices 或只儲存當前 chip）
    /// </summary>
    [RelayCommand]
    public void SaveToJson()
    {
        try
        {
            if (SelectedChip == null)
            {
                StatusMessage = "請先選擇晶片版本";
                return;
            }

            if (RegisterTree.Count == 0)
            {
                StatusMessage = "沒有可儲存的資料";
                return;
            }

            // 詢問使用者要儲存的範圍
            var saveChoice = CustomMessageBox.Show(
                $"請選擇儲存範圍：\n\n" +
                $"• 點擊「是」：儲存所有 devices 和 chips（完整格式）\n" +
                $"• 點擊「否」：只儲存當前晶片 '{SelectedChip.Name}'（單一晶片格式）\n\n" +
                $"建議：如果您要保留多個晶片的定義，請選擇「是」",
                "選擇儲存範圍",
                MsgBoxButton.YesNoCancel,
                MsgBoxImage.Question);

            if (saveChoice == MsgBoxResult.Cancel)
                return;

            bool saveAllDevices = (saveChoice == MsgBoxResult.Yes);

            // 選擇輸出的 JSON 檔案
            var saveFileDialog = new SaveFileDialog
            {
                Title = saveAllDevices ? "儲存所有 Devices 為 JSON" : "儲存晶片暫存器定義為 JSON",
                Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = !string.IsNullOrEmpty(_currentFilePath)
                    ? Path.GetDirectoryName(_currentFilePath)
                    : AppDomain.CurrentDomain.BaseDirectory,
                FileName = saveAllDevices
                    ? Path.GetFileNameWithoutExtension(_currentFilePath) + "_saved.json"
                    : SelectedChip.Name + ".json"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                if (saveAllDevices)
                {
                    SaveAllDevicesToJson(saveFileDialog.FileName);
                }
                else
                {
                    SaveCurrentChipToJson(saveFileDialog.FileName);
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"儲存 JSON 失敗: {ex.Message}";
            _logger.Exception("儲存 JSON 失敗", ex);
            CustomMessageBox.Show(
                $"儲存失敗：{ex.Message}",
                "錯誤",
                MsgBoxButton.OK,
                MsgBoxImage.Error);
        }
    }

    /// <summary>
    /// 儲存所有 devices 到 JSON 檔案
    /// </summary>
    private void SaveAllDevicesToJson(string filePath)
    {
        StatusMessage = "正在儲存所有 devices...";
        _logger.Information($"儲存所有 devices 至 {filePath}");

        // 讀取原始 JSON 檔案（可能是嵌入式資源）
        if (string.IsNullOrEmpty(_currentFilePath))
        {
            throw new Exception("找不到原始檔案，無法儲存所有 devices");
        }

        string originalJson = EmbeddedResourceHelper.LoadJsonFile(_currentFilePath);
        var deviceData = Newtonsoft.Json.JsonConvert.DeserializeObject<DeviceData>(originalJson);

        if (deviceData == null || deviceData.Devices == null)
        {
            throw new Exception("原始檔案格式不正確，無法解析為完整 device 格式");
        }

        // 更新當前選中的 chip 的資料
        bool chipUpdated = false;
        foreach (var device in deviceData.Devices)
        {
            foreach (var chip in device.Chips)
            {
                if (chip.Name == SelectedChip?.Name)
                {
                    // 收集目前的 peripherals 資料
                    var peripherals = new List<PeripheralModel>();
                    foreach (var item in RegisterTree)
                    {
                        if (item.Peripheral != null)
                        {
                            peripherals.Add(item.Peripheral);
                        }
                    }

                    // 更新這個 chip 的資料
                    chip.Peripherals = ConvertPeripheralsToData(peripherals);
                    chipUpdated = true;
                    break;
                }
            }
            if (chipUpdated) break;
        }

        // 序列化為 JSON
        var jsonSettings = new Newtonsoft.Json.JsonSerializerSettings
        {
            Formatting = Newtonsoft.Json.Formatting.Indented,
            ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver()
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(deviceData, jsonSettings);

        File.WriteAllText(filePath, json);

        int totalChips = deviceData.Devices.Sum(d => d.Chips.Count);
        StatusMessage = $"成功儲存所有 devices（共 {deviceData.Devices.Count} 個 devices，{totalChips} 個 chips）至 {Path.GetFileName(filePath)}";
        _logger.Notice($"所有 devices 已儲存至 {filePath}");
    }

    /// <summary>
    /// 只儲存當前 chip 到 JSON 檔案
    /// </summary>
    private void SaveCurrentChipToJson(string filePath)
    {
        StatusMessage = $"正在儲存晶片 {SelectedChip?.Name}...";
        _logger.Information($"儲存晶片 {SelectedChip?.Name} 至 {filePath}");

        // 收集目前的 peripherals 資料
        var peripherals = new List<PeripheralModel>();
        foreach (var item in RegisterTree)
        {
            if (item.Peripheral != null)
            {
                peripherals.Add(item.Peripheral);
            }
        }

        // 建立 ChipData
        var chipData = new ChipData
        {
            Name = SelectedChip?.Name ?? "Unknown",
            Protocol = SelectedChip?.Protocol ?? "",
            Address = SelectedChip?.Address ?? "",
            HardwareVersion = SelectedChip?.HardwareVersion ?? "",
            RegisterVersion = SelectedChip?.RegisterVersion ?? "0",
            Description = SelectedChip?.Description ?? ""
        };

        // 轉換 peripherals 為 PeripheralData
        chipData.Peripherals = ConvertPeripheralsToData(peripherals);

        // 序列化為 JSON
        var jsonSettings = new Newtonsoft.Json.JsonSerializerSettings
        {
            Formatting = Newtonsoft.Json.Formatting.Indented,
            ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver()
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(chipData, jsonSettings);

        File.WriteAllText(filePath, json);

        StatusMessage = $"成功儲存晶片 {SelectedChip?.Name} 至 {Path.GetFileName(filePath)}";
        _logger.Notice($"晶片定義已儲存至 {filePath}");
    }

    /// <summary>
    /// 將 PeripheralModel 列表轉換為 PeripheralData 列表
    /// </summary>
    private List<PeripheralData> ConvertPeripheralsToData(List<PeripheralModel> peripherals)
    {
        var result = new List<PeripheralData>();

        foreach (var p in peripherals)
        {
            var pData = new PeripheralData
            {
                Name = p.Name,
                Tag = p.Tag,
                Description = p.Description,
                GroupName = p.GroupName,
                BaseAddress = p.BaseAddress,
                I2cDeviceAddress = p.I2cDeviceAddress,
                Registers = new List<RegisterData>()
            };

            foreach (var r in p.Registers)
            {
                var rData = new RegisterData
                {
                    Name = r.Name,
                    Tag = r.Tag,
                    DisplayName = r.DisplayName,
                    Description = r.Description,
                    AddressOffset = r.AddressOffset,
                    // Size 由 chip 層級的 valueSize 決定，不需要在此序列化
                    Access = r.Access,
                    ResetValue = r.ResetValue,
                    Fields = new List<FieldData>()
                };

                foreach (var f in r.Fields)
                {
                    rData.Fields.Add(new FieldData
                    {
                        Name = f.Name,
                        Tag = f.Tag,
                        Description = f.Description,
                        BitOffset = f.BitOffset,
                        BitWidth = f.BitWidth
                    });
                }

                pData.Registers.Add(rData);
            }

            result.Add(pData);
        }

        return result;
    }

    /// <summary>
    /// 訂閱所有 Register 的值變更事件
    /// </summary>
    /// <summary>
    /// 訂閱週邊的 CRC 變更事件以更新全域 CRC
    /// </summary>
    private void SubscribeToRegisterChanges()
    {
        if (RegisterTree == null) return;

        foreach (var peripheralItem in RegisterTree)
        {
            if (peripheralItem.Peripheral == null)
                continue;

            // 訂閱 Peripheral 的 PropertyChanged 以更新全域 CRC
            peripheralItem.Peripheral.PropertyChanged += OnPeripheralPropertyChanged;
        }
    }

    /// <summary>
    /// 取消訂閱週邊的 CRC 變更事件
    /// </summary>
    private void UnsubscribeFromRegisterChanges()
    {
        if (RegisterTree == null) return;

        foreach (var peripheralItem in RegisterTree)
        {
            if (peripheralItem.Peripheral == null)
                continue;

            peripheralItem.Peripheral.PropertyChanged -= OnPeripheralPropertyChanged;
        }
    }

    /// <summary>
    /// 處理週邊屬性變更 (CRC)
    /// </summary>
    private void OnPeripheralPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PeripheralModel.Crc))
        {
            // 確保在 UI 執行緒執行 CRC 更新
            System.Windows.Application.Current?.Dispatcher.Invoke(UpdateChipCrc);
        }
    }

    /// <summary>
    /// 當 Register 值變更時的處理（自動寫入）
    /// </summary>
    private async void OnRegisterValueChanged(PeripheralModel peripheral, RegisterModel register)
    {
        // 檢查是否啟用自動寫入
        if (!AutoWrite || IsSuppressingAutoWrite)
            return;

        // 檢查是否已連線
        if (!IsConnected || _hardwareService == null)
        {
            _logger.Debug($"自動寫入取消: 未連線硬體");
            return;
        }

        // 關鍵修正：若硬體正在進行批次操作 (ReadAll/WriteAll)，則不觸發個別暫存器的自動寫入
        if (IsBusy)
        {
            _logger.Debug($"[AutoWrite] 跳過 {register.Name}: 硬體忙碌中");
            return;
        }

        // 檢查是否為唯讀暫存器
        if (register.IsReadOnly && !AllowEditReadOnly)
        {
            _logger.Debug($"自動寫入取消: {register.Name} 是唯讀暫存器");
            return;
        }

        // 【多視窗防重複寫入】嘗試獲取寫入鎖，若獲取失敗則表示其他視窗正在或已經寫入
        // 注意：必須在所有早期返回檢查之後才獲取鎖，避免鎖被提前釋放
        if (!register.TryAcquireWriteLock(_instanceId))
        {
            _logger.Debug($"[AutoWrite] 跳過 {register.Name}: 其他視窗正在處理此寫入");
            return;
        }

        try
        {
            // 更新 I2C 設備地址（如果是 I2C 協議）
            UpdateI2cDeviceAddressForPeripheral(peripheral);

            uint address = peripheral.BaseAddress + register.AddressOffset;
            uint value = register.Value;

            // 取得顯示格式
            string addressFormat = GetHexFormat(SelectedChip?.AddressSize ?? 8);
            string valueFormat = GetHexFormat(SelectedChip?.ValueSize ?? 8);

            // MXXXX 晶片在 User Mode 下隱藏位址和數值
            if (ShouldHideRegisterDetails())
            {
                _logger.Debug($"[AutoWrite] 寫入暫存器 {register.Name}");
            }
            else
            {
                _logger.Debug($"[AutoWrite] 寫入 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
            }
            await _hardwareService.WriteRegisterAsync(address, value);

            // 如果啟用自動驗證，寫入後讀取驗證
            if (AutoVerify)
            {
                await VerifyRegisterWrite(peripheral, register);
            }
        }
        catch (Exception ex)
        {
            _logger.Exception($"自動寫入失敗: {register.Name}", ex);
            StatusMessage = $"自動寫入失敗: {ex.Message}";
        }
        finally
        {
            // 【多視窗防重複寫入】釋放寫入鎖
            register.ReleaseWriteLock(_instanceId);
        }
    }

    /// <summary>
    /// 驗證寫入結果
    /// </summary>
    private async Task VerifyRegisterWrite(PeripheralModel peripheral, RegisterModel register)
    {
        try
        {
            if (_hardwareService == null)
                return;

            // 更新 I2C 設備地址（如果是 I2C 協議）
            UpdateI2cDeviceAddressForPeripheral(peripheral);

            uint address = peripheral.BaseAddress + register.AddressOffset;
            uint writtenValue = register.Value;

            // 取得顯示格式
            string addressFormat = GetHexFormat(SelectedChip?.AddressSize ?? 8);
            string valueFormat = GetHexFormat(SelectedChip?.ValueSize ?? 8);

            // MXXXX 晶片在 User Mode 下隱藏位址和數值
            if (ShouldHideRegisterDetails())
            {
                _logger.Information($"[AutoVerify] 讀取暫存器 {register.Name} 以驗證寫入");
            }
            else
            {
                _logger.Information($"[AutoVerify] 讀取 0x{address.ToString(addressFormat)} 以驗證寫入");
            }
            uint readbackValue = await _hardwareService.ReadRegisterAsync(address);

            if (readbackValue == writtenValue)
            {
                if (ShouldHideRegisterDetails())
                {
                    _logger.Information($"[AutoVerify] 驗證成功: {register.Name}");
                }
                else
                {
                    _logger.Information($"[AutoVerify] 驗證成功: 0x{address.ToString(addressFormat)} = 0x{readbackValue.ToString(valueFormat)}");
                }
            }
            else
            {
                if (ShouldHideRegisterDetails())
                {
                    _logger.Warning($"[AutoVerify] 驗證失敗: {register.Name}");
                }
                else
                {
                    _logger.Warning($"[AutoVerify] 驗證失敗: 寫入=0x{writtenValue.ToString(valueFormat)}, 讀回=0x{readbackValue.ToString(valueFormat)}");
                }
                StatusMessage = $"驗證失敗: {register.Name} 寫入值與讀回值不符";

                // 更新 Register 值為實際讀回的值（使用 SetValueFromHardware 避免觸發 AutoWrite）
                // 這會自動觸發 CheckValueChange()，將 ValueColor 設為紅色
                register.SetValueFromHardware(readbackValue);
            }
        }
        catch (Exception ex)
        {
            _logger.Exception($"自動驗證失敗: {register.Name}", ex);
        }
    }

    /// <summary>
    /// 檢查是否應該隱藏暫存器位址和數值的日誌（僅適用於 MXXXX 晶片在 User Mode）
    /// </summary>
    private bool ShouldHideRegisterDetails()
    {
        // 檢查是否為 MXXXX 晶片
        bool isMxxxxChip = MainViewModel?.CurrentFamilyViewModel is Families.MxxxxViewModel;

        // 檢查是否為 User Mode
        bool isUserMode = _operationModeService.CurrentMode == OperationMode.UserMode;

        // 僅在 MXXXX 晶片 + User Mode 時隱藏
        return isMxxxxChip && isUserMode;
    }

    [RelayCommand]
    private void AddToTestView(RegisterItemViewModel? item)
    {
        if (item == null)
        {
            _logger.Warning("AddToTestView: item is null.");
            return;
        }

        // 僅限暫存器或欄位 (或是 Image/Plot 類型，如果 RegisterTestViewModel 支持)
        if (item.Type != RegisterItemViewModel.ItemType.Register &&
            item.Type != RegisterItemViewModel.ItemType.Field &&
            item.Type != RegisterItemViewModel.ItemType.Image &&
            item.Type != RegisterItemViewModel.ItemType.Plot)
            return;

        // 發送訊息（MainViewModel 會接收並開啟視窗，RegisterTestViewModel 會接收並加入列表）
        _messenger.Send(new AddRegisterToTestMessage(item));

        _logger.Debug($"已發送 AddToTest 訊息: {item.DisplayName}");
        StatusMessage = $"已加入 '{item.DisplayName}' 到測試視窗";
    }

    /// <summary>
    /// 開啟程式化存取示範視窗
    /// </summary>
    [RelayCommand]
    private void OpenAccessDemo()
    {
        if (_accessDemoWindow == null || !_accessDemoWindow.IsLoaded)
        {
            _accessDemoWindow = _serviceProvider.GetRequiredService<RegisterAccessDemoWindow>();
            _accessDemoWindow.Closed += (s, e) =>
            {
                _accessDemoWindow = null;
                _logger.Information("Access Demo window closed");
            };
            _accessDemoWindow.Show();
            _logger.Information("Access Demo window opened");
        }
        else
        {
            _accessDemoWindow.Activate();
        }
    }

    [RelayCommand]
    private void OpenRegisterTestWindow()
    {
        if (_registerTestWindow == null || !_registerTestWindow.IsLoaded)
        {
            _registerTestWindow = _serviceProvider.GetRequiredService<RegisterTestWindow>();
            _registerTestWindow.Owner = System.Windows.Application.Current.MainWindow;
            _registerTestWindow.Closed += (s, e) => _registerTestWindow = null;
            _registerTestWindow.Show();
        }
        else
        {
            _registerTestWindow.Activate();
            if (_registerTestWindow.WindowState == WindowState.Minimized)
                _registerTestWindow.WindowState = WindowState.Normal;
        }
    }

    /// <summary>
    /// 將選中的項目加入測試列表，並自動開啟測試視窗
    /// </summary>
    [RelayCommand]
    private void AddToTest(RegisterItemViewModel? item) => AddToTestView(item);

    /// <summary>
    /// 開啟欄位監控示範視窗
    /// </summary>
    [RelayCommand]
    private void OpenTaggedFieldsDemo()
    {
        if (_taggedFieldsDemoWindow == null || !_taggedFieldsDemoWindow.IsLoaded)
        {
            _taggedFieldsDemoWindow = _serviceProvider.GetRequiredService<TaggedFieldsDemoWindow>();
            _taggedFieldsDemoWindow.Closed += (s, e) =>
            {
                _taggedFieldsDemoWindow = null;
                _logger.Information("Tagged Fields Demo window closed");
            };
            _taggedFieldsDemoWindow.Show();
            _logger.Information("Tagged Fields Demo window opened");
        }
        else
        {
            _taggedFieldsDemoWindow.Activate();
        }
    }
    /// <summary>
    /// 取消選取所有暫存器節點
    /// </summary>
    [RelayCommand]
    private void DeselectAll()
    {
        if (SelectedTreeItem != null)
        {
            SelectedTreeItem.IsSelected = false;
        }
        SelectedTreeItem = null;
    }
}
