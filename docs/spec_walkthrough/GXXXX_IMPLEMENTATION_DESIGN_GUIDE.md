# GXXXX 晶片家族實作設計指南

## 📋 文件概述

**目的**: 本文件為 GXXXX (G-series) 晶片家族的完整實作設計指南，提供給 AI 助理和開發者在程式碼變更後進行驗證檢查使用。

**目標受眾**: 開發者、AI 助理、程式碼審查者

**相關文件**:
- **使用者操作指南**: [GXXXX_USER_OPERATION_GUIDE.md](GXXXX_USER_OPERATION_GUIDE.md) - 配置說明、UI 操作、使用者故障排除
- **快速參考**: [GXXXX_QUICK_REFERENCE.md](GXXXX_QUICK_REFERENCE.md) - 程式碼模式速查表
- **使用者手冊**: [GXXXX_USER_MANUAL_ZH.md](../GXXXX_USER_MANUAL_ZH.md) - 完整的繁體中文使用手冊

**最後更新**: 2026-02-02
**維護者**: Bill Wang
**適用範圍**: GXXXX 系列（G8200、G8202L、G8202P）

> **Note**: 本文件專注於實作細節和架構模式。如需配置指南和操作說明，請參考 [GXXXX_USER_OPERATION_GUIDE.md](GXXXX_USER_OPERATION_GUIDE.md)。

---

## 🎯 目錄

1. [架構總覽](#架構總覽)
2. [核心架構模式 - OPT-2 Template Method](#核心架構模式---opt-2-template-method)
3. [GXXXX 家族 ViewModel 架構](#gxxxx-家族-viewmodel-架構)
4. [特定晶片 ViewModel 架構](#特定晶片-viewmodel-架構)
5. [多晶片模式實作](#多晶片模式實作)
6. [BackDoor 模式實作](#backdoor-模式實作)
7. [GPIO 控制實作](#gpio-控制實作)
8. [PEN 控制實作](#pen-控制實作)
9. [依賴注入配置](#依賴注入配置)
10. [XAML 資料綁定](#xaml-資料綁定)
11. [程式碼檢查清單](#程式碼檢查清單)
12. [常見錯誤與修正](#常見錯誤與修正)

---

## 架構總覽

### 類別繼承關係圖

```mermaid
classDiagram
    class ChipFamilyViewModelBase {
        <<abstract>>
        +string FamilyName*
        +RegisterViewViewModel RegisterView
        +ObservableCollection~ChipData~ AvailableChips
        +ChipData? SelectedChip
        +ISpecificChipViewModel? CurrentChip
        +InitializeAsync() Task
        #OnAfterChipsLoadedAsync() Task
        #OnSelectedChipChangedCoreAsync(chipData) Task
    }
    
    class GxxxxViewModel {
        +string FamilyName = "GXXXX"
        +bool IsMultiChipMode
        +ObservableCollection~MultiChipTabItem~ MultiChipTabs
        +int SelectedTabIndex
        +GpioPinViewModel? EnablePin
        +GpioPinViewModel? Io1Pin
        +GpioPinViewModel? Io2Pin
        +PenControlViewModel? PenControl
        +OpenRegisterCommand()
        +StartEnableLoopCommand()
        +StopEnableLoopCommand()
    }
    
    class SpecificChipViewModelBase {
        <<abstract>>
        +string ChipName*
        +RegisterViewViewModel? RegisterView
    }
    
    class G8202pViewModel {
        +string ChipName = "G8202P"
        +bool IsBackdoorControlsVisible
        +string BackDoorStatus
        +Brush BackDoorStatusColor
        +EnterBackDoorCommand()
        +ExitBackDoorCommand()
        +List~decimal~ Vpos1ItemList
        +int Vpos1Value
    }
    
    class G8202lViewModel {
        +string ChipName = "G8202L"
        +bool IsBackdoorControlsVisible
        +string BackDoorStatus
        +Brush BackDoorStatusColor
        +PatternGeneratorViewModel PatternGenerator
        +EnterBackDoorCommand()
        +ExitBackDoorCommand()
    }
    
    ChipFamilyViewModelBase <|-- GxxxxViewModel : 繼承
    SpecificChipViewModelBase <|-- G8202pViewModel : 繼承
    SpecificChipViewModelBase <|-- G8202lViewModel : 繼承
    GxxxxViewModel --> SpecificChipViewModelBase : CurrentChip
    GxxxxViewModel --> PenControlViewModel : PenControl
    GxxxxViewModel --> GpioPinViewModel : EnablePin/Io1Pin/Io2Pin
```

### 整體架構圖

```
MainViewModel
    ↓ (routes by chip family)
GxxxxViewModel (Family Level) ← 繼承 ChipFamilyViewModelBase
    ├─ CurrentChip: ISpecificChipViewModel
    │   ├─ G8202lViewModel ← 繼承 SpecificChipViewModelBase
    │   ├─ G8202pViewModel ← 繼承 SpecificChipViewModelBase
    │   └─ GenericSpecificChipViewModel ← 繼承 SpecificChipViewModelBase
    │
    ├─ Multi-Chip Mode Support
    │   ├─ IsMultiChipMode: bool
    │   ├─ MultiChipTabs: ObservableCollection<MultiChipTabItem>
    │   └─ SelectedTabIndex: int
    │
    ├─ GPIO Control
    │   ├─ EnablePin (PA4/ENA)
    │   ├─ Io1Pin (PA2/TX2)
    │   └─ Io2Pin (PA3/RX2)
    │
    └─ PEN Control
        └─ PenControlViewModel
```

### 依賴注入架構圖

```mermaid
graph TB
    subgraph "ViewModels"
        MainVM[MainViewModel]
        GxxxxVM[GxxxxViewModel]
        G8202pVM[G8202pViewModel]
        G8202lVM[G8202lViewModel]
        RegViewVM[RegisterViewViewModel]
    end
    
    subgraph "Services - Singleton"
        Logger[ILogger]
        I2C[II2cService]
        MCU[IMcuService]
        OpMode[IOperationModeService]
        ChipState[IChipStateService]
        ChipLoader[ChipDefinitionLoader]
    end
    
    MainVM --> Logger
    MainVM --> I2C
    MainVM --> OpMode
    
    GxxxxVM --> Logger
    GxxxxVM --> MCU
    GxxxxVM --> OpMode
    GxxxVM --> ChipState
    GxxxxVM --> ChipLoader
    GxxxxVM --> RegViewVM
    
    G8202pVM --> Logger
    G8202pVM --> I2C
    G8202pVM --> OpMode
    
    G8202lVM --> Logger
    G8202lVM --> I2C
    G8202lVM --> MCU
    G8202lVM --> OpMode
    
    RegViewVM --> Logger
    RegViewVM --> ChipState
    
    style MainVM fill:#e1f5ff
    style GxxxxVM fill:#e1f5ff
    style G8202pVM fill:#fff4e1
    style G8202lVM fill:#fff4e1
    style RegViewVM fill:#e1ffe1
```

### 關鍵檔案位置

| 類型 | 檔案路徑 |
|------|---------|
| **Family ViewModel** | `ViewModels/Families/GxxxxViewModel.cs` |
| **Specific ViewModels** | `ViewModels/G8202lViewModel.cs`<br/>`ViewModels/G8202pViewModel.cs` |
| **Base Classes** | `ViewModels/Base/ChipFamilyViewModelBase.cs`<br/>`ViewModels/Base/SpecificChipViewModelBase.cs` |
| **XAML Views** | 目前無 (未來可能在 `Views/Families/` 下) |
| **晶片定義** | `chips/GXXXX.json` |
| **GPIO 配置** | `configuration/gpio_config.json` |
| **DI 註冊** | `Services/Infrastructure/ServiceCollectionExtensions.cs` |

---

## 核心架構模式 - OPT-2 Template Method

### 設計原則

GXXXX 實作遵循 **OPT-2 Template Method Pattern**，這是專案的核心架構模式。

#### 基類職責 (ChipFamilyViewModelBase)

```csharp
public abstract class ChipFamilyViewModelBase : ObservableObject
{
    // 1. 抽象屬性 - 子類必須實作
    public abstract string FamilyName { get; }
    
    // 2. 共用流程 - InitializeAsync() (Template Method)
    public async Task InitializeAsync()
    {
        await LoadChipsFromJsonAsync();      // Step 1
        await OnAfterChipsLoadedAsync();     // Hook (可覆寫)
        // ...
    }
    
    // 3. Protected Hooks - 子類可選擇性覆寫
    protected virtual async Task OnAfterChipsLoadedAsync() { }
    protected virtual async Task OnSelectedChipChangedCoreAsync(ChipData chipData) { }
    
    // 4. 共用服務 - 所有子類可使用
    protected readonly IServiceProvider _serviceProvider;
    protected readonly RegisterViewViewModel _registerViewViewModel;
    // ...
}
```

#### 子類職責 (GxxxxViewModel)

```csharp
public partial class GxxxxViewModel : ChipFamilyViewModelBase
{
    // 1. 實作抽象屬性
    public override string FamilyName => "GXXXX";
    
    // 2. 注入額外的 Family-Specific 服務
    private readonly IMcuService _mcuService;  // GXXXX 專用
    
    public GxxxxViewModel(
        IServiceProvider serviceProvider,
        ChipDefinitionLoader chipDefinitionLoader,
        RegisterViewViewModel registerViewViewModel,
        IOperationModeService operationModeService,
        IChipStateService chipStateService,
        ILogger logger,
        IMcuService mcuService)  // 額外注入
        : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, 
               operationModeService, chipStateService, logger)
    {
        _mcuService = mcuService;
        InitializeGpio();  // Family-specific 初始化
    }
    
    // 3. 覆寫 Hooks 實作 Family-Specific 邏輯
    protected override async Task OnAfterChipsLoadedAsync()
    {
        // 檢查多晶片模式
        var settings = Models.SystemSettings.Load();
        if (settings.MultiChipView?.Enabled == true)
        {
            IsMultiChipMode = true;
            LoadMultiChipView(settings.MultiChipView.ChipNames);
            return;  // 跳過自動選擇
        }
        
        // 呼叫基類預設行為
        await base.OnAfterChipsLoadedAsync();
    }
    
    protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
    {
        // GXXXX-specific chip switching logic
        CurrentChip = ResolveSpecificViewModel(chipData.Name);
        await _registerViewViewModel.SelectChipByNameAsync(chipData.Name, FamilyName);
    }
}
```

### 關鍵 Hook 說明

| Hook 方法 | 呼叫時機 | 用途 | GxxxxViewModel 覆寫? |
|----------|---------|------|---------------------|
| `OnAfterChipsLoadedAsync()` | 晶片定義載入後 | 多晶片模式檢查、自動選擇邏輯 | ✅ 是 |
| `OnSelectedChipChangedCoreAsync()` | 晶片切換時 | Family-specific ViewModel 解析 | ✅ 是 |

### 為什麼使用 Template Method?

1. **統一流程**: 所有晶片家族遵循相同的初始化流程
2. **可擴展性**: 子類只需覆寫 Hook，不需重寫整個流程
3. **降低重複**: 共用邏輯在基類，Family-specific 邏輯在子類
4. **測試友善**: 可獨立測試基類流程和子類邏輯

**參考文件**: `docs/OPT2_README.md`, `docs/OPT2_TESTING_GUIDE.md`

### 初始化流程圖

```mermaid
sequenceDiagram
    participant Main as MainViewModel
    participant Gxxxx as GxxxxViewModel
    participant Base as ChipFamilyViewModelBase
    participant Loader as ChipDefinitionLoader
    participant Settings as SystemSettings
    
    Main->>Gxxxx: new GxxxxViewModel(services...)
    Gxxxx->>Gxxxx: InitializeGpio()
    Main->>Gxxxx: InitializeAsync()
    Gxxxx->>Base: InitializeAsync() [Template Method]
    Base->>Loader: LoadChipsFromJsonAsync("GXXXX")
    Loader-->>Base: List<ChipData>
    Base->>Gxxxx: OnAfterChipsLoadedAsync() [Hook]
    Gxxxx->>Settings: Load()
    Settings-->>Gxxxx: SystemSettings
    
    alt Multi-Chip Mode Enabled
        Gxxxx->>Gxxxx: IsMultiChipMode = true
        Gxxxx->>Gxxxx: LoadMultiChipView(chipNames)
        loop For each chip
            Gxxxx->>Gxxxx: ResolveSpecificViewModel(chipName)
            Gxxxx->>Gxxxx: Create Independent RegisterViewViewModel
            Gxxxx->>Gxxxx: SelectChipByNameAsync()
            Gxxxx->>Gxxxx: Add to MultiChipTabs
        end
    else Single-Chip Mode
        Gxxxx->>Base: base.OnAfterChipsLoadedAsync()
        Base->>Base: Auto-select first chip
        Base->>Gxxxx: OnSelectedChipChangedCoreAsync(chipData) [Hook]
        Gxxxx->>Gxxxx: ResolveSpecificViewModel(chipName)
        Gxxxx->>Gxxxx: CurrentChip = specificViewModel
    end
    
    Base-->>Main: Initialization Complete
```

---

## GXXXX 家族 ViewModel 架構

### 1. 基本結構

```csharp
public partial class GxxxxViewModel : ChipFamilyViewModelBase
{
    // ===== 1. 抽象屬性實作 =====
    public override string FamilyName => "GXXXX";
    
    // ===== 2. DI 注入服務 (Family-Specific) =====
    private readonly IMcuService _mcuService;
    
    // ===== 3. 多晶片模式支援 =====
    [ObservableProperty]
    private bool _isMultiChipMode;
    
    [ObservableProperty]
    private ObservableCollection<MultiChipTabItem> _multiChipTabs = new();
    
    [ObservableProperty]
    private int _selectedTabIndex = -1;
    
    // ===== 4. GPIO 控制屬性 =====
    [ObservableProperty]
    private GpioPinViewModel? _enablePin;
    
    [ObservableProperty]
    private GpioPinViewModel? _io1Pin;
    
    [ObservableProperty]
    private GpioPinViewModel? _io2Pin;
    
    // ===== 5. PEN 控制 =====
    [ObservableProperty]
    private PenControlViewModel? _penControl;
    
    [ObservableProperty]
    private bool _isPenEnabled = false;
    
    // ===== 6. GPIO Loop 控制 =====
    [ObservableProperty]
    private bool _isGpioLoopRepeat = false;
    
    [ObservableProperty]
    private int _enableHighTime = 1000;
    
    [ObservableProperty]
    private int _enableLowTime = 1000;
}
```

### 2. RegisterView 覆寫 (多晶片模式支援)

**重要**: GxxxxViewModel 覆寫了 `RegisterView` 屬性以支援多晶片模式：

```csharp
public override RegisterViewViewModel RegisterView
{
    get
    {
        if (IsMultiChipMode && SelectedTabIndex >= 0 && SelectedTabIndex < MultiChipTabs.Count)
        {
            // 多晶片模式：返回當前 Tab 的 RegisterView
            var vm = MultiChipTabs[SelectedTabIndex].ViewModel as SpecificChipViewModelBase;
            if (vm?.RegisterView is RegisterViewViewModel concreteVm)
            {
                return concreteVm;
            }
        }
        // 單晶片模式：返回共用的 RegisterView
        return _registerViewViewModel;
    }
}
```

**設計原因**:
- 多晶片模式下，每個 Tab 都有獨立的 RegisterView 實例
- 切換 Tab 時，`RegisterView` 屬性自動指向當前活躍的實例
- 確保 CRC 計算、暫存器操作都在正確的實例上執行

### 3. 建構子與初始化

```csharp
public GxxxxViewModel(
    IServiceProvider serviceProvider,
    ChipDefinitionLoader chipDefinitionLoader,
    RegisterViewViewModel registerViewViewModel,
    IOperationModeService operationModeService,
    IChipStateService chipStateService,
    ILogger logger,
    IMcuService mcuService)
    : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, 
           operationModeService, chipStateService, logger)
{
    _mcuService = mcuService;
    
    // 注意: 不再手動呼叫 InitializeFamily()
    // 改由 MainViewModel 呼叫 InitializeAsync()
    
    // 初始化 GPIO (從 configuration/gpio_config.json 讀取)
    InitializeGpio();
}

private void InitializeGpio()
{
    var gpioConfigs = Helpers.GpioConfigLoader.Load();
    
    // 1. ENA Pin (預設 PA4, Tag="ENA")
    var enaConfig = gpioConfigs.FirstOrDefault(g => 
        string.Equals(g.Tag, "ENA", StringComparison.OrdinalIgnoreCase));
    if (enaConfig != null)
    {
        EnablePin = new GpioPinViewModel(_mcuService, _logger)
        {
            Port = enaConfig.Port,
            Pin = enaConfig.Pin,
            Mode = enaConfig.Mode,
            Value = enaConfig.Value,
            Name = enaConfig.Name,
            Tag = enaConfig.Tag
        };
    }
    
    // 2. IO1 Pin (預設 PA2, Tag="IO1")
    // 3. IO2 Pin (預設 PA3, Tag="IO2")
    // ... (同理)
    
    // 4. 初始化 PEN Control ViewModel
    PenControl = new PenControlViewModel(Io1Pin, Io2Pin, _logger);
}
```

**檢查點**:
- [ ] 建構子參數包含 `IMcuService`（GXXXX 專用）
- [ ] 呼叫 `base()` 建構子傳遞所有基類參數
- [ ] 不要手動呼叫 `InitializeFamily()`（由 MainViewModel 呼叫 InitializeAsync）
- [ ] `InitializeGpio()` 在建構子中呼叫
- [ ] GPIO 配置從 `gpio_config.json` 讀取，支援動態配置

### 4. Hook 覆寫實作

#### OnAfterChipsLoadedAsync

```csharp
protected override async Task OnAfterChipsLoadedAsync()
{
    try
    {
        // 檢查是否啟用多晶片視圖
        var settings = Models.SystemSettings.Load();
        if (settings.MultiChipView?.Enabled == true && settings.MultiChipView.ChipNames.Any())
        {
            _logger.Information("[GXXXX] Multi-chip mode enabled, skipping auto-selection");
            IsMultiChipMode = true;
            LoadMultiChipView(settings.MultiChipView.ChipNames);
            return;  // 提前返回，跳過基類的自動選擇邏輯
        }
        else
        {
            IsMultiChipMode = false;
        }
    }
    catch (Exception ex)
    {
        _logger.Error($"[GXXXX] Failed to check multi-chip mode: {ex.Message}");
    }
    
    // 呼叫基類的預設行為（自動選擇第一個晶片）
    await base.OnAfterChipsLoadedAsync();
}
```

**檢查點**:
- [ ] 載入 `SystemSettings` 檢查多晶片模式
- [ ] 多晶片模式啟用時，呼叫 `LoadMultiChipView()` 並提前返回
- [ ] 單晶片模式時，呼叫 `base.OnAfterChipsLoadedAsync()` 執行自動選擇

#### OnSelectedChipChangedCoreAsync

```csharp
protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
{
    try
    {
        _logger.Information($"[GXXXX] Switching to chip: {chipData.Name}");
        
        // 1. Dispose 舊的 chip ViewModel
        if (CurrentChip is IDisposable disposable)
        {
            disposable.Dispose();
        }
        
        // 2. 解析 GXXXX-specific ViewModel
        CurrentChip = ResolveSpecificViewModel(chipData.Name);
        
        // 3. 注入 RegisterView
        if (CurrentChip is SpecificChipViewModelBase baseVm)
        {
            baseVm.RegisterView = _registerViewViewModel;
        }
        
        // 4. 選擇晶片定義到 RegisterView
        await _registerViewViewModel.SelectChipByNameAsync(chipData.Name, FamilyName);
        
        _logger.Debug($"[GXXXX] 晶片切換完成: {chipData.Name}");
    }
    catch (Exception ex)
    {
        _logger.Error($"[GXXXX] Failed to switch chip: {ex.Message}");
    }
}

private ISpecificChipViewModel ResolveSpecificViewModel(string chipName)
{
    return chipName.ToUpper() switch
    {
        "G8202L" => _serviceProvider.GetRequiredService<G8202lViewModel>(),
        "G8202P" => _serviceProvider.GetRequiredService<G8202pViewModel>(),
        _ => new GenericSpecificChipViewModel(chipName, _registerViewViewModel)
    };
}
```

**檢查點**:
- [ ] Dispose 舊的 chip ViewModel（避免記憶體洩漏）
- [ ] 使用 `ResolveSpecificViewModel()` 解析晶片名稱到 ViewModel
- [ ] 注入 `RegisterView` 到 Specific ViewModel
- [ ] 呼叫 `SelectChipByNameAsync()` 載入晶片定義
- [ ] 使用 DI 容器取得 Specific ViewModel 實例（G8202L, G8202P）
- [ ] 未知晶片使用 `GenericSpecificChipViewModel` 作為 fallback

---

## 特定晶片 ViewModel 架構

### 1. G8202pViewModel 結構

```csharp
public partial class G8202pViewModel : SpecificChipViewModelBase, IDisposable
{
    // ===== 1. 抽象屬性實作 =====
    public override string ChipName => "G8202P";
    
    // ===== 2. DI 注入服務 =====
    private readonly ILogger _logger;
    private readonly II2cService _i2cService;
    private readonly IOperationModeService _operationModeService;
    
    // ===== 3. BackDoor 控制屬性 =====
    [ObservableProperty]
    private bool _isBackdoorControlsVisible;
    
    [ObservableProperty]
    private string _backDoorStatus = "Unknown";
    
    [ObservableProperty]
    private Brush _backDoorStatusColor = Brushes.Gray;
    
    // ===== 4. 電壓控制屬性 (VPOS1, VPOS2, VPOS3, VNEG1, VNEG2, VNEG3) =====
    [ObservableProperty] private int _vpos1Value;
    [ObservableProperty] private List<decimal> _vpos1ItemList = new();
    private RegisterItemViewModel? _vpos1Lsb;
    private RegisterItemViewModel? _vpos1Msb;
    // ... (同理 VPOS2, VPOS3, VNEG1, VNEG2, VNEG3)
    
    // ===== 5. Fault Flag 監控 =====
    [ObservableProperty] private List<FieldModel> _faultFlagList = new();
    [ObservableProperty] private int _faultLoopValue;
    private bool _isMonitorFaultFlag;
    
    // ===== 6. PG Selection =====
    [ObservableProperty] private List<string> _pgSelItemList = new();
    [ObservableProperty] private int _pgSelValue;
    private RegisterItemViewModel? _pgSelReg;
    
    // ===== 7. 初始化守衛 =====
    private bool _isInitializing = false;
}
```

### 2. G8202lViewModel 結構

```csharp
public partial class G8202lViewModel : SpecificChipViewModelBase, IDisposable
{
    // ===== 1. 抽象屬性實作 =====
    public override string ChipName => "G8202L";
    
    // ===== 2. DI 注入服務 =====
    private readonly ILogger _logger;
    private readonly II2cService _i2cService;
    private readonly IMcuService _mcuService;  // G8202L 專用 (HV 控制)
    private readonly IOperationModeService _operationModeService;
    
    // ===== 3. BackDoor 控制屬性 =====
    [ObservableProperty]
    private bool _isBackdoorControlsVisible;
    
    [ObservableProperty]
    private string _backDoorStatus = "Unknown";
    
    [ObservableProperty]
    private Brush _backDoorStatusColor = Brushes.Gray;
    
    // ===== 4. Pattern Generator (BackDoor 模式專用) =====
    public PatternGeneratorViewModel PatternGenerator { get; }
}
```

### 3. 共同初始化模式

```csharp
public G8202pViewModel(ILogger logger, II2cService i2cService, IOperationModeService operationModeService)
{
    _logger = logger;
    _i2cService = i2cService;
    _operationModeService = operationModeService;
    
    // 根據 Operation Mode 決定 BackDoor 控制可見性
    IsBackdoorControlsVisible = _operationModeService.CurrentMode != Models.OperationMode.UserMode;
    _operationModeService.PropertyChanged += OnOperationModeChanged;
}

private void OnOperationModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
{
    if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
    {
        IsBackdoorControlsVisible = _operationModeService.CurrentMode != Models.OperationMode.UserMode;
    }
}

protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
{
    base.OnPropertyChanged(e);
    if (e.PropertyName == nameof(RegisterView))
    {
        InitializeBindings();  // RegisterView 注入後才初始化綁定
    }
}
```

**檢查點**:
- [ ] 建構子注入所有必要服務（`ILogger`, `II2cService`, `IMcuService`, `IOperationModeService`）
- [ ] 訂閱 `_operationModeService.PropertyChanged` 監聽模式變更
- [ ] 根據模式動態顯示/隱藏 BackDoor 控制項
- [ ] 監聽 `RegisterView` 屬性變更，在注入後初始化綁定

### 4. RegisterView 綁定初始化

```csharp
private void InitializeBindings()
{
    if (RegisterView == null) return;
    
    _isInitializing = true;  // 防止綁定初始化時觸發硬體寫入
    
    // 1. 查找暫存器
    _vpos1Lsb = FindRegisterItem(0x03);
    _vpos1Msb = FindRegisterItem(0x04);
    
    // 2. 計算下拉選單選項
    CalculateVpos1List();
    
    // 3. 同步初始值
    SyncVpos1FromRegisters();
    
    // 4. 訂閱暫存器變更
    if (_vpos1Lsb?.Register != null)
        _vpos1Lsb.Register.PropertyChanged += (s, e) => {
            if (e.PropertyName == nameof(RegisterModel.Value))
                SyncVpos1FromRegisters();
        };
    
    _isInitializing = false;
}

private RegisterItemViewModel? FindRegisterItem(uint address)
{
    if (RegisterView?.RegisterTree == null) return null;
    
    foreach (var peripheral in RegisterView.RegisterTree)
    {
        if (peripheral.Type != RegisterItemViewModel.ItemType.Peripheral) continue;
        
        foreach (var regItem in peripheral.Children)
        {
            if (regItem.Type == RegisterItemViewModel.ItemType.Register && regItem.Register != null)
            {
                uint regAddr = peripheral.Peripheral!.BaseAddress + regItem.Register.AddressOffset;
                if (regAddr == address) return regItem;
            }
        }
    }
    return null;
}
```

**檢查點**:
- [ ] 使用 `_isInitializing` 守衛防止初始化時觸發硬體寫入
- [ ] `FindRegisterItem()` 使用絕對位址查找（BaseAddress + AddressOffset）
- [ ] 同步初始值時不觸發 `PropertyChanged` 的副作用
- [ ] 訂閱暫存器變更以實現雙向綁定

---

## 多晶片模式實作

### 多晶片模式流程圖

```mermaid
flowchart TD
    Start([OnAfterChipsLoadedAsync]) --> CheckSettings{讀取 SystemSettings<br/>MultiChipView.Enabled?}
    
    CheckSettings -->|Yes| SetMode[IsMultiChipMode = true]
    CheckSettings -->|No| SingleMode[呼叫 base.OnAfterChipsLoadedAsync<br/>進入單晶片模式]
    
    SetMode --> LoadMulti[LoadMultiChipView<br/>chipNames]
    
    LoadMulti --> LoopStart{For each chipName}
    LoopStart -->|有晶片| FindChip[從 AvailableChips<br/>查找 ChipData]
    LoopStart -->|無晶片| Done([完成])
    
    FindChip --> Resolve[ResolveSpecificViewModel<br/>G8202L/G8202P]
    Resolve --> CreateRegView[建立獨立<br/>RegisterViewViewModel]
    CreateRegView --> SetIndependent[SetIndependentMode<br/>true]
    SetIndependent --> HideToolbar[HideChipSelection<br/>Toolbar]
    HideToolbar --> LoadChipDef[SelectChipByNameAsync<br/>預先載入晶片定義]
    LoadChipDef --> Inject[注入 RegisterView<br/>到 Specific ViewModel]
    Inject --> AddTab[建立 MultiChipTabItem<br/>加入 MultiChipTabs]
    AddTab --> LoopStart
    
    Done --> SelectFirst[SelectedTabIndex = 0<br/>選擇第一個 Tab]
    SingleMode --> End([結束])
    SelectFirst --> End
```

### 多晶片模式架構圖

```mermaid
graph TB
    subgraph "GxxxxViewModel"
        MultiMode{IsMultiChipMode}
        Tabs[MultiChipTabs<br/>ObservableCollection]
        SelectedIdx[SelectedTabIndex: int]
    end
    
    subgraph "Tab 1: G8202L"
        Tab1[MultiChipTabItem]
        VM1[G8202lViewModel]
        Reg1[RegisterViewViewModel<br/>Independent Mode]
    end
    
    subgraph "Tab 2: G8202P"
        Tab2[MultiChipTabItem]
        VM2[G8202pViewModel]
        Reg2[RegisterViewViewModel<br/>Independent Mode]
    end
    
    MultiMode -->|true| Tabs
    Tabs --> Tab1
    Tabs --> Tab2
    Tab1 --> VM1
    Tab2 --> VM2
    VM1 --> Reg1
    VM2 --> Reg2
    
    SelectedIdx -.->|切換時| Reg1
    SelectedIdx -.->|切換時| Reg2
    
    style MultiMode fill:#ffe1e1
    style Tabs fill:#e1f5ff
    style Tab1 fill:#fff4e1
    style Tab2 fill:#fff4e1
    style Reg1 fill:#e1ffe1
    style Reg2 fill:#e1ffe1
```

### 1. 多晶片模式啟用條件

```json
// configuration/system_settings.json
{
  "MultiChipView": {
    "Enabled": true,
    "ChipNames": ["G8202L", "G8202P"]
  }
}
```

### 2. LoadMultiChipView 實作

```csharp
private async void LoadMultiChipView(List<string> chipNames)
{
    MultiChipTabs.Clear();
    
    foreach (var chipName in chipNames)
    {
        var chipData = AvailableChips.FirstOrDefault(c =>
            c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
        
        if (chipData != null)
        {
            // 1. 解析 Specific ViewModel
            var viewModel = ResolveSpecificViewModel(chipName);
            
            // 2. 為每個 Tab 建立獨立的 RegisterViewViewModel
            var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
            independentRegisterView.SetIndependentMode(true);
            independentRegisterView.HideChipSelectionToolbar();
            
            // 3. 預先載入該晶片的定義
            await independentRegisterView.SelectChipByNameAsync(chipName, FamilyName);
            
            // 4. 注入到 Specific ViewModel
            if (viewModel is SpecificChipViewModelBase baseVm)
            {
                baseVm.RegisterView = independentRegisterView;
            }
            
            // 5. 建立 Tab Item
            var tabItem = new MultiChipTabItem
            {
                ChipName = chipName,
                ChipData = chipData,
                ViewModel = viewModel
            };
            MultiChipTabs.Add(tabItem);
        }
    }
    
    if (MultiChipTabs.Count > 0)
    {
        SelectedTabIndex = 0;  // 預設選擇第一個 Tab
    }
}
```

**檢查點**:
- [ ] 每個 Tab 都有獨立的 `RegisterViewViewModel` 實例
- [ ] 呼叫 `SetIndependentMode(true)` 禁用全域晶片同步
- [ ] 呼叫 `HideChipSelectionToolbar()` 隱藏晶片選擇工具列
- [ ] 預先載入晶片定義（`SelectChipByNameAsync`）
- [ ] 注入獨立的 RegisterView 到 Specific ViewModel
- [ ] 不使用快照機制（V1 使用快照，V2 使用多實例）

### 3. SelectedTabIndex 變更處理

```csharp
partial void OnSelectedTabIndexChanged(int value)
{
    if (IsMultiChipMode && value >= 0 && value < MultiChipTabs.Count)
    {
        var tab = MultiChipTabs[value];
        var address = tab.ChipData?.Address ?? "Unknown";
        
        _logger.Information($"[MultiChipView] Switched to tab: {tab.ChipName} (I2C Address: {address})");
        
        // 強制更新 CRC
        var vm = tab.ViewModel as SpecificChipViewModelBase;
        if (vm?.RegisterView is RegisterViewViewModel concreteVm)
        {
            concreteVm.UpdateChipCrc();
            _logger.Information($"[MultiChipView] Active RegisterView CRC: {concreteVm.ChipCrc} (File: {concreteVm.FileCrc})");
        }
        
        // 通知 RegisterView 屬性變更
        OnPropertyChanged(nameof(RegisterView));
    }
}
```

**檢查點**:
- [ ] 記錄 Tab 切換事件與 I2C 位址
- [ ] 強制更新 CRC（確保數值最新）
- [ ] 觸發 `RegisterView` 屬性變更通知

### 4. Open Register 按鈕實作

```csharp
[RelayCommand]
private async Task OpenRegister()
{
    if (IsMultiChipMode)
    {
        // 多晶片模式：只為當前 Tab 開啟視窗
        if (SelectedTabIndex >= 0 && SelectedTabIndex < MultiChipTabs.Count)
        {
            var selectedTab = MultiChipTabs[SelectedTabIndex];
            var chipName = selectedTab.ChipName;
            
            // 檢查是否已開啟
            if (_openRegisterWindows.TryGetValue(chipName, out var existingWindow) &&
                existingWindow.IsLoaded && !existingWindow.IsVisible)
            {
                _openRegisterWindows.Remove(chipName);
                existingWindow = null;
            }
            
            if (existingWindow != null)
            {
                // 視窗已存在，激活它
                if (existingWindow.WindowState == WindowState.Minimized)
                    existingWindow.WindowState = WindowState.Normal;
                existingWindow.Activate();
                existingWindow.Topmost = true;
                existingWindow.Topmost = false;
                existingWindow.Focus();
            }
            else
            {
                // 建立新視窗
                var viewModel = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
                viewModel.SetIndependentMode(true);
                await viewModel.SelectChipByNameAsync(chipName, FamilyName);
                
                var registerViewWindow = new Views.RegisterViewWindow(viewModel);
                registerViewWindow.Title = $"Register View - {chipName}";
                
                // 追蹤視窗
                registerViewWindow.Closed += (sender, args) =>
                {
                    _openRegisterWindows.Remove(chipName);
                };
                
                _openRegisterWindows[chipName] = registerViewWindow;
                registerViewWindow.Show();
            }
        }
    }
    else
    {
        // 單晶片模式：開啟共用視窗
        var registerViewWindow = _serviceProvider.GetService<Views.RegisterViewWindow>();
        if (registerViewWindow != null)
        {
            registerViewWindow.Show();
            registerViewWindow.Activate();
        }
    }
}
```

**檢查點**:
- [ ] 多晶片模式下，每個晶片只能開啟一個視窗
- [ ] 重複點擊時激活現有視窗，不開啟新視窗
- [ ] 視窗標題包含晶片名稱（`"Register View - {ChipName}"`）
- [ ] 使用 `_openRegisterWindows` 字典追蹤已開啟的視窗
- [ ] 視窗關閉時自動從追蹤清單中移除
- [ ] 獨立模式：禁用全域晶片同步

---

## BackDoor 模式實作

### BackDoor 模式流程比較圖

```mermaid
graph TB
    subgraph "G8202P (簡單序列)"
        P_Start([EnterBackDoor]) --> P_Addr[取得 I2C 位址<br/>0x48 7-bit]
        P_Addr --> P_Step1[Write 0xAB to 0xF0]
        P_Step1 --> P_Check1{ACK?}
        P_Check1 -->|No| P_Fail1[Status: NACK Step 1]
        P_Check1 -->|Yes| P_Delay1[Delay 50ms]
        P_Delay1 --> P_Step2[Write 0xBA to 0xF0]
        P_Step2 --> P_Check2{ACK?}
        P_Check2 -->|No| P_Fail2[Status: NACK Step 2]
        P_Check2 -->|Yes| P_Success[Status: BackDoor<br/>藍色]
        P_Fail1 --> P_End([結束])
        P_Fail2 --> P_End
        P_Success --> P_End
    end
    
    subgraph "G8202L (HV + 驗證序列)"
        L_Start([EnterBackDoor]) --> L_HV[啟用 HV 模式<br/>GPIO P1.2 = High]
        L_HV --> L_Try[try 區塊開始]
        L_Try --> L_Addr[取得 I2C 位址<br/>0x72 7-bit]
        L_Addr --> L_Step1[Write 0x0A to 0x80]
        L_Step1 --> L_Check1{ACK?}
        L_Check1 -->|No| L_Fail1[Status: NACK Step 1]
        L_Check1 -->|Yes| L_Delay1[Delay 50ms]
        L_Delay1 --> L_Step2[Write 0xCE to 0x81]
        L_Step2 --> L_Check2{ACK?}
        L_Check2 -->|No| L_Fail2[Status: NACK Step 2]
        L_Check2 -->|Yes| L_Delay2[Delay 50ms]
        L_Delay2 --> L_Read[Read 0x83<br/>保存原值]
        L_Read --> L_Write[Write 0xFF to 0x83]
        L_Write --> L_Verify[Read 0x83<br/>驗證 = 0xFF?]
        L_Verify --> L_CheckVer{驗證通過?}
        L_CheckVer -->|No| L_FailVer[Status: Verify Failed]
        L_CheckVer -->|Yes| L_Restore[Restore 原值 to 0x83]
        L_Restore --> L_Success[Status: BackDoor<br/>藍色]
        L_Fail1 --> L_Finally
        L_Fail2 --> L_Finally
        L_FailVer --> L_Finally
        L_Success --> L_Finally[finally 區塊<br/>GPIO P1.2 = Low<br/>關閉 HV 模式]
        L_Finally --> L_End([結束])
    end
    
    style P_Success fill:#e1f5ff
    style L_Success fill:#e1f5ff
    style P_Fail1 fill:#ffe1e1
    style P_Fail2 fill:#ffe1e1
    style L_Fail1 fill:#ffe1e1
    style L_Fail2 fill:#ffe1e1
    style L_FailVer fill:#ffe1e1
    style L_Finally fill:#fff4e1
```

### 1. G8202P BackDoor 實作

```csharp
[RelayCommand]
private async Task EnterBackDoor()
{
    try
    {
        _logger.Information("[G8202P] Entering BackDoor Mode...");
        byte deviceAddress = GetI2cAddress(0x48);  // 7-bit: 0x48 → 8-bit: 0x90
        byte targetRegister = 0xF0;
        
        // Step 1: Write 0xAB to 0xF0
        if (!await _i2cService.WriteBytesAsync(deviceAddress, targetRegister, new byte[] { 0xAB }))
        {
            UpdateStatus("NACK (Step 1)", Brushes.Red);
            return;
        }
        await Task.Delay(50);
        
        // Step 2: Write 0xBA to 0xF0
        if (!await _i2cService.WriteBytesAsync(deviceAddress, targetRegister, new byte[] { 0xBA }))
        {
            UpdateStatus("NACK (Step 2)", Brushes.Red);
            return;
        }
        
        UpdateStatus("BackDoor", Brushes.Blue);
    }
    catch (Exception ex)
    {
        _logger.Error(ex.Message);
        UpdateStatus("Error", Brushes.Red);
    }
}

[RelayCommand]
private async Task ExitBackDoor()
{
    try
    {
        _logger.Information("[G8202P] Exiting BackDoor Mode...");
        byte deviceAddress = GetI2cAddress(0x48);
        
        // Write 0x00 to 0xF0
        if (!await _i2cService.WriteBytesAsync(deviceAddress, 0xF0, new byte[] { 0x00 }))
        {
            UpdateStatus("NACK", Brushes.Red);
            return;
        }
        
        UpdateStatus("General", Brushes.Green);
    }
    catch (Exception ex)
    {
        _logger.Error(ex.Message);
        UpdateStatus("Error", Brushes.Red);
    }
}
```

**檢查點** (G8202P):
- [ ] 進入序列：`0xAB` → `0xBA` (寫入 0xF0)
- [ ] 退出序列：`0x00` (寫入 0xF0)
- [ ] 使用固定 I2C 位址（0x48, 7-bit）
- [ ] 不需要地址切換
- [ ] 不需要驗證步驟
- [ ] 狀態指示：藍色(BackDoor)、綠色(General)、紅色(Error/NACK)

### 2. G8202L BackDoor 實作

```csharp
[RelayCommand]
private async Task EnterBackDoor()
{
    try
    {
        _logger.Information("[G8202L] Entering BackDoor Mode...");
        
        // Step 1: Enable HV Mode (EN_PWR = High)
        _logger.Information("[G8202L] Setting EN_PWR = High");
        await _mcuService.SetGpioPinAsync(1, 2, 1);
        await Task.Delay(100);
        
        byte deviceAddress = GetI2cAddress(0x72);
        
        // Step 2: Write unlock sequence
        bool step1 = await _i2cService.WriteBytesAsync(deviceAddress, 0x80, new byte[] { 0x0A });
        if (!step1) { UpdateStatus("NACK (Step 1)", Brushes.Red); return; }
        
        await Task.Delay(50);
        
        bool step2 = await _i2cService.WriteBytesAsync(deviceAddress, 0x81, new byte[] { 0xCE });
        if (!step2) { UpdateStatus("NACK (Step 2)", Brushes.Red); return; }
        
        await Task.Delay(50);
        
        // Step 3: Verify read/write functionality (Register 0x83)
        // 3a. Read original value
        byte[] originalData = await _i2cService.ReadBytesAsync(deviceAddress, 0x83, 1);
        if (originalData == null || originalData.Length == 0)
        {
            UpdateStatus("Read Failed (Step 3a)", Brushes.Red);
            return;
        }
        byte originalValue = originalData[0];
        
        // 3b. Write 0xFF
        bool step3b = await _i2cService.WriteBytesAsync(deviceAddress, 0x83, new byte[] { 0xFF });
        if (!step3b) { UpdateStatus("NACK (Step 3b)", Brushes.Red); return; }
        
        // 3c. Read back and verify
        byte[] verifyData = await _i2cService.ReadBytesAsync(deviceAddress, 0x83, 1);
        bool verified = verifyData != null && verifyData.Length > 0 && verifyData[0] == 0xFF;
        
        // 3d. Restore original value
        bool restored = await _i2cService.WriteBytesAsync(deviceAddress, 0x83, new byte[] { originalValue });
        
        if (!verified) { UpdateStatus("Verify Failed", Brushes.Red); return; }
        if (!restored) { _logger.Warning("[G8202L] Could not restore original value of 0x83."); }
        
        UpdateStatus("BackDoor", Brushes.Blue);
        _logger.Information("[G8202L] Enter BackDoor Mode Success");
    }
    catch (Exception ex)
    {
        _logger.Error($"[G8202L] Enter BackDoor Exception: {ex.Message}");
        UpdateStatus("Error", Brushes.Red);
    }
    finally
    {
        // Ensure EN_PWR is set back to Low
        _logger.Information("[G8202L] Setting EN_PWR = Low");
        await _mcuService.SetGpioPinAsync(1, 2, 0);
    }
}

[RelayCommand]
private async Task ExitBackDoor()
{
    try
    {
        _logger.Information("[G8202L] Exiting BackDoor Mode...");
        byte deviceAddress = GetI2cAddress(0x72);
        
        // Write 0x00 to 0x80 (clear unlock sequence)
        bool result = await _i2cService.WriteBytesAsync(deviceAddress, 0x80, new byte[] { 0x00 });
        
        // Disable EN_PWR (HV Mode OFF)
        _logger.Information("[G8202L] Setting EN_PWR = Low");
        await _mcuService.SetGpioPinAsync(1, 2, 0);
        
        if (!result) { UpdateStatus("NACK", Brushes.Red); return; }
        
        UpdateStatus("General", Brushes.Green);
        _logger.Information("[G8202L] Exit BackDoor Mode Success");
    }
    catch (Exception ex)
    {
        _logger.Error($"[G8202L] Exit BackDoor Exception: {ex.Message}");
        UpdateStatus("Error", Brushes.Red);
    }
}
```

**檢查點** (G8202L):
- [ ] 進入序列：
  - 啟用 HV 模式（GPIO Port 1, Pin 2 = High）
  - 寫入解鎖序列（0x80: 0x0A, 0x81: 0xCE）
  - 驗證 0x83 讀寫功能（讀取原值 → 寫 0xFF → 驗證 → 恢復原值）
- [ ] 退出序列：
  - 寫入 0x00 到 0x80（清除解鎖序列）
  - 關閉 HV 模式（GPIO Port 1, Pin 2 = Low）
- [ ] 使用 `try...finally` 確保 HV 模式一定會關閉
- [ ] 驗證步驟失敗時立即返回並恢復 GPIO 狀態
- [ ] I2C 位址：0x72 (7-bit)

### 3. GetI2cAddress 輔助方法

```csharp
private byte GetI2cAddress(byte defaultAddress7Bit)
{
    if (RegisterView?.SelectedChip != null && !string.IsNullOrEmpty(RegisterView.SelectedChip.Address))
    {
        try
        {
            string addrStr = RegisterView.SelectedChip.Address.Replace("0x", "", StringComparison.OrdinalIgnoreCase);
            byte addr = Convert.ToByte(addrStr, 16);
            
            // Convert 7-bit to 8-bit if needed
            if (!RegisterView.SelectedChip.Is8BitAddress)
            {
                return (byte)(addr << 1);
            }
            return addr;
        }
        catch (Exception ex)
        {
            _logger.Warning($"Failed to parse chip address '{RegisterView.SelectedChip.Address}': {ex.Message}. Using default.");
        }
    }
    return (byte)(defaultAddress7Bit << 1);
}
```

**檢查點**:
- [ ] 從 `RegisterView.SelectedChip.Address` 讀取位址
- [ ] 根據 `Is8BitAddress` 決定是否轉換（7-bit → 8-bit）
- [ ] 解析失敗時使用預設位址
- [ ] 預設位址需要左移 1 位（7-bit → 8-bit）

---

## GPIO 控制實作

### 1. GPIO 配置載入

```csharp
private void InitializeGpio()
{
    var gpioConfigs = Helpers.GpioConfigLoader.Load();  // 從 gpio_config.json 載入
    
    // Helper: 根據 Tag 查找配置
    GpioConfigItem? FindConfig(string tag) =>
        gpioConfigs.FirstOrDefault(g => string.Equals(g.Tag, tag, StringComparison.OrdinalIgnoreCase));
    
    // 1. ENA Pin (預設 PA4)
    var enaConfig = FindConfig("ENA");
    if (enaConfig != null)
    {
        EnablePin = new GpioPinViewModel(_mcuService, _logger)
        {
            Port = enaConfig.Port,
            Pin = enaConfig.Pin,
            Mode = enaConfig.Mode,
            Value = enaConfig.Value,
            Name = enaConfig.Name,
            Tag = enaConfig.Tag
        };
        _logger.Information($"Initialized EnablePin from config: {enaConfig.Name} (Tag={enaConfig.Tag})");
    }
    else
    {
        _logger.Warning("Config for ENA not found. Using default PA4.");
        EnablePin = new GpioPinViewModel(_mcuService, _logger)
        {
            Port = 0, Pin = 4, Mode = 3, Value = false, Name = "ENA", Tag = "ENA"
        };
    }
    
    // 2. IO1 Pin (預設 PA2/TX2)
    var io1Config = FindConfig("IO1");
    if (io1Config != null)
    {
        Io1Pin = new GpioPinViewModel(_mcuService, _logger)
        {
            Port = io1Config.Port,
            Pin = io1Config.Pin,
            Mode = io1Config.Mode,
            Value = io1Config.Value,
            Name = io1Config.Name,
            Tag = io1Config.Tag
        };
    }
    // ... 同理 IO2 Pin
    
    // 3. 初始化 PEN Control
    PenControl = new PenControlViewModel(Io1Pin, Io2Pin, _logger);
    PenControl.Td1Duration = Td1Duration;
    PenControl.Td2Duration = Td2Duration;
}
```

**檢查點**:
- [ ] 從 `gpio_config.json` 動態載入配置
- [ ] 使用 Tag 查找配置（不依賴固定索引）
- [ ] 配置不存在時使用預設值並記錄警告
- [ ] 初始化 PEN Control 並注入 IO1/IO2 Pin

### 2. GPIO Enable Loop 實作

```csharp
[RelayCommand]
private async Task StartEnableLoopAsync()
{
    _gpioCts = new System.Threading.CancellationTokenSource();
    var ct = _gpioCts.Token;
    EnableLoopValue = 0;
    _logger.Information("Start GPIO Enable Loop");
    
    if (EnablePin == null)
    {
        _logger.Warning("EnablePin (PA4) not initialized");
        return;
    }
    
    var tasks = new List<Task>
    {
        // Task 1: 更新進度條
        Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                EnableLoopValue = (EnableLoopValue + 1) % 11;
                await Task.Delay(1000, ct);
            }
        }, ct),
        
        // Task 2: GPIO 切換邏輯
        Task.Run(async () =>
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    // High
                    EnablePin.Value = true;  // 自動觸發 WriteAsync
                    await Task.Delay(EnableHighTime, ct);
                    
                    // Low
                    EnablePin.Value = false;
                    
                    if (!IsGpioLoopRepeat)
                    {
                        _gpioCts?.Cancel();
                        break;
                    }
                    
                    await Task.Delay(EnableLowTime, ct);
                }
            }
            catch (OperationCanceledException)
            {
                // 正常取消
            }
        }, ct)
    };
    
    try
    {
        await Task.WhenAll(tasks);
    }
    catch (OperationCanceledException)
    {
        _logger.Information("GPIO Loop was canceled");
    }
    
    // 確保結束時為 LOW
    EnablePin.Value = false;
    EnableLoopValue = 0;
    _logger.Information("Stop GPIO Enable Loop");
}

[RelayCommand]
private void StopEnableLoop()
{
    _gpioCts?.Cancel();
}
```

**檢查點**:
- [ ] 使用 `CancellationTokenSource` 控制取消
- [ ] 兩個並行任務：進度條更新 + GPIO 切換
- [ ] `EnablePin.Value = true/false` 自動觸發硬體寫入（不需手動呼叫 WriteAsync）
- [ ] 單次模式：`IsGpioLoopRepeat = false` 時執行一次後停止
- [ ] 結束時確保 GPIO 狀態為 LOW
- [ ] 捕獲 `OperationCanceledException` 避免異常洩漏

---

## PEN 控制實作

### 1. PenControlViewModel 結構

```csharp
public class PenControlViewModel : ObservableObject
{
    private readonly GpioPinViewModel? _io1Pin;  // PA2/TX2
    private readonly GpioPinViewModel? _io2Pin;  // PA3/RX2
    private readonly ILogger? _logger;
    
    [ObservableProperty]
    private uint _td1Duration = 0u;  // Delay 1 (ms)
    
    [ObservableProperty]
    private uint _td2Duration = 0u;  // Delay 2 (ms)
    
    public async Task SetEnabledAsync(bool enabled)
    {
        if (enabled)
        {
            // Enable Sequence
            if (_io1Pin != null)
            {
                _io1Pin.Value = true;
                await Task.Delay((int)Td1Duration);
            }
            
            if (_io2Pin != null)
            {
                _io2Pin.Value = true;
                await Task.Delay((int)Td2Duration);
            }
        }
        else
        {
            // Disable Sequence
            if (_io2Pin != null)
            {
                _io2Pin.Value = false;
                await Task.Delay((int)Td2Duration);
            }
            
            if (_io1Pin != null)
            {
                _io1Pin.Value = false;
                await Task.Delay((int)Td1Duration);
            }
        }
    }
}
```

### 2. GxxxxViewModel 中的 PEN 控制

```csharp
[ObservableProperty]
private bool _isPenEnabled = false;

[ObservableProperty]
private uint _td1Duration = 0u;

[ObservableProperty]
private uint _td2Duration = 0u;

[ObservableProperty]
private PenControlViewModel? _penControl;

partial void OnIsPenEnabledChanged(bool value)
{
    // Fire and forget - UI binding triggers synchronously
    _ = ExecutePenControlAsync(value);
}

private async Task ExecutePenControlAsync(bool value)
{
    if (PenControl == null)
    {
        _logger?.Error("PEN control not initialized");
        return;
    }
    
    try
    {
        await PenControl.SetEnabledAsync(value);
    }
    catch (Exception ex)
    {
        _logger?.Error($"PEN operation failed: {ex.Message}");
    }
    
    // Force open console if needed
    ForceOpenConsole();
}

partial void OnTd1DurationChanged(uint value)
{
    _logger?.Information($"PEN Td1Duration changed: {value} ms");
    if (PenControl != null)
    {
        PenControl.Td1Duration = value;
    }
    ForceOpenConsole();
}

partial void OnTd2DurationChanged(uint value)
{
    _logger?.Information($"PEN Td2Duration changed: {value} ms");
    if (PenControl != null)
    {
        PenControl.Td2Duration = value;
    }
    ForceOpenConsole();
}

private void ForceOpenConsole()
{
    try
    {
        if (_serviceProvider != null)
        {
            var mainViewModel = _serviceProvider.GetService(typeof(MainViewModel)) as MainViewModel;
            if (mainViewModel?.OpenConsoleCommand?.CanExecute(null) == true)
            {
                mainViewModel.OpenConsoleCommand.Execute(null);
            }
        }
    }
    catch
    {
        // Ignore if cannot force open console
    }
}
```

**檢查點**:
- [ ] `PenControl` 使用 IO1/IO2 Pin (PA2/PA3)
- [ ] 啟用序列：IO1 High → 延遲 Td1 → IO2 High → 延遲 Td2
- [ ] 禁用序列：IO2 Low → 延遲 Td2 → IO1 Low → 延遲 Td1
- [ ] `OnIsPenEnabledChanged` 使用 `fire-and-forget` 模式執行非同步操作
- [ ] 延遲時間變更時自動同步到 `PenControl`
- [ ] 操作時自動開啟 Console 視窗以顯示日誌

---

## 依賴注入配置

### 1. ServiceCollectionExtensions.cs

```csharp
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // ===== Family ViewModels (Transient) =====
        services.AddTransient<ViewModels.Families.GxxxxViewModel>();
        
        // ===== Specific Chip ViewModels (Transient) =====
        services.AddTransient<ViewModels.G8202pViewModel>();
        services.AddTransient<ViewModels.G8202lViewModel>();
        
        // ===== Other ViewModels =====
        services.AddTransient<PatternGeneratorViewModel>();
        services.AddSingleton<RegisterViewViewModel>();
        
        // ===== Services =====
        services.AddSingleton<ILogger, SerilogLogger>();
        services.AddSingleton<II2cService, I2cOverHidService>();
        services.AddSingleton<IMcuService, McuService>();
        services.AddSingleton<IOperationModeService, OperationModeService>();
        services.AddSingleton<IChipStateService, ChipStateService>();
        services.AddSingleton<ChipDefinitionLoader>();
        
        // ===== Windows (Transient) =====
        services.AddTransient<Views.RegisterViewWindow>();
        services.AddTransient<Views.GpioControlWindow>();
        
        return services;
    }
}
```

**檢查點**:
- [ ] **Family ViewModel**: `GxxxxViewModel` 註冊為 `Transient`
- [ ] **Specific ViewModels**: `G8202pViewModel`, `G8202lViewModel` 註冊為 `Transient`
- [ ] **Base Classes**: 不註冊（抽象類別或基類）
- [ ] **RegisterViewViewModel**: 註冊為 `Singleton`（全域共用）
- [ ] **Services**: 註冊為 `Singleton`（全域單例）
- [ ] **Windows**: 註冊為 `Transient`（每次都建立新實例）
- [ ] 所有 ViewModel 和 Service 都使用介面注入

### 2. MainViewModel 中的 Family 路由

```csharp
private async Task RouteToChipFamilyAsync(string chipFamily)
{
    try
    {
        if (string.Equals(chipFamily, "M8322CA", StringComparison.OrdinalIgnoreCase))
        {
            CurrentFamilyViewModel = _serviceProvider.GetRequiredService<M8322caViewModel>();
        }
        else if (string.Equals(chipFamily, "GXXXX", StringComparison.OrdinalIgnoreCase))
        {
            CurrentFamilyViewModel = _serviceProvider.GetRequiredService<ViewModels.Families.GxxxxViewModel>();
        }
        else
        {
            _logger.Warning($"Unknown chip family: {chipFamily}");
            return;
        }
        
        // 初始化 Family ViewModel
        if (CurrentFamilyViewModel != null)
        {
            await CurrentFamilyViewModel.InitializeAsync();
        }
    }
    catch (Exception ex)
    {
        _logger.Error($"Failed to route to chip family {chipFamily}: {ex.Message}");
    }
}
```

**檢查點**:
- [ ] 使用 `_serviceProvider.GetRequiredService<>()` 取得 Family ViewModel
- [ ] 呼叫 `InitializeAsync()` 初始化（不是建構子）
- [ ] 路由邏輯在 `MainViewModel` 中，不在基類

---

## XAML 資料綁定

### 1. 多晶片模式 UI 結構

```xml
<!-- GxxxxView.xaml (假設存在) -->
<UserControl>
    <!-- 單晶片模式：顯示當前晶片 -->
    <ContentControl Content="{Binding CurrentChip}" 
                    Visibility="{Binding IsMultiChipMode, Converter={StaticResource BoolToVisibilityInverseConverter}}"/>
    
    <!-- 多晶片模式：顯示 TabControl -->
    <TabControl ItemsSource="{Binding MultiChipTabs}" 
                SelectedIndex="{Binding SelectedTabIndex}"
                Visibility="{Binding IsMultiChipMode, Converter={StaticResource BoolToVisibilityConverter}}">
        <TabControl.ItemTemplate>
            <DataTemplate>
                <TextBlock Text="{Binding ChipName}"/>
            </DataTemplate>
        </TabControl.ItemTemplate>
        <TabControl.ContentTemplate>
            <DataTemplate>
                <ContentControl Content="{Binding ViewModel}"/>
            </DataTemplate>
        </TabControl.ContentTemplate>
    </TabControl>
    
    <!-- 左側導航面板 -->
    <StackPanel>
        <!-- Open Register 按鈕 (僅多晶片模式顯示) -->
        <Button Content="Open Register" 
                Command="{Binding OpenRegisterCommand}"
                Visibility="{Binding IsMultiChipMode, Converter={StaticResource BoolToVisibilityConverter}}"/>
        
        <!-- GPIO 控制按鈕 -->
        <Button Content="GPIO Control" Command="{Binding OpenGpioControlCommand}"/>
    </StackPanel>
</UserControl>
```

### 2. GPIO 控制視窗綁定

```xml
<!-- GpioControlWindow.xaml -->
<Window DataContext="{Binding RelativeSource={RelativeSource Self}, Path=DataContext}">
    <!-- ENA Pin 控制 -->
    <GroupBox Header="Enable Pin (PA4)">
        <StackPanel>
            <CheckBox Content="Repeat" IsChecked="{Binding IsGpioLoopRepeat}"/>
            <TextBox Text="{Binding EnableHighTime, UpdateSourceTrigger=LostFocus}"/>
            <TextBox Text="{Binding EnableLowTime, UpdateSourceTrigger=LostFocus}"/>
            <Button Content="Start" Command="{Binding StartEnableLoopCommand}"/>
            <Button Content="Stop" Command="{Binding StopEnableLoopCommand}"/>
            <ProgressBar Value="{Binding EnableLoopValue}" Maximum="10"/>
        </StackPanel>
    </GroupBox>
    
    <!-- PEN 控制 -->
    <GroupBox Header="PEN Control (IO1/IO2)">
        <StackPanel>
            <CheckBox Content="Enable PEN" IsChecked="{Binding IsPenEnabled}"/>
            <TextBox Text="{Binding Td1Duration, UpdateSourceTrigger=LostFocus}"/>
            <TextBox Text="{Binding Td2Duration, UpdateSourceTrigger=LostFocus}"/>
        </StackPanel>
    </GroupBox>
</Window>
```

**檢查點**:
- [ ] 使用 `UpdateSourceTrigger=LostFocus` 綁定 TextBox（避免每次輸入都觸發）
- [ ] `DataContext` 設定為 `GxxxxViewModel`
- [ ] 多晶片模式使用 `Visibility` Converter 切換顯示
- [ ] `ProgressBar` 綁定到 `EnableLoopValue`（0-10）

### 3. Specific Chip 視圖綁定

```xml
<!-- G8202pView.xaml (假設存在) -->
<UserControl>
    <!-- BackDoor 控制 (僅 BackDoor/Engineering 模式顯示) -->
    <StackPanel Visibility="{Binding IsBackdoorControlsVisible, Converter={StaticResource BoolToVisibilityConverter}}">
        <Button Content="Enter BackDoor" Command="{Binding EnterBackDoorCommand}"/>
        <Button Content="Exit BackDoor" Command="{Binding ExitBackDoorCommand}"/>
        <TextBlock Text="{Binding BackDoorStatus}" 
                   Foreground="{Binding BackDoorStatusColor}"/>
    </StackPanel>
    
    <!-- 電壓控制 -->
    <GroupBox Header="VPOS1">
        <StackPanel>
            <ComboBox ItemsSource="{Binding Vpos1ItemList}" 
                      SelectedIndex="{Binding Vpos1Value}"/>
            <Button Content="Read" Command="{Binding ReadTwoBytesVoltageCommand}" 
                    CommandParameter="vpos1"/>
            <Button Content="Write" Command="{Binding WriteTwoBytesVoltageCommand}" 
                    CommandParameter="vpos1"/>
        </StackPanel>
    </GroupBox>
    
    <!-- Fault Flag 監控 -->
    <GroupBox Header="Fault Flags">
        <ItemsControl ItemsSource="{Binding FaultFlagList}">
            <ItemsControl.ItemTemplate>
                <DataTemplate>
                    <CheckBox Content="{Binding Name}" 
                              IsChecked="{Binding Value, Mode=OneWay}" 
                              IsEnabled="False"/>
                </DataTemplate>
            </ItemsControl.ItemTemplate>
        </ItemsControl>
        <Button Content="Read Once" Command="{Binding StartReadFaultCommand}" 
                CommandParameter="once"/>
        <Button Content="Monitor" Command="{Binding StartReadFaultCommand}" 
                CommandParameter="continuous"/>
        <Button Content="Stop" Command="{Binding StopReadFaultCommand}"/>
    </GroupBox>
</UserControl>
```

**檢查點**:
- [ ] BackDoor 控制綁定到 `IsBackdoorControlsVisible`（根據操作模式動態顯示）
- [ ] 狀態文字顏色綁定到 `BackDoorStatusColor`
- [ ] 電壓下拉選單綁定到 `ItemList` 和 `Value`
- [ ] Fault Flag 使用 `ItemsControl` 顯示，`IsEnabled="False"`（唯讀）
- [ ] 命令使用 `CommandParameter` 區分不同操作

---

## 程式碼檢查清單

### 架構檢查

- [ ] **繼承關係正確**
  - GxxxxViewModel 繼承 ChipFamilyViewModelBase
  - G8202pViewModel / G8202lViewModel 繼承 SpecificChipViewModelBase
  
- [ ] **抽象屬性實作**
  - GxxxxViewModel 實作 `FamilyName => "GXXXX"`
  - G8202pViewModel 實作 `ChipName => "G8202P"`
  - G8202lViewModel 實作 `ChipName => "G8202L"`
  
- [ ] **Hook 覆寫正確**
  - `OnAfterChipsLoadedAsync` 檢查多晶片模式
  - `OnSelectedChipChangedCoreAsync` 解析 Specific ViewModel
  - 呼叫 `base.` 方法（如需要）

### DI 配置檢查

- [ ] **註冊正確的 Lifetime**
  - Family ViewModel: `Transient`
  - Specific ViewModel: `Transient`
  - Services: `Singleton`
  - Windows: `Transient`
  
- [ ] **建構子注入**
  - 所有服務透過建構子注入
  - 呼叫 `base()` 傳遞基類參數
  - 不要在建構子中呼叫 `InitializeFamily()`

### 多晶片模式檢查

- [ ] **每個 Tab 有獨立 RegisterViewViewModel**
  - 呼叫 `SetIndependentMode(true)`
  - 呼叫 `HideChipSelectionToolbar()`
  - 預先載入晶片定義 (`SelectChipByNameAsync`)
  
- [ ] **RegisterView 屬性覆寫**
  - 多晶片模式返回當前 Tab 的 RegisterView
  - 單晶片模式返回共用的 RegisterView
  
- [ ] **SelectedTabIndex 變更處理**
  - 記錄 Tab 切換事件
  - 強制更新 CRC
  - 觸發 `RegisterView` 屬性變更通知
  
- [ ] **Open Register 按鈕**
  - 防止重複開啟視窗
  - 追蹤已開啟的視窗
  - 視窗關閉時清理追蹤

### BackDoor 模式檢查

- [ ] **G8202P**
  - 進入序列：0xAB → 0xBA (0xF0)
  - 退出序列：0x00 (0xF0)
  - 不使用 GPIO 控制
  - 不需要驗證步驟
  
- [ ] **G8202L**
  - 啟用 HV 模式（GPIO Port 1, Pin 2）
  - 解鎖序列：0x80: 0x0A, 0x81: 0xCE
  - 驗證 0x83 讀寫功能
  - 使用 `try...finally` 確保 HV 模式關閉
  
- [ ] **I2C 位址處理**
  - 從 `RegisterView.SelectedChip.Address` 讀取
  - 根據 `Is8BitAddress` 轉換（7-bit → 8-bit）
  - 解析失敗時使用預設位址

### GPIO 控制檢查

- [ ] **GPIO 配置載入**
  - 從 `gpio_config.json` 動態載入
  - 使用 Tag 查找配置
  - 配置不存在時使用預設值
  
- [ ] **GPIO Enable Loop**
  - 使用 `CancellationTokenSource` 控制取消
  - 兩個並行任務：進度條 + GPIO 切換
  - 結束時確保 GPIO 為 LOW
  - 捕獲 `OperationCanceledException`
  
- [ ] **PEN Control**
  - 使用 IO1/IO2 Pin
  - 正確的啟用/禁用序列
  - 延遲時間可設定
  - Fire-and-forget 執行模式

### XAML 綁定檢查

- [ ] **多晶片模式 UI**
  - 使用 `Visibility` Converter 切換顯示
  - TabControl 綁定到 `MultiChipTabs`
  - Open Register 按鈕僅多晶片模式顯示
  
- [ ] **TextBox 綁定**
  - 使用 `UpdateSourceTrigger=LostFocus`
  - 避免每次輸入都觸發變更
  
- [ ] **BackDoor 控制**
  - 根據 `IsBackdoorControlsVisible` 顯示
  - 狀態顏色綁定到 `BackDoorStatusColor`

### Dispose 檢查

- [ ] **Family ViewModel**
  - 呼叫 `base.Dispose()`
  - 清理視窗追蹤字典
  - 取消 GPIO Loop (CancellationTokenSource)
  
- [ ] **Specific ViewModel**
  - 取消訂閱 `_operationModeService.PropertyChanged`
  - 停止 Fault Flag 監控（G8202P）
  - 記錄 Dispose 日誌

---

## 常見錯誤與修正

### 錯誤 1: 手動呼叫 InitializeFamily()

**錯誤代碼**:
```csharp
public GxxxxViewModel(...)
    : base(...)
{
    InitializeFamily();  // ❌ 錯誤
}
```

**修正**:
```csharp
public GxxxxViewModel(...)
    : base(...)
{
    // ✅ 不要手動呼叫，由 MainViewModel 呼叫 InitializeAsync()
    InitializeGpio();  // 只初始化 Family-specific 的東西
}
```

**原因**: `InitializeFamily()` 已被 `InitializeAsync()` 取代（OPT-2 架構），由 MainViewModel 統一呼叫。

---

### 錯誤 2: 多晶片模式使用快照機制

**錯誤代碼**:
```csharp
// ❌ V1 使用快照機制（已廢棄）
var snapshot = CreateSnapshotForTab(chipName);
MultiChipTabs.Add(new MultiChipTabItem { RegisterSnapshot = snapshot });
```

**修正**:
```csharp
// ✅ V2 使用多實例機制
var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
independentRegisterView.SetIndependentMode(true);
await independentRegisterView.SelectChipByNameAsync(chipName, FamilyName);

if (viewModel is SpecificChipViewModelBase baseVm)
{
    baseVm.RegisterView = independentRegisterView;
}
```

**原因**: V2 架構每個 Tab 都有獨立的活體 ViewModel，不需要快照機制。

---

### 錯誤 3: BackDoor 模式未關閉 HV (G8202L)

**錯誤代碼**:
```csharp
// ❌ 沒有 finally 保護
private async Task EnterBackDoor()
{
    await _mcuService.SetGpioPinAsync(1, 2, 1);  // HV ON
    // ... 操作
    await _mcuService.SetGpioPinAsync(1, 2, 0);  // HV OFF
}
```

**修正**:
```csharp
// ✅ 使用 try...finally 確保一定會關閉
private async Task EnterBackDoor()
{
    try
    {
        await _mcuService.SetGpioPinAsync(1, 2, 1);
        // ... 操作
    }
    finally
    {
        await _mcuService.SetGpioPinAsync(1, 2, 0);  // 一定會執行
    }
}
```

**原因**: HV 模式長時間啟用可能損壞晶片，必須確保一定會關閉。

---

### 錯誤 4: 初始化時觸發硬體寫入

**錯誤代碼**:
```csharp
// ❌ 沒有守衛，初始化時會觸發硬體寫入
partial void OnVpos1ValueChanged(int value)
{
    _vpos1Lsb.Register.Value = ...;  // 立即觸發 WriteAsync
    _ = _vpos1Lsb.WriteRegisterCommand.ExecuteAsync(null);
}
```

**修正**:
```csharp
// ✅ 使用守衛防止初始化時寫入
private bool _isInitializing = false;

partial void OnVpos1ValueChanged(int value)
{
    _vpos1Lsb.Register.Value = ...;
    
    if (_isInitializing) return;  // 初始化時不寫入硬體
    
    _ = _vpos1Lsb.WriteRegisterCommand.ExecuteAsync(null);
}
```

**原因**: 初始化綁定時會觸發 `OnValueChanged`，造成不必要的硬體寫入。

---

### 錯誤 5: RegisterView 覆寫返回錯誤實例

**錯誤代碼**:
```csharp
// ❌ 總是返回基類的 RegisterView
public override RegisterViewViewModel RegisterView => _registerViewViewModel;
```

**修正**:
```csharp
// ✅ 多晶片模式返回當前 Tab 的 RegisterView
public override RegisterViewViewModel RegisterView
{
    get
    {
        if (IsMultiChipMode && SelectedTabIndex >= 0 && SelectedTabIndex < MultiChipTabs.Count)
        {
            var vm = MultiChipTabs[SelectedTabIndex].ViewModel as SpecificChipViewModelBase;
            if (vm?.RegisterView is RegisterViewViewModel concreteVm)
            {
                return concreteVm;
            }
        }
        return _registerViewViewModel;
    }
}
```

**原因**: 多晶片模式下需要返回當前活躍的 RegisterView，否則操作會在錯誤的實例上執行。

---

### 錯誤 6: 未呼叫 base.OnAfterChipsLoadedAsync()

**錯誤代碼**:
```csharp
// ❌ 單晶片模式時沒有呼叫基類方法
protected override async Task OnAfterChipsLoadedAsync()
{
    if (IsMultiChipMode)
    {
        LoadMultiChipView(...);
        return;
    }
    // 缺少 base 呼叫
}
```

**修正**:
```csharp
// ✅ 單晶片模式呼叫基類預設行為
protected override async Task OnAfterChipsLoadedAsync()
{
    if (IsMultiChipMode)
    {
        LoadMultiChipView(...);
        return;
    }
    
    await base.OnAfterChipsLoadedAsync();  // 執行自動選擇
}
```

**原因**: 單晶片模式需要基類的自動選擇邏輯。

---

## 變更後檢查步驟

### Step 1: 架構完整性檢查

執行以下命令確認檔案結構：

```bash
# 檢查 Family ViewModel 是否存在
ls ViewModels/Families/GxxxxViewModel.cs

# 檢查 Specific ViewModels 是否存在
ls ViewModels/G8202pViewModel.cs
ls ViewModels/G8202lViewModel.cs

# 檢查晶片定義檔
ls chips/GXXXX.json

# 檢查 GPIO 配置檔
ls configuration/gpio_config.json
```

### Step 2: 編譯檢查

```bash
dotnet build /warnaserror
```

確保無警告編譯通過。

### Step 3: 功能驗證清單

#### 單晶片模式
- [ ] 啟動應用程式，載入 GXXXX 家族
- [ ] 驗證自動選擇第一個晶片
- [ ] 驗證 RegisterView 正確顯示
- [ ] 驗證晶片切換功能

#### 多晶片模式
- [ ] 修改 `system_settings.json` 啟用多晶片模式
- [ ] 驗證 TabControl 正確顯示
- [ ] 驗證 Tab 切換功能
- [ ] 驗證每個 Tab 的 RegisterView 獨立運作
- [ ] 驗證 Open Register 按鈕功能
- [ ] 驗證視窗重複開啟防護

#### BackDoor 模式
- [ ] 驗證 G8202P 進入/退出 BackDoor 模式
- [ ] 驗證 G8202L 進入/退出 BackDoor 模式（HV 控制）
- [ ] 驗證狀態指示器（藍色/綠色/紅色）
- [ ] 驗證 BackDoor 控制項可見性（根據操作模式）

#### GPIO 控制
- [ ] 驗證 GPIO Enable Loop（單次/重複）
- [ ] 驗證 PEN Control 啟用/禁用
- [ ] 驗證延遲時間設定
- [ ] 驗證進度條動畫
- [ ] 驗證停止功能

#### Specific Chip 功能
- [ ] 驗證 G8202P 電壓控制（VPOS1/2/3, VNEG1/2/3）
- [ ] 驗證 G8202P Fault Flag 監控
- [ ] 驗證 G8202P PG Selection
- [ ] 驗證 G8202L Pattern Generator（BackDoor 模式）

### Step 4: 記憶體洩漏檢查

- [ ] 多次切換晶片，觀察記憶體使用量
- [ ] 多次開啟/關閉 Register View 視窗
- [ ] 啟動/停止 GPIO Loop 多次
- [ ] 進入/退出 BackDoor 模式多次

### Step 5: 日誌檢查

檢查日誌檔案，確認：

- [ ] 無 `NullReferenceException`
- [ ] 無 `ObjectDisposedException`
- [ ] 無 `InvalidOperationException`
- [ ] 多晶片模式切換日誌正確
- [ ] BackDoor 模式操作日誌完整

---

## 參考文件

### GXXXX 專屬文件
- **使用者操作指南**: `docs/spec_walkthrough/GXXXX_USER_OPERATION_GUIDE.md` - 配置、UI 操作、故障排除
- **快速參考**: `docs/spec_walkthrough/GXXXX_QUICK_REFERENCE.md` - 程式碼模式速查表
- **使用者手冊**: `docs/GXXXX_USER_MANUAL_ZH.md` - 完整繁體中文使用手冊
- **BackDoor 模式**: `docs/spec_walkthrough/GXXXX_BackDoorMode_Complete_Documentation.md`
- **多晶片暫存器操作**: `docs/spec_walkthrough/Gxxxx_multi-chip_register_operation guide.md` (已整合至 User Operation Guide)

### 架構文件
- **OPT-2 架構**: `docs/OPT2_README.md`
- **OPT-2 測試指南**: `docs/OPT2_TESTING_GUIDE.md`
- **專案總覽**: `README.md`
- **開發指南**: `CLAUDE.md`

### 配置檔案
- **GPIO 配置**: `configuration/gpio_config.json`
- **系統設定**: `appsettings.json` (根目錄)

---

**文件版本**: 2.0
**最後更新**: 2026-02-02
**作者**: Bill Wang
**審核狀態**: 已拆分為開發者專屬指南
