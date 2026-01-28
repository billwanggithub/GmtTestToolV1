# GmtTestTool 應用程式啟動流程

> **版本**: 1.1
> **日期**: 2026-01-28
> **說明**: 詳細記錄應用程式從啟動到完整初始化的完整流程

---

## 📑 目錄

1. [啟動流程總覽](#啟動流程總覽)
2. [階段 1: App.OnStartup (應用程式初始化)](#階段-1-apponStartup-應用程式初始化)
3. [階段 2: DI 容器建立與服務註冊](#階段-2-di-容器建立與服務註冊)
4. [階段 3: 平行化啟動任務 (OPT-4)](#階段-3-平行化啟動任務-opt-4)
5. [階段 4: 主視窗與控制台開啟](#階段-4-主視窗與控制台開啟)
6. [階段 5: MainViewModel 初始化](#階段-5-mainviewmodel-初始化)
7. [階段 6: USB 裝置掃描與連接](#階段-6-usb-裝置掃描與連接)
8. [階段 7: 硬體初始化序列](#階段-7-硬體初始化序列)
9. [階段 8: 晶片定義載入](#階段-8-晶片定義載入)
10. [啟動時序圖](#啟動時序圖)
11. [關鍵最佳化點](#關鍵最佳化點)

---

## 啟動流程總覽

```mermaid
graph TD
    A[應用程式啟動] --> B[App.OnStartup]
    B --> C[Mutex 檢查 - 單實例鎖定]
    C --> D[全域例外處理設置]
    D --> E[Registry 初始化]
    E --> F[全域熱鍵註冊]
    F --> G[DI 容器建立]
    G --> H[平行化啟動任務]
    H --> I[主視窗建立]
    I --> J[控制台視窗開啟 - OPT-1]
    J --> K[主視窗顯示]
    K --> L[MainViewModel.InitializeAsync]
    L --> M[USB 裝置掃描]
    M --> N{是否啟用自動連接?}
    N -->|是| O[全域 USB 監控啟動]
    N -->|否| P[手動連接模式]
    O --> Q[裝置插入偵測]
    Q --> R[進度視窗顯示]
    R --> S[USB 自動連接]
    S --> T[韌體版本查詢]
    T --> U[硬體初始化序列]
    U --> V[GPIO 初始化]
    V --> W[I2C 初始化]
    W --> X[PWM TIMER 0 初始化]
    X --> Y[晶片定義載入]
    Y --> Z[應用程式就緒]
```

---

## 階段 1: App.OnStartup (應用程式初始化)

**檔案**: `App.xaml.cs`
**入口方法**: `protected override void OnStartup(StartupEventArgs e)`

### 1.1 單實例檢查 (Mutex 鎖定)

```csharp
// 確保只有一個應用程式實例在執行
_mutex = new Mutex(false, GlobalConstants.System.AppMutexName);
if (!_mutex.WaitOne(0, false))
{
    CustomMessageBox.Show("應用程式已經在執行中！");
    Application.Current.Shutdown();
    return;
}
```

**目的**: 防止多個應用程式實例同時執行，避免 USB 裝置衝突

---

### 1.2 全域例外處理設置

```csharp
SetupGlobalExceptionHandling();
```

**監聽的例外類型**:
- **UI 執行緒例外**: `DispatcherUnhandledException`
- **非 UI 執行緒例外**: `AppDomain.UnhandledException`
- **Task 異步任務例外**: `TaskScheduler.UnobservedTaskException`

**處理流程**:
1. 嘗試從 DI 容器取得 `ILogger`
2. 記錄例外到日誌
3. 自動開啟控制台視窗顯示錯誤
4. 如果 DI 容器未就緒，顯示 MessageBox

---

### 1.3 Registry 初始化

```csharp
InitializeRegistry();
```

**操作**: 確保 `HKEY_CURRENT_USER\Software\GmtTestTool\v2.0` 路徑存在

---

### 1.4 全域熱鍵註冊

```csharp
RegisterGlobalKeys();
```

**熱鍵綁定**:
| 熱鍵 | 功能 |
|:---|:---|
| `Ctrl+Shift+Alt+F11` | 切換 BackDoor 模式 |
| `Ctrl+Shift+Alt+F1` | 切換 Engineering 模式 |

**模式切換邏輯**:
- **BackDoor Mode**: UserMode ↔ BackDoorMode
- **Engineering Mode**: UserMode ↔ EngineeringMode

---

## 階段 2: DI 容器建立與服務註冊

**檔案**: `Services/Infrastructure/ServiceCollectionExtensions.cs`
**方法**: `AddApplicationServices()`

### 2.1 核心服務註冊順序

```csharp
var services = new ServiceCollection();
services.AddApplicationServices();
ServiceProvider = services.BuildServiceProvider();
```

### 2.2 服務註冊清單 (按註冊順序)

#### 基礎設施服務 (Singleton)

| 服務 | 介面 | 用途 |
|:---|:---|:---|
| `LoggerService` | `ILogger` | 日誌記錄 (Serilog) |
| `RegistryCacheService` | `IRegistryCacheService` | Registry 快取管理 |
| `JsonParser` | - | JSON 解析器 |
| `UsbDeviceManager` | - | USB 裝置管理器 |
| `I2cConfigService` | - | I2C 配置共享服務 (OPT-5) |
| `UserPreferencesService` | - | 使用者偏好設定服務 (OPT-5) |
| `OperationModeService` | `IOperationModeService` | 操作模式管理 |
| `SystemPowerService` | `ISystemPowerService` | 系統電源管理 |
| `HardwareInitializationService` | `IHardwareInitializationService` | 硬體初始化服務 |
| `ChipDefinitionLoader` | - | 晶片定義載入器 |
| `ChipModelCacheService` | - | 晶片定義快取服務 |
| `FirmwareUpdateService` | `IFirmwareUpdateService` | 韌體更新服務 |

#### 傳輸層與協定服務 (Transient)

| 服務 | 介面 | 用途 |
|:---|:---|:---|
| `UsbHidTransport` | `ITransportLayer` | USB HID 傳輸層 |
| `UsbCdcTransport` | - | USB CDC 傳輸層 |
| `I2cOverHidService` | `II2cService` | I2C over HID 協定 |
| `UartOverHidService` | `IUartProtocolService` | UART over HID 協定 |
| `UartOverCdcService` | - | UART over CDC 協定 |

#### ViewModels (Singleton)

| ViewModel | 用途 |
|:---|:---|
| `MainViewModel` | 主視窗 ViewModel |
| `ConsoleViewModel` | 控制台 ViewModel |
| `UsbConnectionViewModel` | USB 連接管理 |
| `MxxxxViewModel` | MXXXX 晶片系列 |
| `GxxxxViewModel` | GXXXX 晶片系列 |
| `GenericChipFamilyViewModel` | 通用晶片系列 |

#### Views (Transient)

| View | 用途 |
|:---|:---|
| `MainWindow` | 主視窗 |
| `ConsoleWindow` | 控制台視窗 |
| `ProgressWindow` | 進度視窗 |

---

## 階段 3: 平行化啟動任務 (OPT-4)

**最佳化**: 將獨立的初始化任務並行執行，減少啟動時間

### 3.1 並行任務清單

```csharp
var startupTasks = new List<Task>();

// 任務 1: 异步初始化 Registry 快取
startupTasks.Add(Task.Run(async () =>
{
    var cacheService = ServiceProvider.GetRequiredService<IRegistryCacheService>();
    await cacheService.InitializeAsync().ConfigureAwait(false);
}));

// 任務 2: 异步設定電源服務 (如果啟用)
if (systemSettings.PreventSleepMode)
{
    startupTasks.Add(Task.Run(() =>
    {
        var powerService = ServiceProvider.GetRequiredService<ISystemPowerService>();
        powerService.PreventSleep();
    }));
}

// 同步等待所有任務完成
Task.WaitAll(startupTasks.ToArray());
```

### 3.2 關鍵修復 (OPT-4 死鎖問題)

**問題**: `Task.WaitAll()` 在 UI Thread 造成死鎖
- Logger 調用嘗試更新 `ConsoleViewModel` (需要 UI Thread)
- UI Thread 被 `Task.WaitAll()` 阻塞 → 死鎖

**解決方案**: 啟動任務中使用 `Debug.WriteLine` 取代 Logger
```csharp
System.Diagnostics.Debug.WriteLine("[Startup] Registry 快取初始化完成");
```

**效能改善**: 總啟動時間減少 15% (1420ms → 1210ms)

---

## 階段 4: 主視窗與控制台開啟

### 4.1 主視窗建立與初始定位

```csharp
var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
```

**MainWindow 建構子中的初始化**:
```csharp
public MainWindow(MainViewModel mainViewModel)
{
    InitializeComponent();
    DataContext = mainViewModel;

    // OPT-6: 在建構子中立即設定固定位置（左上角 + 50px margin）
    const int margin = 50;
    Left = SystemParameters.VirtualScreenLeft + margin;
    Top = SystemParameters.VirtualScreenTop + margin;

    Loaded += MainWindow_Loaded;
    Closing += MainWindow_Closing;
}
```

**XAML 配置**:
```xml
<Window WindowStartupLocation="Manual" ...>
```

**關鍵設計 (OPT-6)**:
- `WindowStartupLocation="Manual"` 防止 WPF 覆蓋程式設定的位置
- 建構子中立即設定位置，不依賴 Loaded 事件
- Loaded 事件中的備援檢查確保位置正確

---

### 4.2 主視窗顯示

```csharp
mainWindow.Show();
logger.Information("=== 應用程式啟動完成 ===");
```

**此時 MainWindow**:
- 位置已確定在 (50, 50)
- 視窗已完全渲染並可見
- 可作為 ConsoleWindow 定位的參考點

---

### 4.3 控制台視窗開啟 (OPT-6: 時序修復)

```csharp
var mainViewModel = ServiceProvider.GetRequiredService<MainViewModel>();
mainViewModel.OpenConsoleCommand.Execute(null);
```

**關鍵變更**:
- ⚠️ **必須在 `mainWindow.Show()` 之後執行**
- 原先在 MainWindow 創建前就開啟，導致定位失敗
- 現在確保 MainWindow 位置已確定後才開啟

**ConsoleWindow 定位機制**:
1. **立即觸發**: `Show()` 後立即執行 `PositionConsoleWindowToRightOfMainWindow()`
2. **Loaded 事件**: 訂閱 Loaded 事件再次執行定位
3. **延遲觸發**: 使用 `Dispatcher.BeginInvoke` (ContextIdle 優先級) 作為備援

**智慧定位策略**:
```
優先: MainWindow 右側 (10px 間距)
  ↓ (空間不足)
回退: MainWindow 左側 (10px 間距)
  ↓ (仍不足)
強制: 螢幕右邊緣 (10px 間距)
```

---

## 階段 5: MainViewModel 初始化

**方法**: `MainViewModel.InitializeAsync()`
**觸發**: 主視窗 `Loaded` 事件

### 5.1 初始化流程

```csharp
[RelayCommand]
private async Task InitializeAsync()
{
    _logger.Notice("Application initializing...");
    await Task.Delay(100);

    // 步驟 1: 核心啟動流程 (硬體與 USB)
    await PerformStartupFlowAsync();

    // 步驟 2: 路由到晶片系列
    await RouteToChipFamilyAsync();
}
```

---

### 5.2 核心啟動流程 (`PerformStartupFlowAsync`)

**目的**: USB 裝置掃描與全域監控啟動

**流程**:
1. 等待 `UsbConnectionViewModel` 的 `InitialDetectionTask` 完成
2. 檢查是否有裝置連接
3. 如果未連接且未啟用自動連接，提示使用者手動連接

---

### 5.3 晶片系列路由 (`RouteToChipFamilyAsync`)

**目的**: 根據 `appsettings.json` 載入對應的晶片系列

```csharp
var settings = SystemSettings.Load();
string chipFamily = settings.ChipFamily; // e.g., "MXXXX" or "GXXXX"

if (chipFamily == "MXXXX")
    CurrentFamilyViewModel = _serviceProvider.GetRequiredService<MxxxxViewModel>();
else if (chipFamily == "GXXXX")
    CurrentFamilyViewModel = _serviceProvider.GetRequiredService<GxxxxViewModel>();
else
    CurrentFamilyViewModel = _serviceProvider.GetRequiredService<GenericChipFamilyViewModel>();
```

**ChipFamilyViewModel 初始化**:
- 載入可用晶片清單 (`GetAvailableChips()`)
- 自動選擇上次使用的晶片 (OPT-2)
- 解析 JSON 並建立暫存器樹 (`ParseJsonFile()`)

---

## 階段 6: USB 裝置掃描與連接

**ViewModel**: `UsbConnectionViewModel`
**初始化時機**: DI 容器建立時 (Singleton)

**重要更新 (2026-01-27)**: UsbDeviceManager 執行緒安全修復
- 修復 `DisconnectAsync()` 的 NullReferenceException（競爭條件）
- 使用 **Snapshot Pattern**（局部變數快照）避免 TOCTOU 錯誤
- 關鍵經驗：在多執行緒環境中，檢查與使用參考型別欄位之間必須使用局部變數快照

### 6.1 建構函式初始化

```csharp
public UsbConnectionViewModel(...)
{
    // 訂閱連接狀態變更事件
    _usbDeviceManager.ConnectionStateChanged += OnConnectionStateChanged;
    _usbDeviceManager.DeviceConnected += OnDeviceConnected;
    _usbDeviceManager.DeviceDisconnected += OnDeviceDisconnected;
    _usbDeviceManager.DevicePluggedIn += OnDevicePluggedIn;

    // OPT-5: 從 UserPreferencesService 載入使用者偏好
    LoadPreferencesFromService();

    // 從 usbconfig.json 載入裝置掃描列表 (嵌入式資源)
    LoadVidPidFromSystemConfig();

    // 啟動時自動掃描裝置
    Dispatcher.InvokeAsync(async () => await ScanDevicesAsync());
}
```

---

### 6.2 裝置掃描流程 (`ScanDevicesAsync`)

```csharp
[RelayCommand]
private async Task ScanDevicesAsync()
{
    IsScanning = true;
    var devices = await _usbDeviceManager.ScanDevicesAsync();

    // 掃描完成後啟動全域監控
    await TryStartGlobalMonitoringAsync();

    // 延遲 300ms 檢查是否觸發自動偵測
    await Task.Delay(300);
    if (!_isInitialAutoDetectActive && !IsConnected)
    {
        SetInitialDetectionResult(true);
    }
}
```

---

### 6.3 全域 USB 監控 (`TryStartGlobalMonitoringAsync`)

**條件**: `IsAutoConnectEnabled = true` (從 `appsettings.json` 載入，OPT-5)

```csharp
private async Task TryStartGlobalMonitoringAsync()
{
    if (!IsAutoConnectEnabled) return;

    // 從 usbconfig.json 載入設備列表 (優先檔案系統，回退嵌入式資源)
    var config = SystemConfigLoader.Load();

    // 啟動全域監控
    _usbDeviceManager.StartGlobalMonitoring(config.ScanDevices, autoConnect: true);
}
```

**監控機制**:
- 背景執行緒每 500ms 掃描一次 USB 裝置
- 偵測到裝置插入時觸發 `DevicePluggedIn` 事件
- 自動顯示進度視窗並嘗試連接

---

### 6.4 裝置插入自動連接 (`ShowProgressAndAutoDetectAsync`)

**觸發**: `DevicePluggedIn` 事件

**流程**:
1. 顯示進度視窗 (5 秒倒數)
2. 背景執行緒嘗試連接裝置
3. 每 100ms 檢查連接狀態
4. 連接成功：關閉進度視窗
5. 超時 (5 秒)：顯示錯誤訊息

```csharp
private async Task ShowProgressAndAutoDetectAsync(int vid, int pid, ...)
{
    var progressWindow = _serviceProvider.GetRequiredService<ProgressWindow>();
    progressWindow.ViewModel.SetTimeoutMode(5);
    progressWindow.Show();

    // 背景連接
    _ = Task.Run(async () =>
    {
        bool success = await _usbDeviceManager.ConnectAsync(vid, pid, ...);
        if (success)
        {
            _usbDeviceManager.StartMonitoring();
        }
    });

    // 倒數計時
    for (int i = 5; i > 0; i--)
    {
        if (IsConnected) { progressWindow.Close(); return; }
        await Task.Delay(1000);
    }
}
```

---

## 階段 7: 硬體初始化序列

**觸發**: USB 裝置連接成功 (`OnDeviceConnected`)
**服務**: `HardwareInitializationService`

### 7.1 裝置連接後流程

```csharp
private void OnDeviceConnected(object? sender, string deviceName)
{
    _ = Task.Run(async () =>
    {
        // 等待背景 HID 讀取啟動
        await Task.Delay(500);

        // 步驟 1: 查詢韌體版本 (僅 Normal 模式)
        if (deviceName == "Normal")
        {
            await QueryFirmwareVersionAsync();
        }

        // 步驟 2: 執行硬體自動初始化序列 (僅 Normal 模式)
        if (deviceName == "Normal")
        {
            bool initSuccess = await _hardwareInitService.InitializeHardwareAsync();
        }
    });
}
```

**裝置模式**:
- **Normal**: 正常運行模式，執行完整初始化
- **Boot**: 韌體更新模式，跳過硬體初始化

---

### 7.2 韌體版本查詢 (`QueryFirmwareVersionAsync`)

```csharp
public async Task QueryFirmwareVersionAsync()
{
    // 清空舊的命令回應隊列
    _usbDeviceManager.CurrentDevice.ReportParser.ClearAllQueues();

    // 發送 VERSION? 命令
    await _transport.SendCommandAsync("VERSION?\n");

    // 等待回應 (2 秒超時)
    using var cts = new CancellationTokenSource(2000);
    string response = await _transport.ReceiveResponseAsync(cts.Token);

    FirmwareVersion = response.Trim();
}
```

---

### 7.3 硬體初始化序列 (`InitializeHardwareAsync`)

**順序**: GPIO → I2C → PWM TIMER 0

#### 步驟 1: 初始化 GPIO

```csharp
public async Task<bool> InitializeGpioAsync(...)
{
    // 嘗試從 gpioconfig.json 載入配置
    var gpioConfigs = GpioConfigLoader.Load();

    if (gpioConfigs != null && gpioConfigs.Count > 0)
    {
        // 使用配置檔
        foreach (var gpio in gpioConfigs)
        {
            await _mcuService.SetGpioModeAsync(
                gpio.Port, gpio.Pin, gpio.Mode, gpio.Value ? 1 : 0);
        }
    }
    else
    {
        // 使用預設值 (16 個 GPIO)
        foreach (var gpio in _defaultGpios)
        {
            await _mcuService.SetGpioModeAsync(
                gpio.Port, gpio.Pin, gpio.Mode, gpio.InitialState);
        }
    }
}
```

**預設 GPIO 清單** (16 個):
| 名稱 | Port | Pin | 模式 | 初始狀態 |
|:---|:---:|:---:|:---:|:---:|
| NSS | 1 | 12 | 3 | 0 |
| SCK | 1 | 13 | 3 | 0 |
| MISO | 1 | 14 | 3 | 0 |
| MOSI | 1 | 15 | 3 | 0 |
| PA6 | 0 | 6 | 3 | 0 |
| PC15 | 2 | 15 | 3 | 0 |
| BUZZER | 1 | 9 | 3 | 0 |
| TRIGGER | 0 | 7 | 3 | 0 |
| ENA | 0 | 4 | 3 | 0 |
| EN_PWR | 1 | 2 | 3 | 0 |
| EN_HV | 1 | 0 | 3 | 0 |
| RELAY | 0 | 4 | 3 | 0 |
| TXINV | 1 | 5 | 3 | 0 |
| RXINV | 1 | 4 | 3 | 0 |
| LEDG | 2 | 14 | 3 | 0 |
| LEDR | 1 | 10 | 3 | 0 |

---

#### 步驟 2: 初始化 I2C

```csharp
public async Task<bool> InitializeI2cAsync(...)
{
    // I2C 參數由 I2cConfigService 管理，此處不需要額外初始化
    _logger.Information("I2C 初始化完成（參數由 I2cConfigService 管理）");
    return true;
}
```

**I2C 配置來源**: `appsettings.json` (OPT-6: 統一配置整合)
- 已從 `configuration/i2cconfig.json` 遷移至 `appsettings.json`
- 由 `I2cConfigService` 統一管理
- 支援跨視圖參數自動同步（RegisterView ↔ I2C Test View）

---

#### 步驟 3: 初始化 PWM TIMER 0

```csharp
public async Task<bool> InitializePwmTimer0Async(...)
{
    // 從 appsettings.json 載入配置 (OPT-6)
    PwmConfig pwmConfig = PwmConfig.LoadFromFile(configPath);

    await _mcuService.InitPwmAsync(
        index: 0,
        channel: 0,
        frequency: pwmConfig.Frequency,
        duty: pwmConfig.Duty);
}
```

**PWM 配置來源**: `appsettings.json` (OPT-6: 統一配置整合)
- 已從 `configuration/pwmconfig.json` 遷移至 `appsettings.json`
- 由 `PwmConfigService` 統一管理

---

## 階段 8: 晶片定義載入

**觸發**: ChipFamilyViewModel 初始化或使用者選擇晶片
**服務**: `ChipDefinitionLoader`

### 8.1 載入流程

```csharp
public async Task LoadChipDefinitionAsync(string chipName)
{
    // 1. 從 ChipModelCacheService 檢查快取
    var cachedModel = _chipModelCache.GetCachedModel(chipName);
    if (cachedModel != null)
    {
        RegisterTree = cachedModel;
        return;
    }

    // 2. 解析 JSON 檔案
    var chipLoader = _serviceProvider.GetRequiredService<ChipDefinitionLoader>();
    var peripherals = await chipLoader.LoadChipDefinitionAsync(chipName);

    // 3. 建立 RegisterModel 樹狀結構
    var registerTree = BuildRegisterTree(peripherals);

    // 4. 快取到 ChipModelCacheService
    _chipModelCache.CacheModel(chipName, registerTree);

    RegisterTree = registerTree;
}
```

---

### 8.2 JSON 來源優先級 (OPT-3)

```csharp
public async Task<PeripheralModel[]> LoadChipDefinitionAsync(string chipName)
{
    // 優先級 1: 檔案系統
    string filePath = Path.Combine(baseDir, "chips", $"{chipName}.json");
    if (File.Exists(filePath))
    {
        return ParseJsonFile(filePath);
    }

    // 優先級 2: 嵌入式資源
    string resourceName = $"GmtTestTool.chips.{chipName}.json";
    using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
    if (stream != null)
    {
        return ParseJsonFromStream(stream);
    }

    throw new FileNotFoundException($"找不到晶片定義檔: {chipName}");
}
```

---

### 8.3 自動選擇邏輯 (OPT-2)

**Template Method Pattern**:
```csharp
// ChipFamilyViewModelBase (抽象基類)
public async Task LoadAvailableChipsAsync()
{
    var chips = await GetAvailableChipsAsync();
    AvailableChips = new ObservableCollection<ChipInfo>(chips);

    // 自動選擇上次使用的晶片
    var settings = SystemSettings.Load();
    if (!string.IsNullOrEmpty(settings.ChipName))
    {
        var chip = chips.FirstOrDefault(c => c.Name == settings.ChipName);
        if (chip != null)
        {
            SelectedChip = chip;
        }
    }
}
```

**實作類別**:
- `MxxxxViewModel`: 載入 `chips/MXXXX.json`
- `GxxxxViewModel`: 載入 `chips/GXXXX.json`
- `GenericChipFamilyViewModel`: 載入所有 `chips/*.json`

---

## 啟動時序圖

```mermaid
sequenceDiagram
    participant User
    participant App as App.OnStartup
    participant DI as DI Container
    participant Main as MainWindow
    participant Console as ConsoleWindow
    participant MVM as MainViewModel
    participant USB as UsbConnectionViewModel
    participant UsbMgr as UsbDeviceManager
    participant HW as HardwareInitService
    participant Chip as ChipDefinitionLoader

    User->>App: 執行應用程式
    App->>App: Mutex 檢查 (單實例)
    App->>App: 全域例外處理設置
    App->>App: Registry 初始化
    App->>App: 全域熱鍵註冊

    App->>DI: 建立 ServiceCollection
    App->>DI: AddApplicationServices()
    DI-->>App: ServiceProvider

    par 平行化啟動任務 (OPT-4)
        App->>DI: RegistryCacheService.InitializeAsync()
        App->>DI: SystemPowerService.PreventSleep()
    end

    App->>Main: GetRequiredService<MainWindow>()
    Main->>Main: 恢復視窗位置 (OPT-5)

    App->>MVM: OpenConsoleCommand.Execute() (OPT-1)
    MVM->>Console: 建立並顯示控制台
    Console->>Console: 恢復視窗位置 (OPT-5)

    App->>Main: Show()
    Main->>MVM: InitializeCommand 觸發

    MVM->>USB: 等待 InitialDetectionTask
    USB->>UsbMgr: ScanDevicesAsync()
    UsbMgr-->>USB: 裝置清單

    USB->>UsbMgr: StartGlobalMonitoring() (如果 AutoConnect)

    loop USB 監控 (背景執行緒)
        UsbMgr->>UsbMgr: 掃描 USB 裝置
        UsbMgr->>USB: DevicePluggedIn 事件
        USB->>USB: ShowProgressAndAutoDetectAsync()
        USB->>UsbMgr: ConnectAsync()
        UsbMgr-->>USB: 連接成功
    end

    USB->>USB: QueryFirmwareVersionAsync()
    USB->>UsbMgr: SendCommand("VERSION?\n")
    UsbMgr-->>USB: 韌體版本

    USB->>HW: InitializeHardwareAsync()
    HW->>HW: InitializeGpioAsync()
    HW->>HW: InitializeI2cAsync()
    HW->>HW: InitializePwmTimer0Async()
    HW-->>USB: 初始化完成

    MVM->>MVM: RouteToChipFamilyAsync()
    MVM->>Chip: LoadChipDefinitionAsync()
    Chip->>Chip: 檢查快取
    Chip->>Chip: 解析 JSON
    Chip->>Chip: 建立 RegisterTree
    Chip-->>MVM: 晶片定義

    MVM-->>User: 應用程式就緒
```

---

## 關鍵最佳化點

### 🚀 OPT-1: 啟動流程可觀察性增強

**~~問題~~**: ~~控制台延遲開啟，早期日誌不可見~~
**已過時**: OPT-6 調整了啟動順序，控制台現在在 MainWindow 之後開啟

**OPT-6 新設計**:
```csharp
// App.xaml.cs Line 125-136
var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
mainWindow.Show();  // 先顯示 MainWindow
logger.Information("=== 應用程式啟動完成 ===");

var mainViewModel = ServiceProvider.GetRequiredService<MainViewModel>();
mainViewModel.OpenConsoleCommand.Execute(null);  // 再開啟 ConsoleWindow
```

**效益**: 
- 使用者可以看到完整的啟動日誌
- ConsoleWindow 能正確定位到 MainWindow 右側
- 改善除錯體驗

---

### 🚀 OPT-6: 視窗定位時序修復 (NEW)

**問題**: ConsoleWindow 定位到錯誤位置（螢幕右上角或與 MainWindow 重疊）

**根本原因**:
- `App.xaml.cs` Line 80 原先在 MainWindow 創建之前執行 `OpenConsoleCommand`
- ConsoleWindow 嘗試讀取 `Application.Current.MainWindow.Left` 時，MainWindow 尚未顯示
- MainWindow 的位置可能尚未確定或為預設值 (0, 0)

**解決方案**:

1. **啟動順序調整** (`App.xaml.cs`):
   ```csharp
   // ✅ 正確順序
   var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
   mainWindow.Show();  // 先顯示 MainWindow，確保位置已設定
   
   var mainViewModel = ServiceProvider.GetRequiredService<MainViewModel>();
   mainViewModel.OpenConsoleCommand.Execute(null);  // 再開啟 ConsoleWindow
   ```

2. **MainWindow 固定定位** (`MainWindow.xaml.cs`):
   ```csharp
   public MainWindow(MainViewModel mainViewModel)
   {
       InitializeComponent();
       DataContext = mainViewModel;
       
       // 建構子中立即設定位置
       const int margin = 50;
       Left = SystemParameters.VirtualScreenLeft + margin;
       Top = SystemParameters.VirtualScreenTop + margin;
   }
   ```
   
   **XAML**:
   ```xml
   <Window WindowStartupLocation="Manual" ...>
   ```

3. **三重觸發定位機制** (`MainViewModel.cs`):
   ```csharp
   [RelayCommand]
   private void OpenConsole()
   {
       // ... 創建 ConsoleWindow ...
       _consoleWindow.Show();
       
       // 1. 立即觸發
       PositionConsoleWindowToRightOfMainWindow();
       
       // 2. Loaded 事件觸發
       void OnConsoleLoaded(object? sender, RoutedEventArgs e)
       {
           PositionConsoleWindowToRightOfMainWindow();
           _consoleWindow.Loaded -= OnConsoleLoaded;
       }
       _consoleWindow.Loaded += OnConsoleLoaded;
       
       // 3. 延遲觸發 (備援)
       _consoleWindow.Dispatcher.BeginInvoke(
           new Action(PositionConsoleWindowToRightOfMainWindow),
           DispatcherPriority.ContextIdle);
   }
   ```

**定位邏輯** (`PositionConsoleWindowToRightOfMainWindow`):
- **策略 1**: 嘗試定位在 MainWindow 右側 (10px 間距)
- **策略 2**: 右側空間不足時，嘗試左側
- **策略 3**: 左右都沒空間時，緊貼螢幕右邊緣
- **邊界檢查**: 確保視窗完全在螢幕可見範圍內

**效益**:
- ✅ ConsoleWindow 正確定位到 MainWindow 右側
- ✅ 解決視窗重疊問題
- ✅ 三重觸發機制確保定位成功（容錯性高）
- ✅ 詳細日誌記錄便於偵錯

**影響的檔案**:
- `App.xaml.cs` (Line 125-136)
- `Views/MainWindow.xaml` (`WindowStartupLocation="Manual"`)
- `Views/MainWindow.xaml.cs` (建構子設定位置)
- `ViewModels/MainViewModel.cs` (`OpenConsole()`, `PositionConsoleWindowToRightOfMainWindow()`)

#### OPT-6.1: 視窗位置和大小記憶 (2026-01-26)

**新增功能**: Console Window 和 PWM Test Window 現在支援位置和大小記憶

**實作機制**:

1. **記憶欄位** (`MainViewModel.cs`):
   ```csharp
   // Console Window 記憶設定（僅在應用程式執行期間有效）
   private double? _rememberedConsoleLeft;
   private double? _rememberedConsoleTop;
   private double? _rememberedConsoleWidth;
   private double? _rememberedConsoleHeight;
   
   // PWM Test Window 記憶設定（僅在應用程式執行期間有效）
   private double? _rememberedPwmLeft;
   private double? _rememberedPwmTop;
   private double? _rememberedPwmWidth;
   private double? _rememberedPwmHeight;
   ```

2. **記憶邏輯** (關閉時):
   ```csharp
   _consoleWindow.Closed += (s, e) =>
   {
       if (_consoleWindow != null)
       {
           _rememberedConsoleLeft = _consoleWindow.Left;
           _rememberedConsoleTop = _consoleWindow.Top;
           _rememberedConsoleWidth = _consoleWindow.ActualWidth;
           _rememberedConsoleHeight = _consoleWindow.ActualHeight;
       }
       _consoleWindow = null;
   };
   ```

3. **恢復邏輯** (重新開啟時):
   ```csharp
   if (_rememberedConsoleLeft.HasValue && _rememberedConsoleTop.HasValue &&
       _rememberedConsoleWidth.HasValue && _rememberedConsoleHeight.HasValue)
   {
       // 使用記住的位置和大小
       // (使用 Loaded 事件 + Dispatcher 確保執行)
   }
   else
   {
       // 第一次開啟，使用 OPT-6 自動定位邏輯
   }
   ```

**特性**:
- ✅ **會話內記憶**: 在應用程式執行期間記住視窗調整
- ✅ **重啟清空**: 應用程式重啟後恢復預設設定
- ✅ **無持久化**: 使用私有欄位，不寫入檔案或登錄檔
- ✅ **雙視窗支援**: Console (900x600) 和 PWM Test (480x350)

**使用情境**:
1. **首次開啟**: 自動定位到主視窗右側（OPT-6 邏輯）
2. **調整後重開**: 恢復到上次的位置和大小
3. **應用程式重啟**: 清空記憶，重新使用預設定位

---

### 🚀 OPT-1: 啟動流程可觀察性增強 (已整合至 OPT-6)

---

### 🚀 OPT-2: 晶片選擇邏輯統一化

**問題**: GenericChipFamilyViewModel 缺少自動選擇邏輯

**解決方案**: 建立 `ChipFamilyViewModelBase` 抽象基類 (Template Method Pattern)

**效益**:
- 消除 ~200 行重複代碼
- 所有晶片系列行為一致
- GenericFamily 獲得完整的自動選擇功能

---

### 🚀 OPT-3: 錯誤處理與降級機制

**問題**: JSON 載入失敗無回退機制

**解決方案**: 嵌入式資源回退
```csharp
// 優先級 1: 檔案系統
if (File.Exists(filePath)) { ... }

// 優先級 2: 嵌入式資源
using var stream = Assembly.GetManifestResourceStream(resourceName);
if (stream != null) { ... }
```

**效益**: 提升穩定性，確保應用程式在檔案缺失時仍可運行

---

### 🚀 OPT-4: 啟動時間效能優化

**問題**: 啟動任務串行執行，耗時長

**解決方案**: 並行化獨立任務
```csharp
var startupTasks = new List<Task>();
startupTasks.Add(Task.Run(async () => await cacheService.InitializeAsync()));
startupTasks.Add(Task.Run(() => powerService.PreventSleep()));
Task.WaitAll(startupTasks.ToArray());
```

**關鍵修復**: 啟動任務中使用 `Debug.WriteLine` 取代 Logger (避免死鎖)

**效益**: 總啟動時間減少 15% (1420ms → 1210ms)

---

### 🚀 OPT-5: 配置管理與持久化

**問題**: 使用者偏好（USB VID/PID、視窗位置）未持久化

**解決方案**:
1. 擴展 `SystemSettings` (UsbConnectionSettings, WindowLayoutSettings)
2. 建立 `UserPreferencesService` (參考 I2cConfigService)
3. 整合 `UsbConnectionViewModel` (自動保存/載入)
4. 整合 `MainWindow`/`ConsoleWindow` (視窗位置持久化)

**效益**:
- 節省每日 2-3 分鐘重複配置時間
- 改善使用者體驗（記住上次狀態）
- 支援多螢幕場景

---

## 配置檔案清單

| 檔案 | 路徑 | 用途 | 載入時機 |
|:---|:---|:---|:---|
| `appsettings.json` | 專案根目錄 | 系統全域設定 (晶片、USB、視窗、I2C、UART、PWM) | App 啟動 |
| `usbconfig.json` | 嵌入式資源 (`configuration/`) | USB 裝置掃描列表 | UsbConnectionViewModel 建構 |
| ~~`i2cconfig.json`~~ | ~~`configuration/`~~ | ~~已遷移至 `appsettings.json`~~ | ~~已淘汰 (OPT-6)~~ |
| ~~`uartconfig.json`~~ | ~~`configuration/`~~ | ~~已遷移至 `appsettings.json`~~ | ~~已淘汰 (OPT-6)~~ |
| ~~`pwmconfig.json`~~ | ~~`configuration/`~~ | ~~已遷移至 `appsettings.json`~~ | ~~已淘汰 (OPT-6)~~ |
| `gpioconfig.json` | `configuration/` | GPIO 配置 | GPIO 初始化 |
| `MXXXX.json` | `chips/` | MXXXX 晶片定義 | MxxxxViewModel 初始化 |
| `GXXXX.json` | `chips/` | GXXXX 晶片定義 | GxxxxViewModel 初始化 |
| `{ChipName}.json` | `chips/` | 通用晶片定義 | GenericChipFamilyViewModel 初始化 |

---

## 關鍵時間節點

| 階段 | 預估時間 | 累計時間 |
|:---|:---:|:---:|
| App.OnStartup (Mutex + 全域設置) | 50ms | 50ms |
| DI 容器建立與服務註冊 | 150ms | 200ms |
| 平行化啟動任務 (OPT-4) | 300ms | 500ms |
| 主視窗建立與控制台開啟 | 200ms | 700ms |
| MainViewModel 初始化 | 100ms | 800ms |
| USB 裝置掃描 | 200ms | 1000ms |
| **總計 (無 USB 連接)** | - | **~1.0s** |
| USB 自動連接 (5 秒超時) | 0-5000ms | +0-5s |
| 韌體版本查詢 | 500ms | +0.5s |
| 硬體初始化序列 | 1000ms | +1s |
| 晶片定義載入 | 300ms | +0.3s |
| **總計 (有 USB 連接)** | - | **~2.8s** |

---

## 疑難排解

### 問題 1: 啟動時應用程式無回應

**可能原因**:
1. OPT-4 死鎖 (Logger 在平行任務中調用)
2. USB 裝置掃描阻塞 UI Thread

**解決方案**:
- 檢查啟動任務是否使用 `Debug.WriteLine` 而非 Logger
- 確認 USB 掃描在非同步執行緒上執行

---

### 問題 2: 晶片定義載入失敗

**可能原因**:
1. JSON 檔案格式錯誤
2. 嵌入式資源未正確編譯

**解決方案**:
- 檢查 JSON 語法 (使用線上驗證工具)
- 確認 `.csproj` 中包含 `<EmbeddedResource Include="chips\*.json" />`

---

### 問題 3: USB 裝置無法自動連接

**可能原因**:
1. `appsettings.json` 中 `autoConnectEnabled = false`
2. `usbconfig.json` 缺少裝置定義（嵌入式資源或檔案系統覆蓋）

**解決方案**:
- 檢查 `appsettings.json` 的 `usbConnection.autoConnectEnabled` 欄位
- 確認 `usbconfig.json` 的 `scanDevices` 列表包含目標裝置
- 注意：`usbconfig.json` 已設為嵌入式資源，可在輸出目錄放置覆蓋檔案

---

## 附錄

### A. 相關文件

| 文件 | 路徑 | 說明 |
|:---|:---|:---|
| 優化計劃 | `docs/CHIP_INITIALIZATION_OPTIMIZATION_PLAN.md` | 8 項優化方案詳細說明 |
| OPT-2 詳細 | `docs/OPT2_README.md` | 晶片選擇邏輯統一化實作 |
| DI 架構 | `docs/WPF_DI_DataContext綁定機制.md` | 依賴注入架構說明 |
| USB 通訊 | `docs/USB_HID自動偵測與讀寫流程.md` | USB HID 通訊流程 |
| HID 解析器 | `docs/HID_REPORT_PARSER_實作說明.md` | HID 事件驅動讀取機制 |

### B. 關鍵類別清單

| 類別 | 檔案 | 用途 |
|:---|:---|:---|
| `App` | `App.xaml.cs` | 應用程式入口 |
| `ServiceCollectionExtensions` | `Services/Infrastructure/ServiceCollectionExtensions.cs` | DI 服務註冊 |
| `MainViewModel` | `ViewModels/MainViewModel.cs` | 主視窗邏輯 |
| `UsbConnectionViewModel` | `ViewModels/UsbConnectionViewModel.cs` | USB 連接管理 |
| `UsbDeviceManager` | `Services/Infrastructure/UsbDeviceManager.cs` | USB 裝置管理 |
| `HardwareInitializationService` | `Services/Infrastructure/HardwareInitializationService.cs` | 硬體初始化 |
| `ChipDefinitionLoader` | `Services/Data/ChipDefinitionLoader.cs` | 晶片定義載入 |
| `UserPreferencesService` | `Services/Infrastructure/UserPreferencesService.cs` | 使用者偏好持久化 (OPT-5) |

---

**文件維護者**: Claude Code
**最後更新**: 2026-01-28
**版本**: 1.1

---

## 版本歷史

### v1.1 (2026-01-28)
- ✅ 更新配置檔案架構（OPT-6: 統一配置整合）
  - `appsettings.json` 位置變更：`configuration/` → 專案根目錄
  - I2C/UART/PWM 配置已整合至 `appsettings.json`
  - 舊配置檔案（`i2cconfig.json`, `uartconfig.json`, `pwmconfig.json`）已淘汰
- ✅ 更新 `usbconfig.json` 為嵌入式資源
  - 不再複製到輸出目錄
  - 支援使用者覆蓋（可在輸出目錄放置覆蓋檔案）
- ✅ 新增 UsbDeviceManager 執行緒安全修復說明
  - Snapshot Pattern 使用範例
  - TOCTOU 錯誤防範
- ✅ 新增 RegisterViewViewModel UART 配置遷移說明
  - 完成 OPT-6 遷移，移除直接存取 `uartconfig.json`
  - 改用 `UartConfigService` 統一管理

### v1.0 (2026-01-24)
- 初始版本，詳細記錄應用程式啟動流程
