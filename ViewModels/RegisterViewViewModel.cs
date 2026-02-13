using System.Collections.ObjectModel;
using System.IO;
using System.Text;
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
    private readonly IMxxxxOperationService _mxxxxOperationService;
    private readonly IRegistryCacheService _registryCache;
    private readonly CommunityToolkit.Mvvm.Messaging.IMessenger _messenger;
    private readonly GmtTestTool.Services.Interfaces.ISnapshotService _snapshotService;
    private readonly GmtTestTool.Services.Interfaces.IChipSnapshotService _chipSnapshotService;
    private readonly GmtTestTool.Services.Interfaces.IChipStateService _chipStateService;
    private readonly GmtTestTool.Services.Interfaces.ICsvSnapshotService _csvSnapshotService;
    private readonly ChipModelCacheService _chipModelCacheService;
    private readonly GmtTestTool.Helpers.RegisterTreeFilter _registerTreeFilter;
    private readonly GmtTestTool.Helpers.I2cAddressResolver _i2cAddressResolver;
    private readonly JsonExportService _jsonExportService;
    private readonly RegisterBatchOperationService _batchOperationService;
    private readonly GmtTestTool.Helpers.RegisterViewHelper _registerViewHelper;
    private IHardwareInterface? _hardwareService;
    private string _currentFilePath = string.Empty;
    private ProtocolType _currentProtocol = ProtocolType.Unknown;
    private bool _isUpdatingFromService = false;  // 避免循環通知的標誌
    private RegisterAccessDemoWindow? _accessDemoWindow; // 程式化存取示範視窗
    private RegisterTestWindow? _registerTestWindow; // 暫存器測試視窗
    private bool _disableGlobalSync = false; // 禁用全域晶片同步（用於多視窗模式）
    private bool _isRevertingChipSelection = false; // 防止 OnSelectedChipChanged 重入（還原選擇時）
    private bool _isIndependentMode = false; // 獨立模式（不與全域 I2C 配置同步）
    private bool _suppressProgressWindow = false; // 抑制 ProgressWindow（用於程式化切換晶片時避免 UI 卡頓）
    private bool _suppressGlobalBroadcast = false; // 抑制 ChipStateService 廣播（用於 SelectChipByNameAsync，由 ChipFamilyViewModelBase 統一廣播）
    private readonly Guid _instanceId = Guid.NewGuid(); // 此 ViewModel 的唯一識別碼（用於防止多視窗重複寫入）
    private byte? _i2cAddressOverride7Bit = null; // appsettings.json 的 I2C 地址覆寫（7-bit）
    private byte? _originalI2cDeviceAddress = null; // 晶片 JSON 定義的原始 I2C 地址（8-bit），用於 tab 切換時還原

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

        // 防護 2: 如果是 GXXXX 多晶片模式，忽略全域晶片變更事件
        if (MainViewModel?.CurrentFamilyViewModel is Families.GxxxxViewModel gxxxxVm && gxxxxVm.IsMultiChipMode)
        {
            _logger.Debug($"[RegisterView] GXXXX 多晶片模式已啟用，忽略全域晶片變更事件: {chipName}");
            return;
        }

        // 防護 3: 如果當前已經是該晶片，直接返回（避免重複載入）
        if (SelectedChip?.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase) == true)
        {
            return;
        }

        // 防護 4: 在 AvailableChips 中尋找匹配的晶片
        var match = AvailableChips.FirstOrDefault(c => c.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase));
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
    private bool _allowEditReadOnly = true;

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
    private bool _autoWrite = true;

    /// <summary>自動驗證：寫入後自動讀取驗證</summary>
    [ObservableProperty]
    private bool _autoVerify = true;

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

    /// <summary>
    /// Editable I2C address display for the multi-chip toolbar.
    /// Displays as 7-bit hex (e.g., "0x48") when Is8BitAddress is false,
    /// or 8-bit hex (e.g., "0x90") when Is8BitAddress is true.
    /// Setting this property parses the hex string and updates I2cDeviceAddress.
    /// Each chip tab's address is independent of I2C Test View.
    /// </summary>
    public string I2cAddressDisplay
    {
        get => Is8BitAddress ? $"0x{I2cDeviceAddress:X2}" : $"0x{(I2cDeviceAddress >> 1):X2}";
        set
        {
            var input = value?.Trim() ?? string.Empty;
            if (input.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                input = input[2..];

            if (byte.TryParse(input, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
            {
                byte address8Bit = Is8BitAddress ? parsed : (byte)(parsed << 1);
                I2cDeviceAddress = address8Bit;
            }

            OnPropertyChanged(nameof(I2cAddressDisplay));
        }
    }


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
        IMxxxxOperationService mxxxxOperationService,
        IHardwareControlService hardwareControlService,
        IRegistryCacheService registryCache,
        GmtTestTool.Services.Interfaces.ISnapshotService snapshotService,
        GmtTestTool.Services.Interfaces.IChipSnapshotService chipSnapshotService,
        GmtTestTool.Services.Interfaces.IChipStateService chipStateService,
        GmtTestTool.Services.Interfaces.ICsvSnapshotService csvSnapshotService,
        ChipModelCacheService chipModelCacheService,
        CommunityToolkit.Mvvm.Messaging.IMessenger messenger,
        GmtTestTool.Helpers.RegisterTreeFilter registerTreeFilter,
        GmtTestTool.Helpers.I2cAddressResolver i2cAddressResolver,
        JsonExportService jsonExportService,
        RegisterBatchOperationService batchOperationService,
        GmtTestTool.Helpers.RegisterViewHelper registerViewHelper)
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
        _mxxxxOperationService = mxxxxOperationService;
        _hardwareControlService = hardwareControlService;
        _registryCache = registryCache;
        _snapshotService = snapshotService;
        _chipSnapshotService = chipSnapshotService;
        _chipStateService = chipStateService;
        _csvSnapshotService = csvSnapshotService;
        _chipModelCacheService = chipModelCacheService;
        _messenger = messenger;
        _registerTreeFilter = registerTreeFilter;
        _i2cAddressResolver = i2cAddressResolver;
        _jsonExportService = jsonExportService;
        _batchOperationService = batchOperationService;
        _registerViewHelper = registerViewHelper;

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
        SyncHardwareServicePrivacy();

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
    /// 設定 I2C 地址覆寫（7-bit），在 LoadChipDefinition 載入後會套用此覆寫。
    /// 用於 appsettings.json 中 "ChipName:0xAddress" 格式的地址覆寫。
    /// </summary>
    /// <param name="address7Bit">7-bit I2C 地址 (0x00-0x7F)</param>
    public void SetI2cAddressOverride(byte address7Bit)
    {
        _i2cAddressOverride7Bit = address7Bit;
        _logger.Debug($"[AddressOverride] 設定 I2C 地址覆寫: 0x{address7Bit:X2} (7-bit)");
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
                    if (chip.Tag.Equals(targetChipName, StringComparison.OrdinalIgnoreCase))
                    {
                        SelectedChip = chip;
                        _logger.Debug($"自動選中晶片：{chip.Tag}");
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

            // 注意：在獨立模式下，不同步設備地址（每個 Tab 有自己的地址）
            if (!_disableGlobalSync)
            {
                i2cService.DeviceAddress = I2cDeviceAddress;      // 僅在非獨立模式下同步設備地址
            }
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
        _logger.Debug($"[OnI2cDeviceAddressChanged] Called with value=0x{value:X2}, _isUpdatingFromService={_isUpdatingFromService}, _disableGlobalSync={_disableGlobalSync}");

        // 同步到硬體服務
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DeviceAddress = value;
            _logger.Debug($"[OnI2cDeviceAddressChanged] Updated hardware service DeviceAddress to 0x{value:X2}");
        }

        // 獨立模式下不廣播到共享配置服務（避免其他 Tab 載入時干擾 I2C Test View）
        // 只有主動切換 Tab 時才透過 SyncI2cAddressToConfigServiceAsync 同步
        if (_disableGlobalSync)
        {
            _logger.Debug($"[OnI2cDeviceAddressChanged] Skipped UpdateDeviceAddressAsync because _disableGlobalSync=true (independent mode)");
        }
        else if (!_isUpdatingFromService)
        {
            _logger.Information($"[OnI2cDeviceAddressChanged] Calling UpdateDeviceAddressAsync with 0x{value:X2}");
            _ = _i2cConfigService.UpdateDeviceAddressAsync(value, this);
        }
        else
        {
            _logger.Debug($"[OnI2cDeviceAddressChanged] Skipped UpdateDeviceAddressAsync because _isUpdatingFromService=true");
        }

        OnPropertyChanged(nameof(CurrentProtocol));
        OnPropertyChanged(nameof(I2cAddressDisplay));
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

        // 使用 I2cAddressResolver 提取 Peripheral
        PeripheralModel? peripheral = _i2cAddressResolver.ExtractPeripheralFromSelection(value, RegisterTree);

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

            if (IsConnected)
            {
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
            // 使用 ViewModel 的 I2cDeviceAddress（包含 appsettings 覆寫），而非共享的 i2cService.DeviceAddress
            var currentAddress = I2cDeviceAddress;
            _logger.Information($"[MultiChip Sync] Current chip I2C address: 0x{currentAddress:X2} → Syncing to I2C Test View");

            // Directly update the config service to force event propagation
            // (Setting the property won't trigger OnChanged if the value is already the same)
            await _i2cConfigService.UpdateDeviceAddressAsync(currentAddress, sender: this);

            _logger.Information($"[MultiChip Sync] Config service updated, I2C Test View should receive the new address");
        }
        else
        {
            _logger.Debug($"[MultiChip Sync] Skipping - Protocol: {_currentProtocol}, HasI2cService: {_hardwareService is II2cService}");
        }
    }

    /// <summary>
    /// Updates the I2C device address from an external source (e.g., I2C Test View override in multi-chip mode).
    /// Bypasses the independent mode guard and updates both the hardware service and the UI property
    /// without re-broadcasting to the config service.
    /// </summary>
    public void UpdateI2cDeviceAddressFromExternal(byte deviceAddress8Bit)
    {
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DeviceAddress = deviceAddress8Bit;
        }
        _isUpdatingFromService = true;
        I2cDeviceAddress = deviceAddress8Bit;
        _isUpdatingFromService = false;
    }

    /// <summary>
    /// Restores the chip's original I2C address (from JSON definition) to the hardware service and UI property.
    /// Called when switching tabs in multi-chip mode to forget any I2C Test View override.
    /// </summary>
    public void RestoreOriginalI2cAddress()
    {
        if (!_originalI2cDeviceAddress.HasValue)
            return;

        var original = _originalI2cDeviceAddress.Value;
        if (_hardwareService is II2cService i2cService)
        {
            i2cService.DeviceAddress = original;
        }
        _isUpdatingFromService = true;
        I2cDeviceAddress = original;
        _isUpdatingFromService = false;
    }

    /// <summary>
    /// 根據名稱選擇晶片 (供 MainViewModel 同步使用)
    /// </summary>
    public async Task SelectChipByNameAsync(string chipName, string familyName)
    {
        // 快速路徑：如果目標晶片已在 AvailableChips 中，直接選擇，不需要重新載入檔案
        // 這避免了 GUI 切換晶片時不必要的檔案載入和 ProgressWindow 開啟
        bool chipAlreadyAvailable = AvailableChips.Any(c => c.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase));

        if (!chipAlreadyAvailable)
        {
            // 1. 決定目標 JSON 檔案名稱
            var settings = SystemSettings.Load();
            string jsonFileName = !string.IsNullOrEmpty(settings.ChipFamily) ? settings.ChipFamily : familyName;
            string targetJsonFile = $"{jsonFileName}.json";

            string expectedFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips", targetJsonFile);

            bool needReload = AvailableChips.Count == 0 ||
                              !_currentFilePath.Equals(expectedFilePath, StringComparison.OrdinalIgnoreCase);

            if (needReload)
            {
                _logger.Debug($"[Sync] 載入晶片定義檔: {targetJsonFile} (目標晶片: {chipName})");
                try
                {
                    await LoadFile(expectedFilePath);
                }
                catch (Exception ex)
                {
                    _logger.Error($"載入 {targetJsonFile} 失敗: {ex.Message}");
                    if (jsonFileName != familyName)
                    {
                        string fallbackFile = $"{familyName}.json";
                        _logger.Debug($"[Sync] 嘗試 Fallback 載入: {fallbackFile}...");
                        string fallbackPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips", fallbackFile);
                        try { await LoadFile(fallbackPath); } catch { /* Ignore fallback error */ }
                    }
                }
            }
            else
            {
                _logger.Debug($"[Sync] 晶片定義檔 {targetJsonFile} 已載入，跳過重複載入");
            }
        }
        else
        {
            _logger.Debug($"[Sync] 晶片 {chipName} 已在 AvailableChips 中，跳過檔案載入");
        }

        // 2. 搜尋並選中目標晶片（使用 Tag 作為唯一識別）
        var targetChip = AvailableChips.FirstOrDefault(c => c.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase));
        if (targetChip != null)
        {
            // 重要：只在晶片真的不同時才設定，避免觸發不必要的事件循環
            if (SelectedChip != targetChip)
            {
                _logger.Debug($"[Sync] 切換晶片: {SelectedChip?.Tag ?? "null"} → {chipName}");

                // 抑制 ProgressWindow：避免 async await 鏈在 UI 執行緒上等待 _loadTcs 時，
                // progressWindow.Show() 無法 pump 訊息導致 UI 卡頓
                // 抑制全域廣播：由呼叫端（ChipFamilyViewModelBase.OnSelectedChipChanged）統一廣播，
                // 避免同步事件觸發其他 RVVM 實例同時載入造成死鎖
                _suppressProgressWindow = true;
                _suppressGlobalBroadcast = true;
                try
                {
                    // 更新 SelectedChip (這會觸發 OnSelectedChipChanged，啟動一個背景任務並建立 _loadTcs)
                    SelectedChip = targetChip;

                    // Snapshot: 在 OnSelectedChipChanged 建立 _loadTcs 後立即快照，避免 race condition
                    var loadTask = _loadTcs;
                    if (loadTask != null)
                    {
                        _logger.Information($"[Sync] 已同步選中晶片: {chipName}，正在等待定義載入完成...");
                        var completed = await Task.WhenAny(loadTask.Task, Task.Delay(30000));
                        if (completed != loadTask.Task)
                        {
                            _logger.Warning($"[Sync] 晶片載入逾時 (30s)，繼續執行");
                        }
                    }
                }
                finally
                {
                    _suppressProgressWindow = false;
                    _suppressGlobalBroadcast = false;
                }
            }
            else
            {
                _logger.Debug($"[Sync] 晶片 {chipName} 已經是當前選中項，跳過重複選擇");
            }
        }
        else
        {
            _logger.Warning($"[Sync] 在 AvailableChips 中找不到晶片 (Tag): {chipName}");
        }
    }

    /// <summary>
    /// 預先填充晶片列表並選擇特定晶片（用於多晶片模式，避免重複載入同一 JSON 檔案）
    /// </summary>
    /// <param name="chips">預先載入的晶片列表</param>
    /// <param name="chipName">要選擇的晶片名稱</param>
    /// <param name="filePath">JSON 檔案路徑（用於記錄 _currentFilePath）</param>
    public async Task SelectChipByNameWithPreloadedChipsAsync(
        IEnumerable<ChipInfo> chips,
        string chipName,
        string filePath)
    {
        // 1. 填充 AvailableChips（如果尚未填充）
        if (AvailableChips.Count == 0)
        {
            _logger.Debug($"[Sync] 使用預先載入的晶片列表 (共 {chips.Count()} 個晶片)");

            foreach (var chip in chips)
            {
                AvailableChips.Add(chip);
            }

            // 記錄檔案路徑，避免後續重複載入
            _currentFilePath = filePath;
            CurrentFileName = Path.GetFileName(_currentFilePath);
            IsViewVisible = AvailableChips.Count > 0;
        }

        // 2. 搜尋並選中目標晶片（使用 Tag 作為唯一識別）
        var targetChip = AvailableChips.FirstOrDefault(c => c.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase));
        if (targetChip != null)
        {
            // 重要：只在晶片真的不同時才設定，避免觸發不必要的事件循環
            if (SelectedChip != targetChip)
            {
                _logger.Debug($"[Sync] 切換晶片: {SelectedChip?.Tag ?? "null"} → {chipName}");

                // 抑制 ProgressWindow：避免 async await 鏈在 UI 執行緒上等待 _loadTcs 時，
                // progressWindow.Show() 無法 pump 訊息導致 UI 卡頓
                // 抑制全域廣播：由呼叫端（ChipFamilyViewModelBase.OnSelectedChipChanged）統一廣播，
                // 避免同步事件觸發其他 RVVM 實例同時載入造成死鎖
                _suppressProgressWindow = true;
                _suppressGlobalBroadcast = true;
                try
                {
                    // 更新 SelectedChip (這會觸發 OnSelectedChipChanged，啟動一個背景任務並建立 _loadTcs)
                    SelectedChip = targetChip;

                    // Snapshot: 在 OnSelectedChipChanged 建立 _loadTcs 後立即快照，避免 race condition
                    var loadTask = _loadTcs;
                    if (loadTask != null)
                    {
                        _logger.Information($"[Sync] 已同步選中晶片: {chipName}，正在等待定義載入完成...");
                        var completed = await Task.WhenAny(loadTask.Task, Task.Delay(30000));
                        if (completed != loadTask.Task)
                        {
                            _logger.Warning($"[Sync] 晶片載入逾時 (30s)，繼續執行");
                        }
                    }
                }
                finally
                {
                    _suppressProgressWindow = false;
                    _suppressGlobalBroadcast = false;
                }
            }
            else
            {
                _logger.Debug($"[Sync] 晶片 {chipName} 已經是當前選中項，跳過重複選擇");
            }
        }
        else
        {
            _logger.Warning($"[Sync] 在預先載入的晶片列表中找不到晶片 (Tag): {chipName}");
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
        if (SelectedChip?.Tag != null && SelectedChip.Tag.StartsWith("G", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// 當 SelectedChip 改變時觸發
    /// </summary>
    partial void OnSelectedChipChanged(ChipInfo? oldValue, ChipInfo? newValue)
    {
        // 防止重入：還原選擇時會再次觸發此方法，直接返回
        if (_isRevertingChipSelection) return;

        // 防護: MXXXX 處於 PGM/Online 模式時，禁止切換晶片（會發送 UART 配置命令干擾輪詢）
        if (_mxxxxOperationService.CurrentMode != MxxxxOperationMode.Offline)
        {
            _logger.Warning($"[RegisterView] Chip selection blocked: MXXXX is in {_mxxxxOperationService.CurrentMode} mode");
            _isRevertingChipSelection = true;
            SelectedChip = oldValue;
            _isRevertingChipSelection = false;
            return;
        }

        var value = newValue;

        // 更新加密 UI 狀態
        UpdateEncryptionUiState();

        // 0. 同步到全域晶片狀態服務 (確保其他 ComboBox 聯動)
        // 若禁用全域同步，則不廣播晶片變更
        // 重要：只在晶片名稱真的改變時才廣播，避免循環觸發
        // _suppressGlobalBroadcast：SelectChipByNameAsync 呼叫時由 ChipFamilyViewModelBase 統一廣播，
        // 此處跳過以避免同步事件觸發其他 RegisterViewViewModel 實例同時載入同一晶片造成死鎖
        if (value != null && !_disableGlobalSync && !_suppressGlobalBroadcast)
        {
            // 檢查是否真的需要廣播（避免重複廣播相同晶片，使用 Tag 識別）
            if (_chipStateService.CurrentChipName != value.Tag)
            {
                _chipStateService.SelectChip(value.Tag, this);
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
        var localTcs = _loadTcs;  // Snapshot: 避免 race condition（切換晶片時 _loadTcs 可能被替換）

        // 立即設定為載入狀態並清空樹狀結構，防止其他元件讀取到過時或不完整的資料
        IsLoading = true;
        ClearRegisterTree();

        if (value != null)
        {
            _logger.Debug($"晶片已切換為: {value.Name}，正在啟動載入程序...");

            // 切換協議
            SwitchProtocol(value);

            // 同步隱私設定（必須在 SwitchProtocol 之後，確保無論協議是否切換都會執行）
            SyncHardwareServicePrivacy();

            // 載入晶片 (在 UI 執行緒啟動，內部非同步執行)
            _ = StartLoadingSequenceAsync(token, localTcs);
        }
        else
        {
            IsLoading = false;
            localTcs.TrySetResult(true);
        }
    }

    private async Task StartLoadingSequenceAsync(System.Threading.CancellationToken token, System.Threading.Tasks.TaskCompletionSource<bool> tcs)
    {
        try
        {
            await LoadSelectedChip(token);
            tcs.TrySetResult(true);
        }
        catch (OperationCanceledException)
        {
            tcs.TrySetResult(false);
        }
        catch (Exception ex)
        {
            _logger.Error($"載入晶片序列發生錯誤: {ex.Message}");
            tcs.TrySetException(ex);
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

            // 檢查是否需要切換（協議或設備地址改變）
            bool protocolChanged = newProtocol != _currentProtocol;
            bool addressChanged = false;

            // 對於 I2C 協議，檢查設備地址是否改變
            if (newProtocol == ProtocolType.I2C && _currentProtocol == ProtocolType.I2C)
            {
                // 解析新的 I2C 設備地址
                byte newAddress = ParseI2cAddress(chipInfo.Address, chipInfo.Is8BitAddress);
                addressChanged = newAddress != I2cDeviceAddress;

                if (addressChanged)
                {
                    _logger.Debug($"I2C 設備地址變更: 0x{I2cDeviceAddress:X2} → 0x{newAddress:X2}");
                }
            }

            // 如果協議和地址都沒變，不需要切換
            if (!protocolChanged && !addressChanged)
            {
                _logger.Debug($"協議和設備地址均未變更: {CurrentProtocol}，跳過切換");
                return;
            }

            if (protocolChanged)
            {
                _logger.Information($"切換協議: {_currentProtocol.ToDisplayString()} → {newProtocol.ToDisplayString()}");
            }

            // 記錄之前的連線狀態
            bool wasConnected = IsConnected;

            // 更新協議
            _currentProtocol = newProtocol;

            // 對於 I2C 協議，轉換地址為 8-bit 格式
            string deviceAddress = chipInfo.Address;
            if (newProtocol == ProtocolType.I2C)
            {
                byte addr8bit = ParseI2cAddress(chipInfo.Address, chipInfo.Is8BitAddress);
                deviceAddress = $"0x{addr8bit:X2}";
            }

            // 創建新的硬體服務
            _hardwareService = _hardwareControlService.CreateProtocolService(
                _currentProtocol,
                useMock: UseMockService,
                deviceAddress: deviceAddress);
            SyncHardwareServicePrivacy();

            // 設定硬體服務的格式資訊
            if (_hardwareService != null)
            {
                _hardwareService.AddressSize = chipInfo.AddressSize;
                _hardwareService.ValueSize = chipInfo.ValueSize;

                // 同步硬體通訊參數（延遲、頁大小等）
                SyncSettingsToHardwareService();

                // 同步 I2C 設備地址到 ViewModel 屬性
                // 注意：在獨立模式下，不同步到共享的 I2cConfigService，每個 Tab 維護自己的地址
                if (newProtocol == ProtocolType.I2C && _hardwareService is II2cService i2cService)
                {
                    // 在獨立模式下，直接從硬體服務讀取地址，不觸發配置同步
                    if (_disableGlobalSync)
                    {
                        // 獨立模式：使用 SetProperty 更新屬性，但設置 _isUpdatingFromService 防止同步到共享配置
                        _isUpdatingFromService = true;
                        I2cDeviceAddress = i2cService.DeviceAddress;
                        _isUpdatingFromService = false;
                        _logger.Debug($"[獨立模式] 已更新 I2C 設備地址: 0x{i2cService.DeviceAddress:X2} (不同步到共享配置)");
                    }
                    else
                    {
                        // 正常模式：更新屬性並同步到共享配置
                        _isUpdatingFromService = true; // 避免循環更新
                        I2cDeviceAddress = i2cService.DeviceAddress;
                        _isUpdatingFromService = false;
                    }
                }
            }

            // 通知 CurrentProtocol 屬性變更（必須在 I2cDeviceAddress 同步之後，確保顯示正確位址）
            OnPropertyChanged(nameof(CurrentProtocol));

            _logger.Notice($"已切換至 {CurrentProtocol} 協議");

            // 同步連接狀態：由於 USB 連接由 UsbDeviceManager 統一管理，
            // 切換協議不會影響底層連接，直接同步狀態即可
            IsConnected = _usbDeviceManager.IsConnected;
            _logger.Debug($"協議切換後連接狀態: IsConnected={IsConnected}");

            if (IsConnected)
            {
                StatusMessage = $"已切換至 {CurrentProtocol} 協議（連接中）";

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
    /// 解析 I2C 設備地址字串為 byte（8-bit 格式）
    /// </summary>
    /// <param name="addressStr">地址字串（例如 "0x48"）</param>
    /// <param name="is8BitAddress">是否為 8-bit 格式（false 表示 7-bit，需要左移）</param>
    /// <returns>8-bit I2C 設備地址</returns>
    private byte ParseI2cAddress(string addressStr, bool is8BitAddress)
    {
        try
        {
            // 移除 "0x" 前綴並解析為 byte
            string cleanStr = addressStr.Replace("0x", "").Replace("0X", "").Trim();
            byte address = Convert.ToByte(cleanStr, 16);

            // 如果是 7-bit 格式，左移一位轉為 8-bit
            if (!is8BitAddress)
            {
                address = (byte)(address << 1);
            }

            return address;
        }
        catch (Exception ex)
        {
            _logger.Warning($"解析 I2C 地址失敗: {addressStr}, 錯誤: {ex.Message}，使用預設值 0xA0");
            return 0xA0; // 預設值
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
            ChipTag = SelectedChip?.Tag ?? string.Empty,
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
        ChipCrc = _registerViewHelper.CalculateChipCrc(RegisterTree);
    }

    /// <summary>
    /// 更新當前晶片的基準 CRC 值 (FILE)
    /// 代表載入 JSON 或配置檔時的原始狀態
    /// </summary>
    public void UpdateFileCrc()
    {
        FileCrc = _registerViewHelper.CalculateFileCrc(RegisterTree);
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
    /// 取得所有非 backdoor 暫存器的當前 GUI 值，供 PGM 進入時寫入晶片
    /// </summary>
    /// <returns>(baseAddress, values) 或 null（無暫存器時）</returns>
    public (int BaseAddress, byte[] Values)? GetNonBackdoorRegisterValues()
    {
        var registers = GetNonBackdoorRegisters();
        if (registers.Count == 0) return null;

        // 按位址排序
        var sorted = registers.OrderBy(r => r.AddressOffset).ToList();
        int baseAddress = (int)sorted[0].AddressOffset;
        var values = sorted.Select(r => (byte)(r.Value & 0xFF)).ToArray();

        return (baseAddress, values);
    }

    /// <summary>
    /// 從 A3 輪詢資料更新非 backdoor 暫存器的 GUI 值
    /// 必須在 UI 執行緒上呼叫
    /// </summary>
    public void UpdateRegistersFromPolledData(byte[] data, int baseAddress)
    {
        foreach (var peripheralNode in RegisterTree)
        {
            if (peripheralNode.Peripheral == null) continue;

            // 跳過 backdoor 周邊
            if (peripheralNode.Peripheral.Tag != null &&
                peripheralNode.Peripheral.Tag.Contains("backdoor", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var child in peripheralNode.Children)
            {
                if (child.Register == null) continue;

                int index = (int)child.Register.AddressOffset - baseAddress;
                if (index < 0 || index >= data.Length) continue;

                // 跳過正在被 AutoWrite 寫入的暫存器，避免輪詢的舊資料覆蓋使用者的變更
                // （Dispatcher.BeginInvoke 的輪詢回調可能在 AutoWrite 的 await 期間執行）
                if (child.Register.IsWriteInProgress)
                    continue;

                byte newValue = data[index];
                if (child.Register.Value != newValue)
                {
                    child.Register.SetValueFromHardware(newValue);
                    child.CheckValueChange();
                }
            }
        }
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
    /// 使用集合替換而非 Clear()，避免 WPF 逐一移除項目時觸發大量 SelectedIndex=-1 的 OverflowException
    /// </summary>
    public void ClearRegisterTree()
    {
        // 先取消訂閱事件，防止 Memory Leak
        UnsubscribeFromRegisterChanges();

        if (RegisterTree != null)
        {
            // 保留舊集合的參考，用於 Dispose
            var oldTree = RegisterTree;

            // 替換為新的空集合（WPF 一次性解除整個 ItemsSource 綁定，不逐一移除）
            RegisterTree = new ObservableCollection<RegisterItemViewModel>();
            OnPropertyChanged(nameof(RegisterTree));

            // 在舊集合斷開綁定後，安全地 Dispose 所有項目
            foreach (var item in oldTree)
            {
                item.Dispose();
            }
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

            // 建立進度視窗（不設定 Owner，避免視窗層級問題導致 UI 卡頓）
            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();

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

            StatusMessage = $"正在載入 {SelectedChip.Name} 暫存器定義...";
            _logger.Debug($"正在解析晶片 {SelectedChip.Name} 的暫存器定義");

            // 建立進度回報器（不再使用 ProgressWindow，改為僅更新 StatusMessage）
            var progress = new Progress<string>(message =>
            {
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
                    progress,
                    token);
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
                // 設定隱私檢查回呼（MXXXX User Mode 隱藏位址和數值）
                SetHideRegisterDetailsCallback(item);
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

                // Store the chip's original address (before appsettings override) for tab-switch restoration
                if (deviceAddress.HasValue)
                {
                    _originalI2cDeviceAddress = deviceAddress.Value;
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

                // 套用 appsettings.json 的 I2C 地址覆寫（7-bit → 8-bit 轉換）
                if (_i2cAddressOverride7Bit.HasValue)
                {
                    byte overrideAddr8Bit = (byte)(_i2cAddressOverride7Bit.Value << 1);
                    I2cDeviceAddress = overrideAddr8Bit;

                    if (_isIndependentMode)
                    {
                        // 獨立模式下 SyncSettingsToHardwareService 會跳過 DeviceAddress，
                        // 因此直接設定硬體服務的地址
                        if (_hardwareService is II2cService i2cSvc)
                        {
                            i2cSvc.DeviceAddress = overrideAddr8Bit;
                        }
                    }
                    else
                    {
                        await _i2cConfigService.UpdateDeviceAddressAsync(overrideAddr8Bit, this);
                    }

                    // 更新 _originalI2cDeviceAddress，讓 tab 切換時還原到覆寫後的地址
                    _originalI2cDeviceAddress = overrideAddr8Bit;

                    _logger.Information($"[AddressOverride] 已套用 I2C 地址覆寫: 0x{_i2cAddressOverride7Bit.Value:X2} (7-bit) → 0x{overrideAddr8Bit:X2} (8-bit)");
                }
            }

            var totalRegisters = peripherals.Sum(p => p.Registers.Count);
            StatusMessage = $"成功載入 {SelectedChip.Name}: {peripherals.Count} 個周邊模組，共 {totalRegisters} 個暫存器";
            _logger.Debug($"成功載入 {SelectedChip.Name}: {peripherals.Count} 個周邊，共 {totalRegisters} 個暫存器");
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入失敗: {ex.Message}";
            _logger.Exception("載入暫存器定義失敗", ex);
        }
        finally
        {
            IsLoading = false;
        }

        // 更新全域 CRC (僅即時)
        UpdateChipCrc();

        // 發送載入完成訊息 (在 IsLoading = false 之後發送)
        if (SelectedChip != null)
        {
            _messenger.Send(new ChipLoadedMessage(SelectedChip.Tag));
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
            // 同步硬體服務隱私設定（UserMode 切換時需即時更新）
            SyncHardwareServicePrivacy();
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
            string chipTag = SelectedChip?.Tag ?? "Chip";
            string suggestedName = _chipSnapshotService.GenerateSuggestedFileName(chipTag, _operationModeService.CurrentMode, RegisterTree);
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
                    chipTag,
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
                            Filter = shouldEncrypt ? "Encrypted JSON (*.enc)|*.enc|All Files (*.*)|*.*" : "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
                            FileName = GenerateConvertedFileName(snapshot, shouldEncrypt, selectedFilePath),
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
                    if (snapshot.ChipTag != SelectedChip?.Tag)
                    {
                        if (isUserMode)
                        {
                            CustomMessageBox.Show("晶片版本不合", "錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                            return;
                        }
                        else
                        {
                            // Engineering/Backdoor Mode: 提示差異並詢問切換
                            string msg = $"檔案中的晶片標記 ({snapshot.ChipTag}) 與目前選擇的晶片 ({SelectedChip?.Tag}) 不符。\n\n是否要自動切換至 '{snapshot.ChipTag}' 並載入數據？";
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
    /// 生成轉換後的檔名（使用原始 CSV 檔名，僅變更副檔名）
    /// </summary>
    /// <param name="snapshot">快照模型（包含暫存器數值）</param>
    /// <param name="isEncrypted">是否加密</param>
    /// <param name="originalCsvPath">原始 CSV 檔案路徑</param>
    /// <returns>建議的檔名</returns>
    private string GenerateConvertedFileName(ChipSnapshotModel snapshot, bool isEncrypted, string originalCsvPath)
    {
        try
        {
            // 使用原始 CSV 檔名，僅變更副檔名
            string originalName = Path.GetFileNameWithoutExtension(originalCsvPath);
            string extension = isEncrypted ? ".enc" : ".json";
            return $"{originalName}{extension}";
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
    /// 過濾暫存器（依搜尋文字和操作模式）
    /// 使用 RegisterTreeFilter 輔助類別
    /// </summary>
    private void FilterRegisters()
    {
        bool isUserMode = _operationModeService.CurrentMode == OperationMode.UserMode;
        _registerTreeFilter.ApplyFilter(RegisterTree, SearchText, isUserMode);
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

        // MXXXX 晶片在非 PGM/Online 模式下不允許硬體讀取
        if (IsMxxxxHardwareBlocked())
        {
            StatusMessage = "請先進入 PGM 或 Online 模式";
            return;
        }

        IsBatchOperating = true;
        _operationCts = new System.Threading.CancellationTokenSource();
        IsReadingAll = true;
        OpProgress = 0;

        ProgressWindow? progressWindow = null;

        try
        {
            // 決定要讀取的周邊範圍
            var currentPeripheral = GetCurrentPeripheralNode();
            string progressTitle = currentPeripheral != null
                ? $"正在讀取 {currentPeripheral.DisplayName}..."
                : "正在讀取所有暫存器...";

            // 建立進度視窗（不設定 Owner，避免視窗層級問題）
            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
            progressWindow.ViewModel.SetRollingMode(progressTitle);
            progressWindow.Show();

            StatusMessage = progressTitle;
            _logger.Information($"開始非同步讀取暫存器，目標: {(currentPeripheral != null ? currentPeripheral.DisplayName : "所有可見周邊")}");

            // 委派給批次操作服務
            var (readCount, mismatchCount) = await _batchOperationService.ReadAllRegistersAsync(
                RegisterTree,
                _hardwareService,
                _currentProtocol,
                SelectedChip,
                _operationCts.Token,
                (current, total, progress) =>
                {
                    OpProgress = progress;
                    progressWindow.ViewModel.UpdateMessage($"正在讀取... {current}/{total}");
                    StatusMessage = $"正在讀取... {current}/{total} ({(int)progress}%)";
                },
                onHardwareAccess: () => FlashLedAsync(LedgPort, LedgPin));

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
        RegisterViewHelper.SyncAllReferences(RegisterTree);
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

        // MXXXX 晶片在非 PGM/Online 模式下不發送硬體命令
        if (writeToHardware && IsMxxxxHardwareBlocked())
            writeToHardware = false;

        if (!writeToHardware && !isResetMode)
        {
            StatusMessage = IsMxxxxHardwareBlocked()
                ? "請先進入 PGM 或 Online 模式"
                : "硬體未連線，無法執行全部寫入";
            return;
        }

        _operationCts = new System.Threading.CancellationTokenSource();
        IsWritingAll = true;
        OpProgress = 0;

        ProgressWindow? progressWindow = null;

        try
        {
            var currentPeripheral = GetCurrentPeripheralNode();
            string progressTitle = isResetMode ? "正在執行批次重置..." : "正在執行全部寫入...";
            if (!writeToHardware) progressTitle += " (僅本地)";

            progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
            progressWindow.ViewModel.SetRollingMode(progressTitle);
            progressWindow.Show();

            StatusMessage = progressTitle;
            _logger.Information($"[Batch] 開始 {operationName}, 硬體寫入: {writeToHardware}");

            // 1. 數據預處理
            uint resetValue = 0;
            if (isResetMode)
            {
                try { resetValue = Convert.ToUInt32(ResetValueHex.Trim().Replace("0x", ""), 16); }
                catch { }
            }

            if (!writeToHardware)
            {
                var peripheralsToProcess = currentPeripheral != null
                    ? new List<RegisterItemViewModel> { currentPeripheral }
                    : RegisterTree.Where(p => p.IsVisible).ToList();

                foreach (var p in peripheralsToProcess)
                {
                    if (isResetMode && p.Peripheral != null)
                    {
                        foreach (var r in p.Children.Where(r => r.Register != null && !r.Register.IsReadOnly))
                        {
                            r.Register!.Value = resetValue;
                        }
                    }
                    foreach (var r in p.Children)
                    {
                        r.SaveCurrentValueAsReference();
                    }
                }
                StatusMessage = $"{operationName}完成 (僅本地數值)";
                return;
            }

            // 2. 寫入階段（委派給批次操作服務）
            int processedCount = await _batchOperationService.WriteBatchAsync(
                RegisterTree,
                _hardwareService!,  // Safe: checked by writeToHardware above
                _currentProtocol,
                I2cBytesPerPage,
                UartBytesPerPage,
                I2cWriteDelay,
                UartWriteDelay,
                currentPeripheral,
                isResetMode,
                resetValue,
                _operationCts.Token,
                (current, total, progress) =>
                {
                    OpProgress = progress;
                    progressWindow.ViewModel.UpdateMessage($"寫入中... {current}/{total}");
                },
                onHardwareAccess: () => FlashLedAsync(LedrPort, LedrPin));

            if (processedCount == 0)
            {
                StatusMessage = "沒有可操作的暫存器";
                return;
            }

            // 3. 驗證階段（委派給批次操作服務）
            if (AutoVerify && !_operationCts.Token.IsCancellationRequested)
            {
                _logger.Information($"[Batch] 開始驗證階段，協定: {_currentProtocol}");
                await _batchOperationService.VerifyBatchAsync(
                    RegisterTree,
                    _hardwareService!,  // Safe: checked by writeToHardware above
                    _currentProtocol,
                    currentPeripheral,
                    _operationCts.Token,
                    (current, total, progress) =>
                    {
                        OpProgress = progress;
                        progressWindow.ViewModel.UpdateMessage($"驗證中... {current}/{total}");
                    });
                _logger.Information($"[Batch] 驗證階段完成");
            }
            else if (!AutoVerify)
            {
                _logger.Information($"[Batch] AutoVerify 未啟用，跳過驗證階段");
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
            if (progressWindow != null)
            {
                progressWindow.Close();
                progressWindow = null;
            }
            IsWritingAll = false;
            _operationCts?.Dispose();
            _operationCts = null;
        }

        // 記錄執行後的連動狀態
        _logger.Information($"[Batch] {operationName} 硬體操作結束，目前欄位連動狀態: {(IsLinkageEnabled ? "開啟" : "關閉")}");

        // 4. 更新狀態列
        _ = System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            StatusMessage = $"{operationName}完成";
            _logger.Information($"[Batch] 全部流程結束");
        }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private bool CanResetRegisters() => SelectedChip != null && !IsBusy;

    /// <summary>
    /// 重置所有暫存器的顏色（設為黑色）
    /// </summary>
    [RelayCommand]
    private void ResetColor()
    {
        RegisterViewHelper.ResetAllColors(RegisterTree);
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

    // ── LED Flash 常數（與 GpioTestViewModel 預設定義一致）──
    private const int LedgPort = 2;   // LEDG: Port C, Pin 14
    private const int LedgPin = 14;
    private const int LedrPort = 1;   // LEDR: Port B, Pin 10
    private const int LedrPin = 10;
    private const int LedFlashDurationMs = 50;

    /// <summary>
    /// 觸發 LED 脈衝：set 1 → delay → set 0（失敗靜默處理，不中斷暫存器操作）
    /// </summary>
    private async Task FlashLedAsync(int port, int pin)
    {
        try
        {
            await _hardwareControlService.SetGpioPinAsync(port, pin, 1);
            await Task.Delay(LedFlashDurationMs);
            await _hardwareControlService.SetGpioPinAsync(port, pin, 0);
        }
        catch
        {
            // LED 閃爍為視覺回饋，失敗不應中斷暫存器操作
        }
    }

    /// <summary>
    /// 讀取單一暫存器並比較值（用於 [R] 按鈕）
    /// </summary>
    public async Task ReadSingleRegister(RegisterItemViewModel registerItem, System.Threading.CancellationToken token = default)
    {
        if (_hardwareService == null || registerItem.Register == null)
            return;

        // MXXXX 晶片在非 PGM/Online 模式下不允許硬體讀取
        if (IsMxxxxHardwareBlocked())
        {
            _logger.Debug(ShouldHideRegisterDetails()
                ? "[R] 跳過: MXXXX 未進入 PGM/Online 模式"
                : $"[R] 跳過 {registerItem.Register.Name}: MXXXX 未進入 PGM/Online 模式");
            StatusMessage = "請先進入 PGM 或 Online 模式";
            return;
        }

        try
        {
            // 找到對應的 Peripheral
            PeripheralModel? peripheral = FindPeripheralForRegister(registerItem);
            if (peripheral == null)
            {
                _logger.Warning(ShouldHideRegisterDetails()
                    ? "無法找到暫存器的 Peripheral"
                    : $"無法找到暫存器 {registerItem.Register.Name} 的 Peripheral");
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
            await FlashLedAsync(LedgPort, LedgPin);

            // MXXXX 晶片在 User Mode 下隱藏位址和數值
            if (ShouldHideRegisterDetails())
            {
                _logger.Information("[R] 讀取暫存器");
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
                _logger.Notice(ShouldHideRegisterDetails()
                    ? "[R] 暫存器值已變更（GUI 值與硬體值不同）"
                    : $"[R] 暫存器 {registerItem.Register.Name} 值已變更（GUI 值與硬體值不同）");
            }
        }
        catch (OperationCanceledException)
        {
            _logger.Debug(ShouldHideRegisterDetails()
                ? "[R] 讀取暫存器已取消"
                : $"[R] 讀取暫存器 {registerItem.Register.Name} 已取消");
        }
        catch (Exception ex)
        {
            _logger.Exception(ShouldHideRegisterDetails()
                ? "讀取暫存器失敗"
                : $"讀取暫存器失敗: {registerItem.Register.Name}", ex);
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

        // MXXXX 晶片在非 PGM/Online 模式下不允許硬體寫入
        if (IsMxxxxHardwareBlocked())
        {
            _logger.Debug(ShouldHideRegisterDetails()
                ? "[W] 跳過: MXXXX 未進入 PGM/Online 模式"
                : $"[W] 跳過 {registerItem.Register.Name}: MXXXX 未進入 PGM/Online 模式");
            StatusMessage = "請先進入 PGM 或 Online 模式";
            return;
        }

        // 檢查是否為唯讀暫存器
        if (registerItem.Register.IsReadOnly && !AllowEditReadOnly)
        {
            _logger.Warning(ShouldHideRegisterDetails()
                ? "[W] 無法寫入唯讀暫存器"
                : $"[W] 無法寫入唯讀暫存器: {registerItem.Register.Name}");
            StatusMessage = ShouldHideRegisterDetails()
                ? "無法寫入唯讀暫存器"
                : $"無法寫入唯讀暫存器: {registerItem.Register.Name}";
            return;
        }

        try
        {
            // 找到對應的 Peripheral
            PeripheralModel? peripheral = FindPeripheralForRegister(registerItem);
            if (peripheral == null)
            {
                _logger.Warning(ShouldHideRegisterDetails()
                    ? "無法找到暫存器的 Peripheral"
                    : $"無法找到暫存器 {registerItem.Register.Name} 的 Peripheral");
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
                _logger.Information("[W] 寫入暫存器");
            }
            else
            {
                _logger.Information($"[W] 寫入 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
            }
            await _hardwareService.WriteRegisterAsync(address, value, token);
            await FlashLedAsync(LedrPort, LedrPin);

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
            _logger.Debug(ShouldHideRegisterDetails()
                ? "[W] 寫入暫存器已取消"
                : $"[W] 寫入暫存器 {registerItem.Register.Name} 已取消");
        }
        catch (Exception ex)
        {
            _logger.Exception(ShouldHideRegisterDetails()
                ? "寫入暫存器失敗"
                : $"寫入暫存器失敗: {registerItem.Register.Name}", ex);
            StatusMessage = $"寫入失敗: {ex.Message}";
        }
    }

    /// <summary>
    /// 找到 RegisterItemViewModel 對應的 Peripheral
    /// 使用 I2cAddressResolver 輔助類別
    /// </summary>
    private PeripheralModel? FindPeripheralForRegister(RegisterItemViewModel registerItem)
    {
        return _i2cAddressResolver.ExtractPeripheralFromSelection(registerItem, RegisterTree);
    }

    /// <summary>
    /// 取得目前選中項目所屬的 Peripheral 節點
    /// </summary>
    private RegisterItemViewModel? GetCurrentPeripheralNode()
    {
        return RegisterViewHelper.GetCurrentPeripheralNode(SelectedTreeItem);
    }

    /// <summary>
    /// 更新 I2C 設備地址（根據當前選中的周邊）
    /// </summary>
    /// <param name="peripheral">目標周邊（若為 null 則使用 General 周邊）</param>
    private void UpdateI2cDeviceAddressForPeripheral(PeripheralModel? peripheral)
    {
        RegisterViewHelper.UpdateI2cDeviceAddressForPeripheral(
            _hardwareService!,  // Checked by helper method
            _currentProtocol,
            peripheral,
            I2cDeviceAddress,
            RegisterTree,
            _i2cAddressResolver);
    }

    /// <summary>
    /// 根據位元大小計算十六進位顯示格式（委派給 RegisterViewHelper）
    /// </summary>
    private static string GetHexFormat(uint sizeInBits) => RegisterViewHelper.GetHexFormat(sizeInBits);

    /// <summary>
    /// 儲存暫存器定義為 JSON 檔案（可選擇儲存所有 devices 或只儲存當前 chip）
    /// 使用 JsonExportService 輔助服務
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
                string successMsg;
                if (saveAllDevices)
                {
                    successMsg = _jsonExportService.SaveAllDevicesToJson(
                        saveFileDialog.FileName,
                        _currentFilePath,
                        SelectedChip.Name,
                        RegisterTree);
                }
                else
                {
                    successMsg = _jsonExportService.SaveCurrentChipToJson(
                        saveFileDialog.FileName,
                        SelectedChip,
                        RegisterTree);
                }

                StatusMessage = successMsg;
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
    /// 將所有暫存器匯出為 CSV 檔案（位址和數值）
    /// 格式: Address,Value (Hex)
    /// </summary>
    [RelayCommand]
    public void DumpRegistersToCsv()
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
                StatusMessage = "沒有可匯出的暫存器資料";
                return;
            }

            // 選擇輸出的 CSV 檔案
            var saveFileDialog = new SaveFileDialog
            {
                Title = "匯出暫存器為 CSV",
                Filter = "CSV 檔案 (*.csv)|*.csv|所有檔案 (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
                FileName = $"{SelectedChip.Name}_registers_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (saveFileDialog.ShowDialog() != true)
                return;

            // 收集所有暫存器的位址、數值和大小（僅包含可見的周邊）
            var registerData = new List<(uint address, uint value, uint size)>();
            int skippedPeripherals = 0;

            foreach (var peripheralNode in RegisterTree)
            {
                if (peripheralNode.Peripheral == null)
                    continue;

                // 僅匯出可見的周邊
                if (!peripheralNode.IsVisible)
                {
                    skippedPeripherals++;
                    _logger.Debug($"[CSV Export] Skipping hidden peripheral: {peripheralNode.Peripheral.Name}");
                    continue;
                }

                uint baseAddress = peripheralNode.Peripheral.BaseAddress;

                foreach (var registerNode in peripheralNode.Children)
                {
                    if (registerNode.Type == RegisterItemViewModel.ItemType.Register && registerNode.Register != null)
                    {
                        uint address = baseAddress + registerNode.Register.AddressOffset;
                        uint value = registerNode.Register.Value;
                        uint size = registerNode.Register.Size;

                        registerData.Add((address, value, size));
                    }
                }
            }

            // 排序（按位址）
            registerData.Sort((a, b) => a.address.CompareTo(b.address));

            // 寫入 CSV 檔案
            using (var writer = new StreamWriter(saveFileDialog.FileName, false, Encoding.UTF8))
            {
                // 寫入標頭
                writer.WriteLine("Address,Value,Size");

                // 寫入資料
                foreach (var (address, value, size) in registerData)
                {
                    writer.WriteLine($"0x{address:X2},0x{value:X2},{size}");
                }
            }

            int totalRegisters = registerData.Count;
            int visiblePeripherals = RegisterTree.Count(p => p.IsVisible);
            int totalPeripherals = RegisterTree.Count;

            StatusMessage = $"已匯出 {totalRegisters} 個暫存器 ({visiblePeripherals}/{totalPeripherals} 個周邊) 到 {Path.GetFileName(saveFileDialog.FileName)}";
            _logger.Information($"[CSV Export] Exported {totalRegisters} registers from {visiblePeripherals} visible peripherals (skipped {skippedPeripherals} hidden) to {saveFileDialog.FileName}");

            string message = $"成功匯出 {totalRegisters} 個暫存器到：\n{saveFileDialog.FileName}\n\n" +
                           $"可見周邊: {visiblePeripherals}/{totalPeripherals}";

            if (skippedPeripherals > 0)
            {
                message += $"\n已跳過 {skippedPeripherals} 個隱藏的周邊";
            }

            CustomMessageBox.Show(
                message,
                "匯出成功",
                MsgBoxButton.OK,
                MsgBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusMessage = $"匯出 CSV 失敗: {ex.Message}";
            _logger.Exception("匯出 CSV 失敗", ex);
            CustomMessageBox.Show(
                $"匯出失敗：{ex.Message}",
                "錯誤",
                MsgBoxButton.OK,
                MsgBoxImage.Error);
        }
    }

    /// <summary>
    /// 將完整暫存器樹結構匯出為格式化文字檔案
    /// 包含每個欄位的位元資訊、值和存取權限
    /// </summary>
    [RelayCommand]
    public void DumpRegisterTreeStructure()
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
                StatusMessage = "沒有可匯出的暫存器資料";
                return;
            }

            var saveFileDialog = new SaveFileDialog
            {
                Title = "匯出暫存器樹結構",
                Filter = "Markdown 檔案 (*.md)|*.md|文字檔案 (*.txt)|*.txt|所有檔案 (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
                FileName = $"{SelectedChip.Name}_tree_dump_{DateTime.Now:yyyyMMdd_HHmmss}.md"
            };

            if (saveFileDialog.ShowDialog() != true)
                return;

            string text = BuildTreeStructureText();
            File.WriteAllText(saveFileDialog.FileName, text, Encoding.UTF8);

            int visiblePeripherals = RegisterTree.Count(p => p.IsVisible);
            int totalPeripherals = RegisterTree.Count;
            int totalRegisters = RegisterTree.Where(p => p.IsVisible).Sum(p => p.Children.Count);
            int totalFields = RegisterTree.Where(p => p.IsVisible).Sum(p => p.Children.Sum(r => r.Children.Count));

            StatusMessage = $"已匯出樹結構 ({visiblePeripherals} 周邊, {totalRegisters} 暫存器, {totalFields} 欄位) 到 {Path.GetFileName(saveFileDialog.FileName)}";
            _logger.Information($"[Tree Dump] Exported {totalRegisters} registers, {totalFields} fields from {visiblePeripherals} peripherals to {saveFileDialog.FileName}");

            string message = $"成功匯出暫存器樹結構到：\n{saveFileDialog.FileName}\n\n" +
                           $"周邊: {visiblePeripherals}/{totalPeripherals}\n" +
                           $"暫存器: {totalRegisters}\n" +
                           $"欄位: {totalFields}";

            CustomMessageBox.Show(
                message,
                "匯出成功",
                MsgBoxButton.OK,
                MsgBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusMessage = $"匯出樹結構失敗: {ex.Message}";
            _logger.Exception("匯出樹結構失敗", ex);
            CustomMessageBox.Show(
                $"匯出失敗：{ex.Message}",
                "錯誤",
                MsgBoxButton.OK,
                MsgBoxImage.Error);
        }
    }

    /// <summary>
    /// 建構暫存器樹結構的格式化文字
    /// </summary>
    private string BuildTreeStructureText()
    {
        var sb = new StringBuilder();
        string addressFormat = GetAddressHexFormat();
        string valueFormat = GetValueHexFormat();

        // Header
        sb.AppendLine($"# {SelectedChip!.Name} Register Tree Dump");
        sb.AppendLine();
        sb.AppendLine($"| Property | Value |");
        sb.AppendLine($"| --- | --- |");
        sb.AppendLine($"| Chip | {SelectedChip.Name} |");
        sb.AppendLine($"| Protocol | {SelectedChip.Protocol} |");
        sb.AppendLine($"| AddressSize | {SelectedChip.AddressSize} |");
        sb.AppendLine($"| ValueSize | {SelectedChip.ValueSize} |");
        sb.AppendLine($"| Dump Time | {DateTime.Now:yyyy-MM-dd HH:mm:ss} |");
        sb.AppendLine();

        int totalPeripherals = 0;
        int totalRegisters = 0;
        int totalFields = 0;

        foreach (var peripheralItem in RegisterTree)
        {
            if (!peripheralItem.IsVisible || peripheralItem.Peripheral == null)
                continue;

            var peripheral = peripheralItem.Peripheral;
            totalPeripherals++;

            // Peripheral section header
            string sectionHeader = $"## {peripheral.Name} (Base: 0x{peripheral.BaseAddress.ToString(addressFormat)}";
            if (!string.IsNullOrEmpty(peripheral.Tag))
                sectionHeader += $", Tag: {peripheral.Tag}";
            sectionHeader += $", CRC: 0x{peripheral.Crc:X4})";
            sb.AppendLine(sectionHeader);
            sb.AppendLine();

            // Markdown table header
            sb.AppendLine("| Address | Register | Field | Bits | Value |");
            sb.AppendLine("| --- | --- | --- | --- | --- |");

            foreach (var registerItem in peripheralItem.Children)
            {
                if (registerItem.Register == null)
                    continue;

                var register = registerItem.Register;
                uint address = peripheral.BaseAddress + register.AddressOffset;
                string addrStr = $"0x{address.ToString(addressFormat)}";
                string regName = register.Name;
                string valueStr = $"0x{register.Value.ToString(valueFormat)}";

                totalRegisters++;

                // Register row
                sb.AppendLine($"| {addrStr} | **{regName}** | *(register)* | | {valueStr} |");

                // Field rows
                foreach (var fieldItem in registerItem.Children)
                {
                    if (fieldItem.Field == null)
                        continue;

                    var field = fieldItem.Field;
                    totalFields++;

                    int bitHigh = field.BitOffset + field.BitWidth - 1;
                    string bitsStr = $"[{bitHigh}:{field.BitOffset}]";
                    string fieldValueStr = field.NumericValue.ToString();

                    sb.AppendLine($"| {addrStr} | {regName} | {field.Name} | {bitsStr} | {fieldValueStr} |");
                }
            }

            sb.AppendLine();
        }

        // Summary
        sb.AppendLine($"---");
        sb.AppendLine();
        sb.AppendLine($"**Summary:** {totalPeripherals} peripherals, {totalRegisters} registers, {totalFields} fields");

        return sb.ToString();
    }

    /// <summary>
    /// 取得位址的十六進位格式字串
    /// </summary>
    private string GetAddressHexFormat()
    {
        if (SelectedChip == null) return "X2";
        int hexDigits = (int)((SelectedChip.AddressSize + 3) / 4);
        return $"X{hexDigits}";
    }

    /// <summary>
    /// 取得數值的十六進位格式字串
    /// </summary>
    private string GetValueHexFormat()
    {
        if (SelectedChip == null) return "X2";
        int hexDigits = (int)((SelectedChip.ValueSize + 3) / 4);
        return $"X{hexDigits}";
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

        // MXXXX 晶片在非 PGM/Online 模式下僅更新 GUI，不發送硬體命令
        if (IsMxxxxHardwareBlocked())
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
            _logger.Debug(ShouldHideRegisterDetails()
                ? "[AutoWrite] 跳過: 硬體忙碌中"
                : $"[AutoWrite] 跳過 {register.Name}: 硬體忙碌中");
            return;
        }

        // 檢查是否為唯讀暫存器
        if (register.IsReadOnly && !AllowEditReadOnly)
        {
            _logger.Debug(ShouldHideRegisterDetails()
                ? "自動寫入取消: 唯讀暫存器"
                : $"自動寫入取消: {register.Name} 是唯讀暫存器");
            return;
        }

        // 【多視窗防重複寫入】嘗試獲取寫入鎖，若獲取失敗則表示其他視窗正在或已經寫入
        // 注意：必須在所有早期返回檢查之後才獲取鎖，避免鎖被提前釋放
        if (!register.TryAcquireWriteLock(_instanceId))
        {
            _logger.Debug(ShouldHideRegisterDetails()
                ? "[AutoWrite] 跳過: 其他視窗正在處理此寫入"
                : $"[AutoWrite] 跳過 {register.Name}: 其他視窗正在處理此寫入");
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
                _logger.Debug("[AutoWrite] 寫入暫存器");
            }
            else
            {
                _logger.Debug($"[AutoWrite] 寫入 0x{address.ToString(addressFormat)} = 0x{value.ToString(valueFormat)}");
            }
            await _hardwareService.WriteRegisterAsync(address, value);
            await FlashLedAsync(LedrPort, LedrPin);

            // 如果啟用自動驗證，寫入後讀取驗證
            if (AutoVerify)
            {
                await VerifyRegisterWrite(peripheral, register);
            }
        }
        catch (Exception ex)
        {
            if (ShouldHideRegisterDetails())
                _logger.Exception("自動寫入失敗", ex);
            else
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
                _logger.Information("[AutoVerify] 讀取暫存器以驗證寫入");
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
                    _logger.Information("[AutoVerify] 驗證成功");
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
                    _logger.Warning("[AutoVerify] 驗證失敗");
                }
                else
                {
                    _logger.Warning($"[AutoVerify] 驗證失敗: 寫入=0x{writtenValue.ToString(valueFormat)}, 讀回=0x{readbackValue.ToString(valueFormat)}");
                }
                StatusMessage = ShouldHideRegisterDetails()
                    ? "驗證失敗: 寫入值與讀回值不符"
                    : $"驗證失敗: {register.Name} 寫入值與讀回值不符";

                // 更新 Register 值為實際讀回的值（使用 SetValueFromHardware 避免觸發 AutoWrite）
                // 這會自動觸發 CheckValueChange()，將 ValueColor 設為紅色
                register.SetValueFromHardware(readbackValue);
            }
        }
        catch (Exception ex)
        {
            if (ShouldHideRegisterDetails())
                _logger.Exception("自動驗證失敗", ex);
            else
                _logger.Exception($"自動驗證失敗: {register.Name}", ex);
        }
    }

    /// <summary>
    /// 檢查是否應該隱藏暫存器位址和數值的日誌（僅適用於 MXXXX 晶片在 User Mode）
    /// </summary>
    private bool ShouldHideRegisterDetails()
    {
        // 檢查是否為 MXXXX 晶片（Tag 以 "M" 開頭）
        bool isMxxxxChip = SelectedChip?.Tag?.StartsWith("M", StringComparison.OrdinalIgnoreCase) == true;

        // 檢查是否為 User Mode
        bool isUserMode = _operationModeService.CurrentMode == OperationMode.UserMode;

        // 僅在 MXXXX 晶片 + User Mode 時隱藏
        return isMxxxxChip && isUserMode;
    }

    /// <summary>
    /// 檢查 MXXXX 晶片是否允許硬體讀寫操作。
    /// MXXXX 晶片僅在 Programming 或 Online 模式下允許硬體通訊，
    /// Exit 模式（閒置）下僅更新 GUI，不發送 UART 命令。
    /// 非 MXXXX 晶片不受此限制。
    /// </summary>
    private bool IsMxxxxHardwareBlocked()
    {
        // 非 MXXXX 晶片不受限制（Tag 以 "M" 開頭 = MXXXX 系列）
        if (SelectedChip?.Tag?.StartsWith("M", StringComparison.OrdinalIgnoreCase) != true)
            return false;

        return _mxxxxOperationService.CurrentMode == MxxxxOperationMode.Offline;
    }

    /// <summary>
    /// 遞迴設定 RegisterItemViewModel 及其子項目的隱私檢查回呼
    /// </summary>
    private void SetHideRegisterDetailsCallback(RegisterItemViewModel item)
    {
        item.ShouldHideRegisterDetails = ShouldHideRegisterDetails;
        foreach (var child in item.Children)
        {
            SetHideRegisterDetailsCallback(child);
        }
    }

    /// <summary>
    /// 設定硬體服務的隱私檢查回呼（MXXXX User Mode 隱藏位址和數值）
    /// </summary>
    private void SyncHardwareServicePrivacy()
    {
        // Only MXXXX instances may set the shared HideRegisterDetails flag.
        // Non-MXXXX instances must NOT overwrite with false (multi-instance safety).
        bool isMxxxxChip = SelectedChip?.Tag?.StartsWith("M", StringComparison.OrdinalIgnoreCase) == true;
        if (!isMxxxxChip) return;

        bool hide = _operationModeService.CurrentMode == OperationMode.UserMode;
        if (_hardwareService is UartOverHidService uartService)
        {
            uartService.HideRegisterDetails = hide;
        }
        _mxxxxOperationService.HideRegisterDetails = hide;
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

        _logger.Debug(ShouldHideRegisterDetails()
            ? "已發送 AddToTest 訊息"
            : $"已發送 AddToTest 訊息: {item.DisplayName}");
        StatusMessage = ShouldHideRegisterDetails()
            ? "已加入到測試視窗"
            : $"已加入 '{item.DisplayName}' 到測試視窗";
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
