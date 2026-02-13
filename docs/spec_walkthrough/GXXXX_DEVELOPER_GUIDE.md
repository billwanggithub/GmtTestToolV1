# GXXXX 晶片家族開發者指南

## 📋 文件概述

**目的**: 本文件為 GXXXX (G-series) 晶片家族的**完整開發者指南**，整合了實作設計、程式碼模式速查表、及 BackDoor 模式技術深度文件。

> **整合說明**: 本文件整合了以下三份文件：
> - `GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md` — 架構設計、ViewModel、多晶片模式、DI、XAML
> - `GXXXX_QUICK_REFERENCE.md` — 30 秒檢查清單、程式碼模式、故障排除、設計原則
> - `GXXXX_BackDoorMode_Complete_Documentation.md` — BackDoor 技術深度文件、流程圖、時序分析

**目標受眾**: 開發者、AI 助理、程式碼審查者

**相關文件**:
- **使用者完整指南**: [GXXXX_USER_GUIDE.md](GXXXX_USER_GUIDE.md) - 配置說明、UI 操作、操作模式、使用者故障排除

**最後更新**: 2026-02-13
**文件版本**: 1.0
**維護者**: Bill Wang
**適用範圍**: GXXXX 系列（G8200、G8201、G8202L、G8202P、G8203）

> **Note**: 本文件專注於實作細節和架構模式。如需配置指南和操作說明，請參考 [GXXXX_USER_GUIDE.md](GXXXX_USER_GUIDE.md)。

---

## 🎯 目錄

### Part A: 架構與實作（原 Implementation Design Guide）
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

### Part B: 快速參考（原 Quick Reference）
13. [30 秒檢查清單](#30-秒檢查清單)
14. [常見程式碼模式](#常見程式碼模式)
15. [快速故障排除](#快速故障排除)
16. [關鍵設計原則](#關鍵設計原則)
17. [近期更新紀錄](#近期更新紀錄)

### Part C: BackDoor 技術深度文件（原 BackDoor Complete Documentation）
18. [BackDoor 快速參考](#backdoor-快速參考)
19. [G8200 BackDoor 詳細流程](#g8200-backdoor-詳細流程)
20. [G8202P BackDoor 詳細流程](#g8202p-backdoor-詳細流程)
21. [G8202L BackDoor 詳細流程](#g8202l-backdoor-詳細流程)
22. [BackDoor 使用範例](#backdoor-使用範例)
23. [BackDoor 性能與時序分析](#backdoor-性能與時序分析)
24. [BackDoor 安全注意事項](#backdoor-安全注意事項)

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
    
    class G8201ViewModel {
        +string ChipName = "G8201"
        +bool IsBackdoorControlsVisible
        +string BackDoorStatus
        +Brush BackDoorStatusColor
        +EnterBackDoorCommand()
        +ExitBackDoorCommand()
        +List~decimal~ Vpos1ItemList
        +int Vpos1Value
        +List~decimal~ Vgh1ItemList
        +int Vgh1Value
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
        +VddSettingsExpander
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

    class G8203ViewModel {
        +string ChipName = "G8203"
        +note: G8201 硬體變體，共用暫存器佈局
    }

    ChipFamilyViewModelBase <|-- GxxxxViewModel : 繼承
    SpecificChipViewModelBase <|-- G8201ViewModel : 繼承
    SpecificChipViewModelBase <|-- G8202pViewModel : 繼承
    SpecificChipViewModelBase <|-- G8202lViewModel : 繼承
    SpecificChipViewModelBase <|-- G8203ViewModel : 繼承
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
    │   ├─ G8201ViewModel ← 繼承 SpecificChipViewModelBase (VGH/VGL 高壓控制)
    │   ├─ G8202lViewModel ← 繼承 SpecificChipViewModelBase (Pattern Generator)
    │   ├─ G8202pViewModel ← 繼承 SpecificChipViewModelBase (VDD Settings)
    │   ├─ G8203ViewModel ← 繼承 SpecificChipViewModelBase (G8201 硬體變體)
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
        G8201VM[G8201ViewModel]
        G8202pVM[G8202pViewModel]
        G8202lVM[G8202lViewModel]
        G8203VM[G8203ViewModel]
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
    GxxxxVM --> ChipState
    GxxxxVM --> ChipLoader
    GxxxxVM --> RegViewVM

    G8201VM --> Logger
    G8201VM --> I2C
    G8201VM --> OpMode

    G8202pVM --> Logger
    G8202pVM --> I2C
    G8202pVM --> OpMode

    G8202lVM --> Logger
    G8202lVM --> I2C
    G8202lVM --> MCU
    G8202lVM --> OpMode

    G8203VM --> Logger
    G8203VM --> I2C
    G8203VM --> OpMode

    RegViewVM --> Logger
    RegViewVM --> ChipState

    style MainVM fill:#e1f5ff
    style GxxxxVM fill:#e1f5ff
    style G8201VM fill:#fff4e1
    style G8202pVM fill:#fff4e1
    style G8202lVM fill:#fff4e1
    style G8203VM fill:#fff4e1
    style RegViewVM fill:#e1ffe1
```

### 關鍵檔案位置

| 類型 | 檔案路徑 |
|------|---------|
| **Family ViewModel** | `ViewModels/Families/GxxxxViewModel.cs` |
| **Specific ViewModels** | `ViewModels/G8201ViewModel.cs`<br/>`ViewModels/G8202lViewModel.cs`<br/>`ViewModels/G8202pViewModel.cs`<br/>`ViewModels/G8203ViewModel.cs` |
| **Base Classes** | `ViewModels/Base/ChipFamilyViewModelBase.cs`<br/>`ViewModels/Base/SpecificChipViewModelBase.cs` |
| **XAML Views** | 目前無 (未來可能在 `Views/Families/` 下) |
| **晶片定義** | `chips/GXXXX.json` |
| **GPIO 配置** | `configuration/gpioconfig_gxxxx.json` |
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
        "G8201" => _serviceProvider.GetRequiredService<G8201ViewModel>(),
        "G8202L" => _serviceProvider.GetRequiredService<G8202lViewModel>(),
        "G8202P" => _serviceProvider.GetRequiredService<G8202pViewModel>(),
        "G8203" => _serviceProvider.GetRequiredService<G8203ViewModel>(),
        _ => new GenericSpecificChipViewModel(chipName, _registerViewViewModel)
    };
}
```

**檢查點**:
- [ ] Dispose 舊的 chip ViewModel（避免記憶體洩漏）
- [ ] 使用 `ResolveSpecificViewModel()` 解析晶片名稱到 ViewModel
- [ ] 注入 `RegisterView` 到 Specific ViewModel
- [ ] 呼叫 `SelectChipByNameAsync()` 載入晶片定義
- [ ] 使用 DI 容器取得 Specific ViewModel 實例（G8201, G8202L, G8202P, G8203）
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

### 3. G8201ViewModel 結構

```csharp
public partial class G8201ViewModel : SpecificChipViewModelBase, IDisposable
{
    // ===== 1. 抽象屬性實作 =====
    public override string ChipName => "G8201";

    // ===== 2. DI 注入服務 =====
    private readonly ILogger _logger;
    private readonly II2cService _i2cService;
    private readonly IOperationModeService _operationModeService;

    // ===== 3. BackDoor 控制屬性 (同 G8202P：0xAB→0xBA 序列) =====
    [ObservableProperty]
    private bool _isBackdoorControlsVisible;

    [ObservableProperty]
    private string _backDoorStatus = "Unknown";

    [ObservableProperty]
    private Brush _backDoorStatusColor = Brushes.Gray;

    // ===== 4. 電壓控制 (VPOS/VNEG + VGH/VGL) =====
    // 8 通道：VPOS1/2/3, VNEG1/2/3, VGH1, VGL1
    // VGH/VGL 使用 1-bit LSB（512 steps）
    [ObservableProperty] private int _vpos1Value;
    [ObservableProperty] private List<decimal> _vpos1ItemList = new();
    [ObservableProperty] private int _vgh1Value;
    [ObservableProperty] private List<decimal> _vgh1ItemList = new();
    // ... (同理其他通道)

    // ===== 5. Fault Flag 監控 =====
    [ObservableProperty] private List<FieldModel> _faultFlagList = new();

    // ===== 6. 初始化守衛 =====
    private bool _isInitializing = false;
}
```

**G8201 與 G8202P 的差異**:
- G8201 額外有 **VGH/VGL 高壓控制**（1-bit LSB，512 steps）
- G8201 使用相同的 BackDoor 序列（0xAB→0xBA on 0xF0）
- G8201 有 8 個電壓通道（vs G8202P 的 6 個）

### 4. G8203ViewModel 結構

```csharp
public partial class G8203ViewModel : SpecificChipViewModelBase, IDisposable
{
    // G8203 是 G8201 的硬體變體，共用相同的暫存器佈局
    public override string ChipName => "G8203";

    // 與 G8201 相同的服務注入和功能
    // BackDoor 序列：0xAB→0xBA on 0xF0（同 G8201/G8202P）
    // 電壓控制：VPOS/VNEG + VGH/VGL（同 G8201）
}
```

### 5. 共同初始化模式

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
    
    FindChip --> Resolve[ResolveSpecificViewModel<br/>G8201/G8202L/G8202P/G8203]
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
    
    subgraph "Tab 1: G8201"
        Tab1[MultiChipTabItem]
        VM1[G8201ViewModel]
        Reg1[RegisterViewViewModel<br/>Independent Mode]
    end

    subgraph "Tab 2: G8203"
        Tab2[MultiChipTabItem]
        VM2[G8203ViewModel]
        Reg2[RegisterViewViewModel<br/>Independent Mode]
    end

    subgraph "Tab 3: G8202P"
        Tab3[MultiChipTabItem]
        VM3[G8202pViewModel]
        Reg3[RegisterViewViewModel<br/>Independent Mode]
    end

    subgraph "Tab 4: G8202L"
        Tab4[MultiChipTabItem]
        VM4[G8202lViewModel]
        Reg4[RegisterViewViewModel<br/>Independent Mode]
    end

    MultiMode -->|true| Tabs
    Tabs --> Tab1
    Tabs --> Tab2
    Tabs --> Tab3
    Tabs --> Tab4
    Tab1 --> VM1
    Tab2 --> VM2
    Tab3 --> VM3
    Tab4 --> VM4
    VM1 --> Reg1
    VM2 --> Reg2
    VM3 --> Reg3
    VM4 --> Reg4

    SelectedIdx -.->|切換時| Reg1
    SelectedIdx -.->|切換時| Reg2
    SelectedIdx -.->|切換時| Reg3
    SelectedIdx -.->|切換時| Reg4

    style MultiMode fill:#ffe1e1
    style Tabs fill:#e1f5ff
    style Tab1 fill:#fff4e1
    style Tab2 fill:#fff4e1
    style Tab3 fill:#fff4e1
    style Tab4 fill:#fff4e1
    style Reg1 fill:#e1ffe1
    style Reg2 fill:#e1ffe1
    style Reg3 fill:#e1ffe1
    style Reg4 fill:#e1ffe1
```

### 1. 多晶片模式啟用條件

```json
// appsettings.json (或 appsettings_gxxxx.json 範本)
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": [
      "G8201:0x48",
      "G8203:0x48",
      "G8202P:0x48",
      "G8202L:0x72"
    ]
  }
}
```

**I2C 位址覆寫格式**: 每個 chipName 支援 `"ChipName:0xAddress"` 格式（7-bit hex），由 `ChipNameParser.Parse()` 解析。不帶位址後綴時使用 `chips/GXXXX.json` 中的預設位址。

### 2. LoadMultiChipView 實作

```csharp
private async Task LoadMultiChipViewAsync(List<string> chipNames)
{
    MultiChipTabs.Clear();

    // 預先載入 GXXXX.json 晶片定義（所有 Tab 共用，減少 83% 檔案 I/O）
    var preloadedChips = await PreloadChipDefinitionsAsync();

    foreach (var entry in chipNames)
    {
        // 解析 "ChipName:0xAddress" 格式
        var (chipName, addressOverride7Bit) = ChipNameParser.Parse(entry);

        var chipData = AvailableChips.FirstOrDefault(c =>
            c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));

        if (chipData != null)
        {
            // 1. 解析 Specific ViewModel
            var viewModel = ResolveSpecificViewModel(chipName);

            // 2. 為每個 Tab 建立獨立的 RegisterViewViewModel
            var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
            independentRegisterView.SetIndependentMode(true);
            independentRegisterView.SetGxxxxMultiChipMode(true);
            independentRegisterView.HideChipSelectionToolbar();

            // 3. 設定 I2C 位址覆寫（如有指定）
            if (addressOverride7Bit.HasValue)
                independentRegisterView.SetI2cAddressOverride(addressOverride7Bit.Value);

            // 4. 預先載入該晶片的定義
            await independentRegisterView.SelectChipByNameAsync(chipName, FamilyName);

            // 5. 注入到 Specific ViewModel
            if (viewModel is SpecificChipViewModelBase baseVm)
            {
                baseVm.RegisterView = independentRegisterView;
            }

            // 6. 建立 Tab Item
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
- [ ] 使用 `ChipNameParser.Parse()` 解析 `"ChipName:0xAddress"` 格式
- [ ] 使用 `PreloadChipDefinitionsAsync()` 預先載入晶片定義（避免重複 I/O）
- [ ] 每個 Tab 都有獨立的 `RegisterViewViewModel` 實例
- [ ] 呼叫 `SetIndependentMode(true)` 禁用全域晶片同步
- [ ] 呼叫 `SetGxxxxMultiChipMode(true)` 啟用多晶片模式特殊行為
- [ ] 呼叫 `HideChipSelectionToolbar()` 隱藏晶片選擇工具列
- [ ] 有位址覆寫時呼叫 `SetI2cAddressOverride()`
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
    subgraph "G8201 / G8202P / G8203 (簡單序列)"
        P_Start([EnterBackDoor]) --> P_Addr[取得 I2C 位址<br/>from GetI2cAddress]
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
        L_Try --> L_Addr[取得 I2C 位址<br/>from GetI2cAddress]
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

**檢查點** (G8202P / G8201 / G8203):
- [ ] 進入序列：`0xAB` → `0xBA` (寫入 0xF0)
- [ ] 退出序列：`0x00` (寫入 0xF0)
- [ ] 使用 `GetI2cAddress()` 讀取當前 Tab 的 I2C 位址（不再硬編碼）
- [ ] G8201/G8203 使用相同的 BackDoor 序列
- [ ] 不需要 GPIO 控制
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

**重要變更 (2026-02-12)**: BackDoor 命令現在使用 `RegisterViewViewModel.I2cDeviceAddress` 動態讀取當前 Tab 的 I2C 位址，不再使用硬編碼常數。這確保了多晶片模式下每個 Tab 使用正確的位址（包括工具列手動修改和 `appsettings.json` 位址覆寫）。

```csharp
private byte GetI2cAddress(byte defaultAddress7Bit)
{
    // 優先從 RegisterView 的 I2cDeviceAddress 讀取（支援工具列編輯和位址覆寫）
    if (RegisterView is RegisterViewViewModel regView && !string.IsNullOrEmpty(regView.I2cAddressDisplay))
    {
        try
        {
            string addrStr = regView.I2cAddressDisplay.Replace("0x", "", StringComparison.OrdinalIgnoreCase);
            byte addr = Convert.ToByte(addrStr, 16);
            return (byte)(addr << 1);  // 7-bit → 8-bit
        }
        catch { /* fallback to SelectedChip.Address */ }
    }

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
- [ ] 優先從 `RegisterView.I2cAddressDisplay` 讀取（支援工具列編輯）
- [ ] 回退到 `RegisterView.SelectedChip.Address`
- [ ] 根據 `Is8BitAddress` 決定是否轉換（7-bit → 8-bit）
- [ ] 解析失敗時使用預設位址
- [ ] 預設位址需要左移 1 位（7-bit → 8-bit）
- [ ] 多晶片模式下每個 Tab 的 BackDoor 使用該 Tab 的獨立 I2C 位址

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
        services.AddTransient<ViewModels.G8201ViewModel>();
        services.AddTransient<ViewModels.G8202pViewModel>();
        services.AddTransient<ViewModels.G8202lViewModel>();
        services.AddTransient<ViewModels.G8203ViewModel>();
        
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
- [ ] **Specific ViewModels**: `G8201ViewModel`, `G8202pViewModel`, `G8202lViewModel`, `G8203ViewModel` 註冊為 `Transient`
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
  - G8201ViewModel / G8202pViewModel / G8202lViewModel / G8203ViewModel 繼承 SpecificChipViewModelBase

- [ ] **抽象屬性實作**
  - GxxxxViewModel 實作 `FamilyName => "GXXXX"`
  - G8201ViewModel 實作 `ChipName => "G8201"`
  - G8202pViewModel 實作 `ChipName => "G8202P"`
  - G8202lViewModel 實作 `ChipName => "G8202L"`
  - G8203ViewModel 實作 `ChipName => "G8203"`
  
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
  - 使用 `ChipNameParser.Parse()` 解析 `"ChipName:0xAddress"` 格式
  - 呼叫 `SetIndependentMode(true)`
  - 呼叫 `SetGxxxxMultiChipMode(true)`
  - 呼叫 `HideChipSelectionToolbar()`
  - 有位址覆寫時呼叫 `SetI2cAddressOverride()`
  - 使用 `PreloadChipDefinitionsAsync()` 預先載入晶片定義（共用）
  - 預先載入該 Tab 的晶片定義 (`SelectChipByNameAsync`)
  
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

- [ ] **G8201 / G8202P / G8203**（簡單序列，相同實作）
  - 進入序列：0xAB → 0xBA (0xF0)
  - 退出序列：0x00 (0xF0)
  - 不使用 GPIO 控制
  - 不需要驗證步驟

- [ ] **G8202L**（HV + 驗證序列）
  - 啟用 HV 模式（GPIO Port 1, Pin 2）
  - 解鎖序列：0x80: 0x0A, 0x81: 0xCE
  - 驗證 0x83 讀寫功能
  - 使用 `try...finally` 確保 HV 模式關閉

- [ ] **I2C 位址處理**
  - 優先從 `RegisterView.I2cAddressDisplay` 讀取（支援工具列編輯和位址覆寫）
  - 回退到 `RegisterView.SelectedChip.Address`
  - 根據 `Is8BitAddress` 轉換（7-bit → 8-bit）
  - 解析失敗時使用預設位址
  - 多晶片模式下使用各 Tab 獨立的 I2C 位址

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
ls ViewModels/G8201ViewModel.cs
ls ViewModels/G8202pViewModel.cs
ls ViewModels/G8202lViewModel.cs
ls ViewModels/G8203ViewModel.cs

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
- [ ] 修改 `appsettings.json` 啟用多晶片模式（支援 `"ChipName:0xAddress"` 格式）
- [ ] 驗證 TabControl 正確顯示
- [ ] 驗證 Tab 切換功能
- [ ] 驗證每個 Tab 的 RegisterView 獨立運作
- [ ] 驗證 Open Register 按鈕功能
- [ ] 驗證視窗重複開啟防護

#### BackDoor 模式
- [ ] 驗證 G8201/G8202P/G8203 進入/退出 BackDoor 模式（簡單序列）
- [ ] 驗證 G8202L 進入/退出 BackDoor 模式（HV + GPIO 控制）
- [ ] 驗證狀態指示器（藍色/綠色/紅色）
- [ ] 驗證 BackDoor 控制項可見性（根據操作模式）
- [ ] 驗證 BackDoor 使用當前 Tab 的 I2C 位址（非硬編碼）

#### GPIO 控制
- [ ] 驗證 GPIO Enable Loop（單次/重複）
- [ ] 驗證 PEN Control 啟用/禁用
- [ ] 驗證延遲時間設定
- [ ] 驗證進度條動畫
- [ ] 驗證停止功能

#### Specific Chip 功能
- [ ] 驗證 G8201 電壓控制（VPOS1/2/3, VNEG1/2/3, VGH1, VGL1）
- [ ] 驗證 G8202P 電壓控制（VPOS1/2/3, VNEG1/2/3）
- [ ] 驗證 G8202P VDD Settings（VDD_SET, VDD_SEQB, VDD_ENR）
- [ ] 驗證 G8202P Fault Flag 監控
- [ ] 驗證 G8202P PG Selection
- [ ] 驗證 G8202L Pattern Generator（BackDoor 模式）
- [ ] 驗證 G8203 電壓控制（同 G8201 佈局）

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

---

# Part B: 快速參考

> 原文件: `GXXXX_QUICK_REFERENCE.md`

---

## 30 秒檢查清單

### ✅ 架構檢查
- [ ] GxxxxViewModel 繼承 `ChipFamilyViewModelBase`
- [ ] G8201ViewModel / G8202pViewModel / G8202lViewModel / G8203ViewModel 繼承 `SpecificChipViewModelBase`
- [ ] 實作 `FamilyName` / `ChipName` 抽象屬性
- [ ] 覆寫 `OnAfterChipsLoadedAsync` 和 `OnSelectedChipChangedCoreAsync`

### ✅ DI 註冊檢查
- [ ] Family ViewModel: `AddTransient<GxxxxViewModel>()`
- [ ] Specific ViewModel: `AddTransient<G8201ViewModel>()`, `AddTransient<G8202pViewModel>()`, `AddTransient<G8202lViewModel>()`, `AddTransient<G8203ViewModel>()`
- [ ] RegisterViewViewModel: `AddSingleton<RegisterViewViewModel>()`

### ✅ 多晶片模式檢查
- [ ] 每個 Tab 有獨立的 `RegisterViewViewModel`
- [ ] 呼叫 `SetIndependentMode(true)` + `HideChipSelectionToolbar()`
- [ ] 覆寫 `RegisterView` 屬性返回當前 Tab 的實例
- [ ] `OnSelectedTabIndexChanged` 強制更新 CRC
- [ ] I2C 位址覆寫支援 `"ChipName:0xAddress"` 格式（7-bit hex）
- [ ] 工具列顯示可編輯的 I2C 位址（每個 Tab 獨立）
- [ ] 關閉時透過 `SaveMultiChipAddresses()` 持久化地址

### ✅ BackDoor 模式檢查
- [ ] **G8201 / G8202P / G8203**: 簡單序列 (0xAB → 0xBA to 0xF0)，無 GPIO
- [ ] **G8202L**: HV 模式 (GPIO P1.2) + 驗證序列，使用 `try...finally`
- [ ] BackDoor 命令使用 `GetI2cAddress()` 取得當前 I2C 位址（不使用硬編碼）

---

## 常見程式碼模式

> 以下為常用的 GXXXX 開發模式速查。完整程式碼請參考 Part A 對應章節。

### 模式 1: LoadMultiChipView（含 ChipNameParser）

```csharp
private async Task LoadMultiChipViewAsync(List<string> chipNames)
{
    var preloadedChips = await PreloadChipDefinitionsAsync();
    foreach (var entry in chipNames)
    {
        var (chipName, addressOverride7Bit) = ChipNameParser.Parse(entry);
        var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
        independentRegisterView.SetIndependentMode(true);
        independentRegisterView.SetGxxxxMultiChipMode(true);
        if (addressOverride7Bit.HasValue)
            independentRegisterView.SetI2cAddressOverride(addressOverride7Bit.Value);
        // ...
    }
}
```

### 模式 2: BackDoor 簡單序列（G8201/G8202P/G8203）

```csharp
byte deviceAddress = GetI2cAddress(0x48);
await _i2cService.WriteBytesAsync(deviceAddress, 0xF0, new byte[] { 0xAB });
await Task.Delay(50);
await _i2cService.WriteBytesAsync(deviceAddress, 0xF0, new byte[] { 0xBA });
UpdateStatus("BackDoor", Brushes.Blue);
```

### 模式 3: BackDoor HV 序列（G8202L）

```csharp
try {
    await _mcuService.SetGpioPinAsync(1, 2, 1); // HV ON
    await Task.Delay(100);
    // ... unlock + verify 0x83
    UpdateStatus("BackDoor", Brushes.Blue);
} finally {
    await _mcuService.SetGpioPinAsync(1, 2, 0); // HV OFF (必須)
}
```

### 模式 4: GPIO Enable Loop

```csharp
_gpioCts = new CancellationTokenSource();
var ct = _gpioCts.Token;
// Task 1: 進度條 + Task 2: GPIO 切換
await Task.WhenAll(tasks);
EnablePin.Value = false; // 確保結束時為 LOW
```

### 模式 5: PEN Control（Fire-and-Forget）

```csharp
partial void OnIsPenEnabledChanged(bool value)
{
    _ = ExecutePenControlAsync(value); // Fire and forget
}
```

---

## 快速故障排除

| 問題 | 可能原因 | 解決方案 |
|------|---------|---------|
| **多晶片模式不生效** | `appsettings.json` 配置錯誤 | 檢查 `multiChipView.enabled = true` 和 `chipNames` |
| **切換 Tab 時 CRC 不更新** | 未覆寫 `RegisterView` 屬性 | 檢查 GxxxxViewModel 是否覆寫 `RegisterView` |
| **BackDoor 進入失敗** | I2C 位址錯誤 | 檢查 `GetI2cAddress()` 是否正確轉換 7-bit → 8-bit |
| **G8202L BackDoor 卡住** | HV 模式未關閉 | 確保使用 `try...finally` 模式 |
| **GPIO Loop 無法停止** | 未實作 `CancellationTokenSource` | 檢查 `_gpioCts?.Cancel()` 是否被呼叫 |
| **Open Register 重複開啟視窗** | 未追蹤已開啟的視窗 | 檢查 `_openRegisterWindows` 字典邏輯 |
| **記憶體洩漏** | Specific ViewModel 未 Dispose | 檢查 `OnSelectedChipChangedCoreAsync` 是否 Dispose 舊 ViewModel |
| **G8202P 電壓控制重複寫入** (已修復) | 手動 WriteRegisterCommand | 使用 AutoWrite 機制 (commit 3a2e73c) |
| **視窗與標籤不同步** (已修復) | 未共享 ViewModel | 使用共享實例 (commit a48e6a5) |
| **BackDoor 使用硬編碼位址** (已修復) | `GetI2cAddress()` fallback | 從 `RegisterViewViewModel.I2cDeviceAddress` 讀取 (commit 7637b1e) |
| **Tab 切換不更新 I2C 位址** (已修復) | 獨立模式未同步 | 每個 Tab 維護獨立位址 |

---

## 關鍵設計原則

1. **OPT-2 Template Method**: 基類定義流程，子類覆寫 Hook
2. **多實例 vs 快照**: V2 多晶片模式使用獨立 RegisterViewViewModel 實例，不使用快照
3. **RegisterView 覆寫**: 多晶片模式下返回當前 Tab 的實例
4. **Shared ViewModel**: Tab 與 Window 共享同一 ViewModel 實例實現零延遲同步
5. **AutoWrite 優先**: G8202P 電壓控制依賴 AutoWrite，避免手動 WriteRegisterCommand
6. **Try...Finally**: G8202L BackDoor 必須使用以確保 HV 模式關閉
7. **Fire-and-Forget**: PEN Control 使用非同步模式避免 UI 阻塞
8. **CancellationToken**: GPIO Loop 使用 CTS 實現乾淨的取消邏輯
9. **獨立 I2C 位址**: 每個 Tab 的 I2C 位址完全獨立，不與 I2C Test View 同步
10. **位址覆寫**: 支援 `"ChipName:0xAddress"` 格式配置，工具列可直接編輯位址
11. **預載入優化**: `PreloadChipDefinitionsAsync()` 一次載入 GXXXX.json，減少 83% 檔案 I/O

---

## 關鍵檔案位置

| 類型 | 檔案路徑 |
|------|---------|
| **Family ViewModel** | `ViewModels/Families/GxxxxViewModel.cs` |
| **Specific ViewModels** | `ViewModels/G8201ViewModel.cs`, `ViewModels/G8202lViewModel.cs`, `ViewModels/G8202pViewModel.cs`, `ViewModels/G8203ViewModel.cs` |
| **Base Classes** | `ViewModels/Base/ChipFamilyViewModelBase.cs`, `ViewModels/Base/SpecificChipViewModelBase.cs` |
| **晶片定義** | `chips/GXXXX.json` |
| **GPIO 配置** | `configuration/gpioconfig_gxxxx.json` |
| **系統設定** | `appsettings.json` (根目錄), `appsettings_gxxxx.json` (GXXXX 範本) |
| **位址解析** | `Helpers/ChipNameParser.cs` |
| **電壓輔助** | `Helpers/VoltageControlHelper.cs` |
| **DI 註冊** | `Services/Infrastructure/ServiceCollectionExtensions.cs` |

---

## 設定檔命名與 CSV 轉換規則

### 支援的設定檔格式

| 格式 | 副檔名 | 說明 |
|------|--------|------|
| **JSON（明文）** | `.json` | 目前的標準格式，包含完整中繼資料（GXXXX 不使用加密） |
| **CSV（舊格式）** | `.csv` | 舊版暫存器設定格式，載入時自動轉換為 JSON |

### CSV 格式結構

```csv
Address, Value, Address(0x), Value(0x), Name
0, 0, 0x00, 0x00, ONTCtl
10, 5, 0x0A, 0x05, CONTROL_REG
Chip, G8202L,,,
Crc16, 55002, 0xD6DA,,
```

**中繼資料列**：`Chip` 列提供晶片名稱，`Crc16` 列提供校驗碼。若無晶片中繼資料，從檔案名稱擷取（如 `G8202L_D6DA_260123_211326.csv` → `G8202L`）。

### 轉換後檔案命名規則

**CSV 轉 JSON**：保留原始 CSV 檔名，僅變更副檔名為 `.json`。

```
原始：G8202L_D6DA_260123_211326.csv
轉換：G8202L_D6DA_260123_211326.json
```

備援檔名：若檔名解析失敗，使用 `converted.json`。

### 正常儲存檔名格式

透過 File → Save Config 儲存時，由 `ChipSnapshotService.GenerateSuggestedFileName()` 產生：

```
{晶片名稱}_{CRC16十六進位}_{時間戳記}
```

範例：`G8202L_A1B2_20260214_143056`

- **CRC16**：排除 BackDoor 暫存器後的 4 位十六進位校驗碼（由 `CalculateStandardCrc()` 計算）
- **時間戳記**：`yyyyMMdd_HHmmss` 格式

### 相關程式碼位置

| 功能 | 檔案位置 |
|------|---------|
| **CSV 解析** | `Services/Data/CsvSnapshotService.cs` → `ParseCsvFileAsync()` |
| **JSON 儲存/載入** | `Services/Data/SnapshotService.cs` → `SaveToPlainJsonAsync()`, `LoadSnapshotAsync()` |
| **建議檔名產生** | `Services/Data/ChipSnapshotService.cs` → `GenerateSuggestedFileName()` |
| **轉換後檔名** | `ViewModels/RegisterViewViewModel.cs` → `GenerateConvertedFileName()` |
| **載入流程** | `ViewModels/RegisterViewViewModel.cs` → `LoadRegisterConfigAsync()` |

---

## 近期更新紀錄

### 2026-02-12
- **可編輯 I2C 位址** (commit 46bf88c): 多晶片工具列新增可編輯 I2C 位址 TextBox
- **BackDoor 使用當前位址** (commit 7637b1e): `GetI2cAddress()` 從 `RegisterViewViewModel.I2cDeviceAddress` 讀取
- **VDD Settings** (commit 308c763): G8202P Controls tab 新增 VDD_SET、VDD_SEQB、VDD_ENR
- **VS Build Configurations** (commit 5e53493): 新增 Debug-MXXXX/GXXXX、Release-MXXXX/GXXXX
- **I2C 位址覆寫修正** (commit 2384fec): 獨立模式 Tab 不再廣播位址變更

### 2026-02-11
- **I2C 位址覆寫** (commit 2da664b): 支援 `"ChipName:0xAddress"` 格式
- **ChipNameParser** (commit 2da664b): 新增位址解析工具類別

### 2026-02-02
- **G8202P 電壓控制優化** (commit 3a2e73c): 減少 50% I2C 匯流排負載
- **視窗-標籤同步** (commit a48e6a5): 共享 ViewModel 架構
- **G8201 支援** (commit 369ebed~713ad15): 新增 G8201 晶片支援
- **G8203 支援** (commit 2772a3b): 新增 G8203 晶片支援
- **多晶片載入進度** (commit 8911525): 多晶片模式載入進度視窗

---
---

# Part C: BackDoor 技術深度文件

> 原文件: `GXXXX_BackDoorMode_Complete_Documentation.md`

---

## BackDoor 快速參考

### 方法簽名

```csharp
async Task<string> EnterBackDoorModeAsync()
async Task<string> ExitBackDoorModeAsync()
```

### 返回值對照表

| 返回值 | Enter | Exit | UI 顏色 | 說明 |
|--------|-------|------|---------|------|
| `"BackDoor"` | ✅ | ❌ | 藍色 (Blue) | 成功進入後門模式 |
| `"General"` | ✅ | ✅ | 綠色 (Green) | 設備在一般模式 |
| `"NACK"` | ✅ | ✅ | 紅色 (Red) | I2C 通信失敗 |

### 芯片命令速查表

| 芯片型號 | 進入命令 | 退出命令 | 關鍵寄存器 | I2C 地址切換 | GPIO 控制 | 驗證機制 |
|---------|---------|---------|-----------|------------|----------|---------|
| **G8200** | 0xF0: 0x40 → 0x80 | 0xF0: 0x00 | 0xF0 | ✅ Device ↔ Backdoor | ❌ | ✅ 前後驗證 TestDevice |
| **G8201** | 0xF0: 0xAB → 0xBA | 0xF0: 0x00 | 0xF0 | ❌ 固定 Device | ❌ | ❌ 無 |
| **G8202P** | 0xF0: 0xAB → 0xBA | 0xF0: 0x00 | 0xF0 | ❌ 固定 Device | ❌ | ❌ 無 |
| **G8202L** | 0x80: 0x0A, 0x81: 0xCE | 0x80: 0x00 | 0x80, 0x81, 0x83 | ❌ 固定 Device | ✅ EN_PWR | ✅ 0x83 讀寫驗證 |
| **G8203** | 0xF0: 0xAB → 0xBA | 0xF0: 0x00 | 0xF0 | ❌ 固定 Device | ❌ | ❌ 無 |

### I2C 地址對照表

| 芯片型號 | 模式 | 地址 (7-bit) | 地址 (8-bit 寫) | 地址 (8-bit 讀) | 可覆寫 |
|---------|------|-------------|----------------|----------------|--------|
| **G8200** | 一般模式 | 0x48 | 0x90 | 0x91 | ✅ |
| **G8200** | 後門模式 | 0x72 | 0xE4 | 0xE5 | ✅ |
| **G8201** | 固定地址 | 0x48 | 0x90 | 0x91 | ✅ |
| **G8202P** | 固定地址 | 0x48 | 0x90 | 0x91 | ✅ |
| **G8202L** | 固定地址 | 0x72 | 0xE4 | 0xE5 | ✅ |
| **G8203** | 固定地址 | 0x48 | 0x90 | 0x91 | ✅ |

> **重要**: `GetI2cAddress()` 從 `RegisterViewViewModel.I2cDeviceAddress` 動態讀取（不再使用硬編碼常量）。地址可透過 `appsettings.json` 的 `"ChipName:0xAddress"` 格式覆寫，或在工具列上即時編輯。

---

## G8200 BackDoor 詳細流程

### G8200 進入後門模式

**I2C 地址切換**: G8200 是唯一需要地址切換的晶片
- 一般模式地址: **0x48** (7-bit)
- 後門模式地址: **0x72** (7-bit)

**流程說明**:

```
步驟 1: 檢查設備是否已在後門模式（測試後門地址）
步驟 2: 切換到一般地址，寫入 0x40 到 0xF0
步驟 3: 寫入 0x80 到 0xF0
步驟 4: 切換到後門地址，驗證設備響應
步驟 5: 回退檢查一般模式
```

```mermaid
flowchart TD
    Start([開始]) --> Step1[設置 I2C 地址為後門地址]
    Step1 --> Delay1[延遲 100ms]
    Delay1 --> TestBackdoor1{測試後門地址響應?}
    TestBackdoor1 -->|成功| ReturnBackdoor1[返回 BackDoor 藍色]
    TestBackdoor1 -->|失敗| Step2[切換到一般設備地址]
    Step2 --> WriteF0_40[寫入 0x40 到 0xF0]
    WriteF0_40 --> CheckACK1{ACK?}
    CheckACK1 -->|NACK| ReturnNACK1[返回 NACK 紅色]
    CheckACK1 -->|ACK| WriteF0_80[寫入 0x80 到 0xF0]
    WriteF0_80 --> CheckACK2{ACK?}
    CheckACK2 -->|NACK| ReturnNACK2[返回 NACK 紅色]
    CheckACK2 -->|ACK| Step4[切換到後門地址]
    Step4 --> TestBackdoor2{測試後門地址響應?}
    TestBackdoor2 -->|成功| ReturnBackdoor2[返回 BackDoor 藍色]
    TestBackdoor2 -->|失敗| Step5[切換到一般設備地址]
    Step5 --> TestDevice{測試一般地址響應?}
    TestDevice -->|成功| ReturnGeneral[返回 General 綠色]
    TestDevice -->|失敗| ReturnNACK3[返回 NACK 紅色]
    style ReturnBackdoor1 fill:#4A90E2,color:#fff
    style ReturnBackdoor2 fill:#4A90E2,color:#fff
    style ReturnGeneral fill:#50C878,color:#fff
    style ReturnNACK1 fill:#E24A4A,color:#fff
    style ReturnNACK2 fill:#E24A4A,color:#fff
    style ReturnNACK3 fill:#E24A4A,color:#fff
```

### G8200 退出後門模式

```
步驟 1: 檢查設備是否已在一般模式（測試一般地址）
步驟 2: 切換到後門地址，驗證設備在後門模式
步驟 3: 使用後門地址，寫入 0x00 到 0xF0
步驟 4: 切換到一般地址，驗證設備切回一般模式
```

### G8200 進入 vs 退出對比

| 比較項目 | 進入後門模式 | 退出後門模式 |
|---------|------------|------------|
| **步驟數** | 5 步驟 | 4 步驟 |
| **解鎖/退出命令** | 0x40 → 0x80 | 0x00 |
| **I2C 地址切換** | Device → Backdoor → Device → Backdoor | Device → Backdoor → Device |
| **驗證次數** | 3 次 (TestDevice) | 3 次 (TestDevice) |
| **執行時間** | ~150-400ms | ~100-450ms |

---

## G8202P BackDoor 詳細流程

### G8202P 進入後門模式

**最簡單的流程**: 固定 I2C 地址，無驗證步驟

```
步驟 1: 設置 I2C 地址（固定 Device Address）
步驟 2: 寫入 0xAB 到 0xF0
步驟 3: 寫入 0xBA 到 0xF0
→ 成功: 返回 "BackDoor"（藍色）
```

```mermaid
flowchart TD
    Start([開始]) --> Step1[設置 I2C 地址]
    Step1 --> WriteAB[寫入 0xAB 到 0xF0]
    WriteAB --> Check1{ACK?}
    Check1 -->|NACK| Fail1[返回 NACK 紅色]
    Check1 -->|ACK| WriteBA[寫入 0xBA 到 0xF0]
    WriteBA --> Check2{ACK?}
    Check2 -->|NACK| Fail2[返回 NACK 紅色]
    Check2 -->|ACK| Success[返回 BackDoor 藍色]
    style Success fill:#4A90E2,color:#fff
    style Fail1 fill:#E24A4A,color:#fff
    style Fail2 fill:#E24A4A,color:#fff
```

### G8202P 退出後門模式

```
步驟 1: 寫入 0x00 到 0xF0
→ 成功: 返回 "General"（綠色）
```

### G8202P 進入 vs 退出對比

| 比較項目 | 進入後門模式 | 退出後門模式 |
|---------|------------|------------|
| **步驟數** | 3 步驟 | 2 步驟 |
| **命令** | 0xAB → 0xBA | 0x00 |
| **執行時間** | ~100ms | ~50ms |
| **複雜度** | **最簡單** | **最簡單** |

> **G8201 和 G8203 使用完全相同的 BackDoor 序列**

---

## G8202L BackDoor 詳細流程

### G8202L 進入後門模式

**特殊要求**: 需要啟用 HV (高壓) 模式，使用 GPIO EN_PWR 控制

```
步驟 1: 啟用 EN_PWR (GPIO Port 1, Pin 2 = High) + 延遲 100ms
步驟 2: 寫入解鎖序列 (0x80: 0x0A, 0x81: 0xCE)
步驟 3: 驗證 0x83 讀寫功能（讀原值 → 寫 0xFF → 驗證 → 恢復）
步驟 4: 成功 → "BackDoor"（藍色）
Finally: 無論成功失敗，EN_PWR = Low
```

```mermaid
flowchart TD
    Start([開始]) --> TryBlock[Try 區塊]
    TryBlock --> SetHVHigh[EN_PWR = High]
    SetHVHigh --> Delay100[延遲 100ms]
    Delay100 --> SendSeq[解鎖序列 0x80:0x0A, 0x81:0xCE]
    SendSeq --> Verify[驗證 0x83 讀寫]
    Verify --> Success[BackDoor 藍色]
    Success --> Finally[Finally: EN_PWR = Low]
    Finally --> End([結束])
    style Success fill:#4A90E2,color:#fff
    style SetHVHigh fill:#FF6347,color:#fff
    style Finally fill:#50C878,color:#fff
```

### G8202L 退出後門模式

```
步驟 1: （可選）寫入 0x00 到 0x80（清除序列）
步驟 2: 設置 EN_PWR = Low（關閉 HV 模式，關鍵步驟）
→ 返回 "General"（綠色）
```

### G8202L 進入 vs 退出對比

| 比較項目 | 進入後門模式 | 退出後門模式 |
|---------|------------|------------|
| **GPIO 控制** | EN_PWR = true (HV ON) | EN_PWR = false (HV OFF) |
| **解鎖序列** | 0x0A, 0xCE | 0x00 (可選) |
| **驗證步驟** | ✅ 驗證 0x83 讀寫 | ❌ 無 |
| **核心機制** | HV 模式 + 序列 + 驗證 | **關閉 HV 模式（硬件級）** |
| **執行時間** | ~150ms | ~51ms |

---

## BackDoor 使用範例

### 基本使用

```csharp
// 進入後門模式
string status = await EnterBackDoorModeAsync();
if (status == "BackDoor")
{
    // 執行後門操作（讀寫隱藏暫存器）...

    // 退出後門模式
    string exitStatus = await ExitBackDoorModeAsync();
}
```

### 循環測試範例

```csharp
int successCount = 0, failCount = 0;
for (int i = 0; i < 10; i++)
{
    string enterStatus = await EnterBackDoorModeAsync();
    if (enterStatus == "BackDoor")
    {
        await Task.Delay(100);
        string exitStatus = await ExitBackDoorModeAsync();
        if (exitStatus == "General") successCount++;
        else failCount++;
    }
    else failCount++;
    await Task.Delay(100);
}
```

---

## BackDoor 性能與時序分析

### EnterBackDoorModeAsync() 執行時間

| 芯片型號 | 最佳情況 | 最壞情況 | 平均時間 |
|---------|---------|---------|---------|
| **G8200** | ~100ms（已在後門模式） | ~400ms | ~250ms |
| **G8201/G8202P/G8203** | ~100ms | ~100ms | ~100ms |
| **G8202L** | ~150ms | ~150ms | ~150ms |

### ExitBackDoorModeAsync() 執行時間

| 芯片型號 | 最佳情況 | 最壞情況 | 平均時間 |
|---------|---------|---------|---------|
| **G8200** | ~100ms（已在一般模式） | ~450ms | ~250ms |
| **G8201/G8202P/G8203** | ~50ms | ~50ms | ~50ms |
| **G8202L** | ~51ms | ~51ms | ~51ms |

---

## BackDoor 安全注意事項

1. **後門模式風險**: 允許訪問隱藏暫存器，生產環境中應限制訪問
2. **HV 模式（G8202L）**: 長時間 HV 模式可能損壞晶片，務必使用 `try...finally`
3. **循環測試**: 頻繁進入/退出可能導致晶片過熱，建議至少 100ms 間隔
4. **錯誤恢復**: NACK 狀態需重新執行或重置設備
5. **GPIO 控制**: 確保 EN_PWR 已正確初始化，使用 `try...finally` 確保狀態恢復

---
---

## 參考文件

### GXXXX 文件
- **使用者完整指南**: `docs/spec_walkthrough/GXXXX_USER_GUIDE.md`

### 架構文件
- **OPT-2 架構**: `docs/OPT2_README.md`
- **OPT-2 測試指南**: `docs/OPT2_TESTING_GUIDE.md`
- **專案總覽**: `README.md`
- **開發指南**: `CLAUDE.md`

### 配置檔案
- **GPIO 配置**: `configuration/gpioconfig_gxxxx.json`
- **系統設定**: `appsettings.json` (根目錄), `appsettings_gxxxx.json` (GXXXX 範本)
- **位址解析**: `Helpers/ChipNameParser.cs`
- **電壓輔助**: `Helpers/VoltageControlHelper.cs`

---

**文件版本**: 1.0 (整合版)
**最後更新**: 2026-02-13
**作者**: Bill Wang
**整合來源**: GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md + GXXXX_QUICK_REFERENCE.md + GXXXX_BackDoorMode_Complete_Documentation.md
