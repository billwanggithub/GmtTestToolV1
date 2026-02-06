# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 📑 目錄

- [快速參考卡](#快速參考卡)
- [快速開始](#快速開始)
- [專案概覽](#專案概覽)
- [核心架構](#核心架構)
- [開發規範](#開發規範)
- [常見工作流程](#常見工作流程)
- [效能與最佳化](#效能與最佳化)
- [常見陷阱與解決方案](#常見陷阱與解決方案)
- [文件索引](#文件索引)

---

## ⚡ 快速參考卡

### 必須記住的規則

1. ViewModel 必須是 `partial class` + 使用 `[ObservableProperty]`/`[RelayCommand]`
2. 所有服務透過建構子注入（禁止 `new` 實例化）
3. TextBox 綁定必須使用 `UpdateSourceTrigger=LostFocus`
4. HID 讀取必須使用事件驅動（禁止輪詢迴圈）
5. MXXXX 晶片在 User Mode 必須使用 `ShouldHideRegisterDetails()`
6. 啟動階段禁止使用 Logger（使用 `Debug.WriteLine`）
7. 子視窗不設定 `Owner` 屬性
8. `SemaphoreSlim` 不是可重入鎖（使用 "Core" 模式分離帶鎖和不帶鎖的實現）

### 緊急救援

- **死鎖**：檢查 `Task.WaitAll()` + Logger 組合 → 改用 `await Task.WhenAll()` 或 `Debug.WriteLine`
- **NullReferenceException**：檢查多執行緒共享欄位 → 使用 Snapshot Pattern（局部變數快照）
- **日誌爆炸**：檢查多晶片模式快取共享 → 獨立模式禁用快取（`_disableGlobalSync = true`）
- **UI 卡頓**：檢查 ScottPlot 是否使用 `Dispatcher.BeginInvoke(..., DispatcherPriority.Background)`
- **重複鎖定**：檢查鎖內部是否調用其他獲取同一鎖的方法 → 建立不帶鎖的 `XxxCore()` 方法

### 關鍵檔案位置

- **依賴注入設定**：`Services/Infrastructure/ServiceCollectionExtensions.cs`
- **硬體服務**：`Services/Hardware/I2cOverHidService.cs`, `UartOverHidService.cs`
- **主 ViewModel**：`ViewModels/MainViewModel.cs`
- **暫存器邏輯**：`ViewModels/RegisterViewViewModel.cs`
- **暫存器輔助服務**：
  - `Helpers/RegisterTreeFilter.cs` - 樹狀過濾
  - `Helpers/I2cAddressResolver.cs` - I2C 位址解析
  - `Helpers/RegisterViewHelper.cs` - CRC 和工具方法
  - `Services/JsonExportService.cs` - JSON 匯出
  - `Services/RegisterBatchOperationService.cs` - 批次操作
- **配置管理**：`Services/Infrastructure/ConfigurationManager.cs`
- **日誌服務**：`Services/Logger.cs`
- **USB 管理**：`Services/Infrastructure/UsbDeviceManager.cs`

### 常用除錯點

- **晶片載入**：`RegisterViewViewModel.LoadChipDefinition()` (line ~1690)
- **暫存器讀取**：`RegisterViewViewModel.ReadSingleRegister()` (line ~3060)
- **暫存器寫入**：`RegisterViewViewModel.WriteSingleRegister()` (line ~3106)
- **USB 連線**：`UsbDeviceManager.ConnectAsync()` (line ~180)
- **I2C 通訊**：`I2cOverHidService.ReadRegisterAsync()` (line ~310)

---

## 快速開始

### 建置和執行

```bash
# 還原套件
dotnet restore

# 建置專案
dotnet build

# 執行應用程式
dotnet run

# 發佈單一執行檔（包含所有依賴）
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

### 測試

```bash
# 執行所有測試
dotnet test

# 執行特定測試專案
dotnet test GmtTestTool.Tests

# 執行單一測試類別
dotnet test --filter "FullyQualifiedName~GmtTestTool.Tests.TestClassName"

# 執行單一測試方法
dotnet test --filter "FullyQualifiedName~GmtTestTool.Tests.TestClassName.TestMethodName"

# 產生覆蓋率報告
dotnet test --collect:"XPlat Code Coverage"

# 詳細輸出（查看測試執行細節）
dotnet test --verbosity detailed
```

### 偵錯

- **ConsoleWindow**：即時日誌（Debug/Info/Warning/Error），檢視 → Console
- **日誌級別**：`appsettings.json` → `Logging.MinimumLevel`（Verbose/Debug/Information/Warning/Error）
- **USB 連線**：檢查 `UsbDeviceManager._currentDevice`、`usbconfig.json` VID/PID
- **I2C 通訊**：檢查 `I2cConfigService.CurrentConfig.DeviceAddress/Clock`
- **暫存器載入**：檢查 `chips/` JSON 格式、`EmbeddedResourceHelper.GetAvailableChips()`
- **UI 卡頓**：確認 ScottPlot 用 `DispatcherPriority.Background`、硬體通訊用 `async/await`

### 可用的 Slash Commands

| 命令 | 用途 | 檔案位置 |
|------|------|----------|
| `/code-review` | 自動化程式碼稽核（平行多代理） | `.claude/commands/` |
| `/frontend-design` | 引導建立現代化網頁介面 | `.claude/commands/` |
| `/update-docs` | 更新專案文件（README, PROJECT_STATUS, CLAUDE.md） | `.claude/commands/` |
| `/wpf-html-sync` | 稽核 WPF ↔ HTML 同步錯誤 | `.claude/commands/` |
| `/add-new-chip` | 自動化新增晶片實作流程 | `.claude/commands/` |

### 清理作業

**自動清理保留檔名**：清除 Windows 保留檔名（NUL, CON, PRN 等）

```bash
# 手動刪除（PowerShell）
del "\\?\D:\github\Motor_Test_APP\GmtTestToolWrokspace\GmtTestToolV1\nul"
```

### 技術堆疊

| 項目 | 技術 | 版本 |
|-----|------|------|
| **框架** | .NET | 9.0 Windows |
| **UI** | WPF | - |
| **MVVM** | CommunityToolkit.Mvvm | 8.4.0 |
| **DI** | Microsoft.Extensions.DependencyInjection | 10.0.1 |
| **日誌** | Serilog | 4.3.0 |
| **序列化** | Newtonsoft.Json | 13.0.4 |
| **硬體通訊** | HidSharp, System.IO.Ports | 2.1.0, 9.0.0 |
| **繪圖** | ScottPlot.WPF | 5.1.x |

---

## 專案概覽

### 用途

用於視覺化和編輯微控制器暫存器的 WPF 桌面應用程式，使用 MVVM 架構。

### 支援的裝置

- 原始設計：STM32F411
- 現在支援：多種 MCU 系列（M8322, M8421 等）
- 暫存器定義：JSON 格式（嵌入式資源 + 檔案系統覆蓋）

### 專案結構

```
GmtTestTool/
├── Models/              # 資料模型（繼承 ObservableObject）
├── ViewModels/          # MVVM ViewModel（使用 Source Generators）
├── Views/               # WPF 視圖（Windows + UserControls）
├── Services/            # 硬體通訊、日誌、工具服務
├── Converters/          # WPF 值轉換器
├── Helpers/             # 工具類別
├── Resources/           # XAML 資源字典
├── chips/               # 晶片定義 JSON（嵌入式資源）
└── docs/                # 技術文件
```

---

## 核心架構

### 1. MVVM 與 Source Generators

#### 屬性定義（必須使用）

```csharp
// ❌ 錯誤：手動實作
private string _name;
public string Name
{
    get => _name;
    set => SetProperty(ref _name, value);
}

// ✅ 正確：使用 Source Generator
[ObservableProperty]
private string _name;  // 自動生成 Name 屬性
```

#### 命令定義（必須使用）

```csharp
// ❌ 錯誤：手動實作
public ICommand LoadDataCommand { get; }
public MainViewModel()
{
    LoadDataCommand = new RelayCommand(LoadData);
}

// ✅ 正確：使用 Source Generator
[RelayCommand]
private async Task LoadData()
{
    // 自動生成 LoadDataCommand
}

// ✅ 帶條件的命令
[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
private async Task ReadRegister()
{
    // ...
}
private bool CanExecuteHardwareCommands() => IsConnected;
```

#### 必要條件

- ViewModels 必須是 `partial class`
- 私有欄位使用 camelCase + 底線前綴：`_fieldName`
- 生成的屬性為 PascalCase：`FieldName`
- 屬性變更鉤子：`partial void OnPropertyChanged(Type value)`

### 2. 依賴注入（DI）

#### 註冊流程

```
App.OnStartup()
  ↓
ServiceCollection
  ↓
AddApplicationServices()
  ├─ Interfaces & Services (Singleton/Transient)
  ├─ ViewModels (Singleton/Transient)
  └─ Windows (Transient)
  ↓
ServiceProvider
  ↓
GetRequiredService<MainWindow>()
```

#### 服務生命週期

- **Singleton**：`ILogger`, `MainViewModel`, `ConsoleViewModel`, 配置服務（`I2cConfigService`, `UartConfigService`, `PwmConfigService`, `ConfigurationManager`）
- **Transient**：`MainWindow`, `ConsoleWindow`, 子視窗

#### 注入模式

```csharp
// ✅ 正確：透過建構子注入
public class MyViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly IHardwareInterface _hardware;

    public MyViewModel(ILogger logger, IHardwareInterface hardware)
    {
        _logger = logger;
        _hardware = hardware;
    }
}
```

**參考文件**：`WPF_DI_DataContext綁定機制.md`

### 3. 硬體通訊架構

#### 分層架構

```
Application Layer (ViewModel)
    ↓
IHardwareInterface (ReadRegister/WriteRegister)
    ↓
Protocol Layer (UartOverHidService, I2cOverHidService)
    ↓
ITransportLayer (Send/Receive)
    ↓
Transport Layer (UsbHidTransport, UsbCdcTransport)
    ↓
Low-level (HidDeviceInstance, SerialPort)
```

#### 支援的組合

- **UART over USB/HID**：`UartOverHidService` + `UsbHidTransport` (HID 類別)
- **I2C over USB/HID**：`I2cOverHidService` + `UsbHidTransport` (HID 類別)
- **UART over USB/CDC**：`UartOverCdcService` + `UsbCdcTransport` (CDC 類別)

**重要**: HID 和 CDC 是完全不同的 USB 類別，使用不同的驅動和 API

#### 事件驅動的 HID 讀取（關鍵）

⚠️ **禁止使用輪詢迴圈讀取 HID 佇列**

```csharp
// ❌ 錯誤：輪詢
while (true)
{
    if (queue.TryDequeue(out var data))
    {
        // 處理
    }
    Thread.Sleep(10); // 浪費 CPU
}

// ✅ 正確：事件驅動
var data = await _hidReportParser.WaitForCommandAsync(timeout);
// 使用 SemaphoreSlim，零 CPU 消耗
```

**參考文件**：`USB_HID自動偵測與讀寫流程.md`, `HID_REPORT_PARSER_實作說明.md`

#### MXXXX UART 命令集（A0-A9）

MXXXX 晶片系列透過 UART over HID 支援以下命令（使用 `UART:setb` 格式封裝）：

| 命令 | 格式 | 功能 | 回應 | 實作位置 |
|-----|------|------|------|---------|
| **A2** | `A2[Addr]` | 讀取單一暫存器 | UART 資料流 | `UartOverHidService.cs:340` |
| **A3** | `A3[Addr][Length]` | 讀取多個暫存器 | UART 資料流 | `UartOverHidService.cs:444` |
| **A0** | `A0[Addr][Data...]` | 批次寫入暫存器（隱含長度） | 無 | `UartOverHidService.cs:577` |
| **A1** | `A1[Addr][Length][Data...]` | 批次寫入暫存器（明確長度） | 無 | `UartOverHidService.cs:572` |
| **A6** | `A6` | 重新載入記憶體 | 無 | `UartOverHidService.cs:669` |
| **A7** | `A7[Addr]` | 寫入單個 eFuse 位元組 ⚠️ | 無 | `UartOverHidService.cs:691` |
| **A8** | `A8[Addr][Length]` | 寫入多個 eFuse 位元組 ⚠️ | 無 | `UartOverHidService.cs:746` |
| **A9** | `A9[Data]` | 握手操作 | UART 單位元組 | `UartOverHidService.cs:811` |

**高階包裝**（`MxxxxProtocolService.cs`）：
- `ReloadMemoryDataAsync()` - A6 命令包裝（line 318）
- `ProgramEfuseAsync(addr, length, confirmed)` - A7/A8 命令包裝，包含安全確認機制（line 348）
- `PerformHandshakeAsync(data, expectedResponse)` - A9 命令包裝，包含驗證邏輯（line 412）

⚠️ **eFuse 命令（A7/A8）不可逆**：必須設定 `confirmed = true` 才能執行

**參考文件**：`MXXXX_API_REFERENCE.md`, `UART_OVER_HID_COMMAND_FLOW.md`

### 4. 資料流程

#### 晶片載入流程

```
MXXXX.json
  ↓ GetAvailableChips()
ChipInfo[] (ComboBox)
  ↓ 使用者選擇
ParseJsonFile(chipName)
  ↓
PeripheralModel[]
  ↓
RegisterItemViewModel (TreeView)
```

#### JSON 格式

```json
{
  "devices": [
    {
      "name": "M8322 Series",
      "chips": [
        {
          "name": "M8322CA",
          "hardwareVersion": "1.0",
          "peripherals": [...]
        }
      ]
    }
  ]
}
```

**嵌入式資源優先級**：檔案系統 → 嵌入式資源

---

## 開發規範

### 1. XAML 佈局規範

#### 佈局原則

```xml
<!-- ✅ 正確：使用 DockPanel 進行區塊劃分 -->
<DockPanel>
    <Menu DockPanel.Dock="Top"/>
    <StatusBar DockPanel.Dock="Bottom"/>
    <ContentControl DockPanel.Dock="Left" Width="200"/>
    <ContentControl/> <!-- 主要內容，自動填滿 -->
</DockPanel>

<!-- ⚠️ 避免：Grid 嵌套超過 3 層 -->
```

#### TextBox 綁定規範

```xml
<!-- ✅ 正確：使用 LostFocus 觸發更新 -->
<TextBox Text="{Binding Value, UpdateSourceTrigger=LostFocus}"/>

<!-- ❌ 錯誤：預設（失去焦點時才更新） -->
<TextBox Text="{Binding Value}"/>

<!-- ⚠️ 例外：需即時驗證時才使用 PropertyChanged -->
<TextBox Text="{Binding Value, UpdateSourceTrigger=PropertyChanged}"/>
<!-- 必須註明原因 -->
```

#### Enter 鍵觸發 LostFocus

```csharp
private void TextBox_KeyDown(object sender, KeyEventArgs e)
{
    if (e.Key == Key.Enter && sender is TextBox textBox)
    {
        textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        e.Handled = true;
    }
}
```

### 2. 錯誤處理規範

```csharp
[RelayCommand]
private async Task SaveData()
{
    try
    {
        // 業務邏輯
        await _service.SaveAsync(data);
    }
    catch (ValidationException ex)
    {
        // 使用者錯誤：顯示提示，不記錄
        await _dialogService.ShowErrorAsync(ex.Message);
    }
    catch (Exception ex)
    {
        // 系統錯誤：記錄並顯示通用訊息
        _logger.Error(ex, "儲存資料時發生錯誤");
        await _dialogService.ShowErrorAsync("儲存失敗，請稍後再試");
    }
}
```

### 3. 啟動時 Logger 使用規範 (OPT-4 經驗)

⚠️ **禁止在平行啟動任務中調用 Logger**

```csharp
// ❌ 錯誤：啟動任務中調用 Logger 會導致死鎖
Task.Run(async () => {
    var service = ServiceProvider.GetRequiredService<IMyService>();
    await service.InitializeAsync();
    Logger.Information("初始化完成");  // 死鎖風險！
});
Task.WaitAll(tasks);  // UI Thread 被阻塞

// ✅ 正確：使用 Debug.WriteLine 避免 UI Thread 依賴
Task.Run(async () => {
    var service = ServiceProvider.GetRequiredService<IMyService>();
    await service.InitializeAsync();
    System.Diagnostics.Debug.WriteLine("[Startup] 初始化完成");
});
Task.WaitAll(tasks);  // 安全
```

**原因**:
- Logger 可能觸發 `ConsoleViewModel` 的 UI 更新
- UI 更新需要 Dispatcher.Invoke 到 UI Thread
- 如果 UI Thread 被 `Task.WaitAll()` 阻塞 → 死鎖

**最佳實務**:
1. 啟動階段使用 `Debug.WriteLine` 記錄關鍵事件
2. 主視窗顯示後再使用 Logger 記錄摘要
3. 或改用 `await Task.WhenAll()` (非阻塞) 取代 `Task.WaitAll()`

**參考**: OPT-4 Deadlock Fix (Commits: fec98db, b4c6e52)

### 4. DI 容器服務初始化順序（關鍵）

⚠️ **RegistryCacheService 必須在任何其他服務之前初始化**

**問題**：`OperationModeService` 從 Registry 快取讀取操作模式，但如果快取尚未初始化，會讀取到預設值 (UserMode)。

```csharp
// ❌ 錯誤：在 Initialize() 之前獲取 Logger 會觸發服務創建
ServiceProvider = services.BuildServiceProvider();
var logger = ServiceProvider.GetRequiredService<ILogger>();  // 觸發 OperationModeService 創建
// ...
cacheService.Initialize();  // 太晚了！OperationModeService 已經讀取了空快取

// ✅ 正確：在獲取任何服務之前先初始化 Registry 快取
ServiceProvider = services.BuildServiceProvider();
var cacheService = ServiceProvider.GetRequiredService<IRegistryCacheService>();
cacheService.Initialize();  // 必須第一個執行
var logger = ServiceProvider.GetRequiredService<ILogger>();  // 現在安全
```

**原因**:
- `LoggerService` 構造函數會延遲獲取 `OperationModeService`
- `OperationModeService` 構造函數立即從 Registry 快取讀取 `OperationMode`
- 如果快取未初始化 (`count=0`)，`GetValue()` 返回預設值 (0 = UserMode)
- 操作模式無法從 Registry 持久化恢復

**初始化順序時間線**:
1. ✅ `BuildServiceProvider()` - 創建 DI 容器
2. ✅ `RegistryCacheService.Initialize()` - 從 Registry 載入所有值到快取
3. ✅ `GetRequiredService<ILogger>()` - 安全：快取已就緒
4. ✅ `OperationModeService` 構造 - 從快取讀取正確的 OperationMode 值

**參考**: App.xaml.cs (line 68-77), 2026-02-03 修復

### 5. 多執行緒安全規範

#### 競爭條件（Race Condition）防範

⚠️ **禁止直接在多執行緒環境中檢查並使用共享欄位**

```csharp
// ❌ 錯誤：TOCTOU（Time-Of-Check to Time-Of-Use）錯誤
public async Task DisconnectAsync()
{
    if (_currentDevice != null)  // ← 檢查
    {
        // 另一個執行緒可能在此處將 _currentDevice 設為 null
        await _currentDevice.StopAsync();  // ← NullReferenceException！
        _currentDevice.Dispose();
    }
}

// ✅ 正確：使用 Snapshot Pattern（局部變數快照）
public async Task DisconnectAsync()
{
    var device = _currentDevice;  // ← 快照（複製引用）
    if (device != null)
    {
        await device.StopAsync();  // ← 安全：使用快照
        device.Dispose();
        _currentDevice = null;  // ← 最後才清空
    }
}
```

**原理**：
- 在 C# 中，賦值運算子會複製**引用**（reference），而非物件本身
- 局部變數 `device` 保存原始引用，即使另一個執行緒將 `_currentDevice` 設為 `null`，`device` 仍然有效
- 這種模式稱為 **Snapshot Pattern**，是避免 TOCTOU 錯誤的標準做法

**適用場景**：
- 事件取消訂閱（`-=` 運算子）
- 資源釋放（`Dispose()`）
- 連接斷開（`Disconnect()`）
- 任何需要多步驟操作的共享欄位

#### 鎖定（Locking）最佳實踐

```csharp
// ✅ 正確：使用 SemaphoreSlim 進行非同步鎖定
private readonly SemaphoreSlim _lock = new(1, 1);

public async Task SaveAsync()
{
    await _lock.WaitAsync();
    try
    {
        await SaveAsyncCore();  // ← 調用不帶鎖的核心方法
    }
    finally
    {
        _lock.Release();
    }
}

// ✅ 核心方法不包含鎖（避免重複鎖定）
private async Task SaveAsyncCore()
{
    // 實際的儲存邏輯
}
```

**重要警告**：
- `SemaphoreSlim` **不是可重入鎖**（non-recursive lock）
- 同一個執行緒不能兩次獲取同一個 `SemaphoreSlim`
- 使用 "Core" 模式分離帶鎖和不帶鎖的實現

**參考**：
- OPT-6 死鎖修復（BaseConfigService.cs）
- UsbDeviceManager Thread Safety Fix（2026-01-27）

### 5. 視窗管理規範

**重要：子視窗不設定 Owner**

```csharp
// ❌ 錯誤：設定 Owner 會導致視窗層級問題
_childWindow.Owner = Application.Current.MainWindow;

// ✅ 正確：無 Owner，依賴明確清理
_childWindow = _serviceProvider.GetRequiredService<ChildWindow>();
_childWindow.Closed += (s, e) => { _childWindow = null; };
_childWindow.Show();
```

**MainWindow.Closing 處理**：

```csharp
private void MainWindow_Closing(object? sender, CancelEventArgs e)
{
    if (DataContext is MainViewModel viewModel)
    {
        viewModel.CloseAllChildWindows();
    }
}
```

### 6. 設計時資料支援

```csharp
// ViewModel 建構子
public MyViewModel()
{
    if (DesignerProperties.GetIsInDesignMode(new DependencyObject()))
    {
        // 提供範例資料供設計器預覽
        Items.Add(new Item { Name = "預覽項目" });
    }
}
```

```xml
<!-- XAML -->
<UserControl d:DataContext="{d:DesignInstance Type=local:MyViewModel}">
```

**參考文件**：`DESIGN_TIME_DATA.md`

### 7. 日誌隱私保護規範

⚠️ **MXXXX 晶片在 User Mode 下必須隱藏暫存器位址和數值**

- **範圍**：僅 MXXXX 晶片 + User Mode（其他晶片/模式不受影響）
- **方法**：使用 `ShouldHideRegisterDetails()` 檢查後決定日誌內容
- **適用位置**：ReadSingleRegister、WriteSingleRegister、PerformAutoWriteIfNeeded、VerifyRegisterWrite
- **隱藏時**：僅記錄暫存器名稱（`[R] 讀取暫存器 REG_CTRL`）
- **未隱藏時**：記錄完整位址和數值（`[R] 讀取 0x0010 = 0x5A`）

**完整文件**：`docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md`

---

## OPT-6: 配置整合架構 (快速參考)

統一配置服務架構，將 I2C/UART/PWM 配置整合到 `appsettings.json`。

### 核心概念

- **統一儲存**：所有配置在 `appsettings.json`
- **服務層次**：`IConfigService<T>` → `BaseConfigService<T>` → 具體服務
- **事件同步**：跨視圖自動同步配置變更

### 關鍵規則

1. 配置服務必須註冊為 **Singleton**
2. 使用 "Core" 模式避免 `SemaphoreSlim` 重複鎖定
3. 啟動階段使用 `Debug.WriteLine`（避免 OPT-4 死鎖）

### 使用範例

```csharp
// 注入配置服務
public MyViewModel(I2cConfigService i2cConfigService)
{
    _i2cConfigService = i2cConfigService;
    _i2cConfigService.ConfigChanged += OnConfigChanged;
}

// 更新配置
await _i2cConfigService.UpdateClockAsync(400000, sender: this);
```

**完整文件**：[OPT6_CONFIGURATION_ARCHITECTURE.md](docs/OPT6_CONFIGURATION_ARCHITECTURE.md)

---

## 常見工作流程

### 新增硬體協定

1. 建立實作 `IHardwareInterface` 的服務類別
2. 注入 `ITransportLayer` 進行通訊
3. 在 `ServiceCollectionExtensions.AddApplicationServices()` 註冊
4. 更新 UI 以允許協定選擇

### 新增視窗

1. 在 `Views/` 建立 XAML + code-behind
2. 在 `ViewModels/` 建立對應的 ViewModel
3. 在 `ServiceCollectionExtensions` 註冊（選擇 Singleton/Transient）
4. ViewModel 透過建構子注入到 Window，設定 `DataContext`
5. **不要**設定 `Owner` 屬性
6. 若需要，在 `MainViewModel.CloseAllChildWindows()` 加入清理邏輯

### 尋找和監控特定欄位

#### 使用標籤（Tag）

```csharp
// 1. 尋找標記的欄位
var fields = RegisterLookupHelper.FindFieldViewModelsByTag(tree, "MotorControl");

// 2. 使用 TaggedFieldsViewModel 監控
var taggedVM = new TaggedFieldsViewModel(logger);
taggedVM.LoadFields(registerTree, new[] { "MotorControl", "Status" });

// 3. 註冊變更動作
taggedVM.RegisterAction("MotorControl", field => {
    _logger.Information($"{field.Name} = {field.NumericValue}");
});
```

**參考文件**：`TaggedFields/TAGGED_FIELDS_DEMO.md`

### 使用晶片定義檔（嵌入式資源）

#### 新增晶片定義

1. 將 JSON 放在 `chips/` 資料夾
2. 在 `.csproj` 中加入：`<EmbeddedResource Include="chips\YourChip.json" />`
3. 建置後會嵌入執行檔

#### 開發時測試

- **選項 1**：放在 `bin/Debug/net9.0-windows/chips/`（覆蓋嵌入式）
- **選項 2**：重新建置更新嵌入式資源

#### 生產環境覆蓋

使用者可在執行檔旁的 `chips/` 資料夾放置自訂 JSON，優先於嵌入式資源。

**參考**：`EmbeddedResourceHelper.cs`

#### 晶片 JSON 架構快速參考

**最小可用範例**：
```json
{
  "devices": [{
    "name": "M8322 Series",
    "chips": [{
      "name": "M8322CA",
      "hardwareVersion": "1.0",
      "addressSize": 8,
      "valueSize": 8,
      "peripherals": [{
        "name": "Control Registers",
        "baseAddress": 0,
        "tag": "",
        "registers": [{
          "name": "CTRL_REG",
          "addressOffset": 0,
          "defaultValue": 0,
          "access": "RW",
          "fields": [
            {"name": "ENABLE", "bitOffset": 0, "bitWidth": 1},
            {"name": "MODE", "bitOffset": 1, "bitWidth": 2,
             "options": [{"value": 0, "label": "Mode 0"}]}
          ]
        }]
      }]
    }]
  }]
}
```

**關鍵欄位**：`addressSize/valueSize` (顯示寬度), `baseAddress` (周邊基址), `access` (RW/RO/WO), `tag: "backdoor"` (僅 Engineering Mode 顯示)

**完整指南**：[CHIP_DEFINITION_GUIDE.md](docs/CHIP_DEFINITION_GUIDE.md) - 包含詳細欄位說明、常見模式、驗證工具

### 晶片特定功能控制

#### GXXXX 選單控制

GXXXX 僅在 Engineering Mode 顯示大部分選單（I2C Test、GPIO Test 所有模式可用）。使用 `MainViewModel` 的 `ShowXxx` 屬性控制，XAML 綁定這些屬性而非直接用 `IsBackDoorOrEngineeringMode`。

**參考**：`docs/spec_walkthrough/GXXXX_QUICK_REFERENCE.md`

#### G8202P AutoWrite 機制

⚠️ **僅更新 `Register.Value`，禁止手動調用 `WriteRegisterCommand`**（會造成重複寫入）

```csharp
// ✅ 正確：僅更新值，讓 AutoWrite 處理硬體寫入
_vpos1Lsb.Register.Value = newValue;  // 觸發 ValueChangedByUser → AutoWrite
_vpos1Lsb.CheckValueChange();         // 更新 UI 變更標記
```

**參考**：`ViewModels/G8202pViewModel.cs`, `Helpers/VoltageControlHelper.cs`

---

## 效能與最佳化

### 速度曲線切換優化

**問題**：DataTrigger 動態創建 UserControl → 2-5 秒無回應
**解決方案**：預先創建所有控制項 + Visibility 切換（切換時間 <100ms）
**參考**：`docs/SpeedCurve_Performance_Optimization_Summary.md`

### 非同步渲染三原則

1. `Refresh()` 用 `DispatcherPriority.Background`
2. `OnDataContextChanged` 用 `DispatcherPriority.Loaded`
3. 防護旗標：`if (!_isInitialized || _isDrawing) return;`

### I2C 參數同步

跨視圖同步：Register View ↔ `I2cConfigService` ↔ I2C Test View
- 訂閱 `ConfigChanged` 事件，用 `sender` 參數和 `_isUpdatingFromService` 旗標避免循環通知
- **參考**：[OPT6_CONFIGURATION_ARCHITECTURE.md](docs/OPT6_CONFIGURATION_ARCHITECTURE.md)

---

## ⚠️ 緊急救援指南

快速診斷和解決常見問題。完整troubleshooting請參閱 [TROUBLESHOOTING_GUIDE.md](docs/TROUBLESHOOTING_GUIDE.md)

### 快速問題索引

| 症狀 | 快速修復 | 詳細文件 |
|------|---------|---------|
| 操作模式不持久 | Registry 快取未初始化 → 在獲取任何服務前先 Initialize | CLAUDE.md 第 4 節 |
| 啟動時卡住（RegistryCache） | Logger 循環依賴 → 使用延遲初始化 + Debug.WriteLine | CHANGELOG.md 2026-02-04 |
| 啟動時卡住（LoggerService） | OperationModeService 循環依賴 → InitializeModeSubscription() 延遲訂閱 | CHANGELOG.md 2026-02-04 |
| 啟動時卡住（舊問題） | Logger + Task.WaitAll → 使用 Debug.WriteLine | [OPT-4 Fix](docs/OPT4_DEADLOCK_FIX.md) |
| **PGM 循環在 A4 命令卡住** | SendRawUartByteAsync 重複鎖定 → 使用 SendRawUartByteAsyncCore | [Deadlock Fix](docs/DEADLOCK_FIX_SENDRAWUARTBYTEASYNC.md) |
| 30+ 行重複日誌 | 獨立模式禁用快取：`_chipModelCacheService = null` | [LOG-VERBOSITY-FIX](docs/LOG_VERBOSITY_FIX_2026-01-29.md) |
| 斷線時崩潰 | TOCTOU 錯誤 → 使用 Snapshot Pattern | [Thread Safety](docs/THREAD_SAFETY_FIX_USBDEVICEMANAGER.md) |
| AutoVerify 失敗 | 增加 10ms 延遲：`await Task.Delay(10, token)` | Line ~3150 |
| 進度對話框重疊 | SemaphoreSlim 重複鎖定 → 使用 "Core" 模式 | [OPT-6 Fix](docs/OPT6_CONFIGURATION_ARCHITECTURE.md) |
| UI 卡頓 2-5秒 | DataTrigger 動態創建 → 預先創建 + Visibility | [Perf Fix](docs/SpeedCurve_Performance_Optimization_Summary.md) |
| I2C 位址不同步 | 未使用配置服務 → 注入 I2cConfigService | [OPT-6 Guide](docs/OPT6_CONFIGURATION_ARCHITECTURE.md) |
| GXXXX 多晶片顯示錯誤 I2C 位址 | `SyncSettingsToHardwareService()` 覆寫地址 → 獨立模式跳過 DeviceAddress 同步 | CHANGELOG.md 2026-02-04 |

### 關鍵修復模式

**1. Snapshot Pattern（防止 TOCTOU）**
```csharp
var device = _currentDevice;  // 快照
if (device != null) { await device.StopAsync(); }
```

**2. Core 模式（防止重複鎖定）**
```csharp
public async Task SaveAsync() { await _lock.WaitAsync(); await SaveAsyncCore(); }
private async Task SaveAsyncCore() { /* 不帶鎖的實現 */ }
```

**3. 非同步渲染**
```csharp
Dispatcher.BeginInvoke(() => Plot.Refresh(), DispatcherPriority.Background);
```

---

## 文件索引

### 快速參考

| 主題 | 文件 | 用途 |
|-----|------|------|
| **專案總覽** | `README.md` | 功能說明、使用指南 |
| **專案狀態** | `docs/PROJECT_STATUS.md` | 當前進度、已知問題、交接筆記 |
| **專案統計** | `專案摘要.md` | 功能清單、程式碼統計 |

### 架構與設計

| 主題 | 文件 |
|-----|------|
| DI 架構 | `WPF_DI_DataContext綁定機制.md` |
| MVVM 重構 | `CommunityToolkit_重構說明.md` |
| USB 通訊 | `USB_HID自動偵測與讀寫流程.md` |
| HID 事件驅動 | `HID_REPORT_PARSER_實作說明.md` |
| 暫存器系統 | `REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md` |
| **OPT-2: 晶片選擇統一化** | `docs/OPT2_README.md` (Template Method Pattern) |
| **OPT-6: 配置整合** | 統一配置服務架構 (Base Pattern + ConfigurationManager) |

### 功能指南

| 主題 | 文件 |
|-----|------|
| 標籤欄位監控 | `TaggedFields/TAGGED_FIELDS_DEMO.md` |
| 值變更高亮 | `REGISTER_COLOR_HIGHLIGHTING.md` |
| 設計時預覽 | `DESIGN_TIME_DATA.md` |
| 速度曲線優化 | `docs/SpeedCurve_Performance_Optimization_Summary.md` |
| **MXXXX 日誌隱私保護** | `docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md` |
| **GXXXX 多晶片操作指南** | `docs/spec_walkthrough/GXXXX_USER_OPERATION_GUIDE.md` (配置、UI 操作、故障排除) |
| **GXXXX 實作設計指南** | `docs/spec_walkthrough/GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md` (架構、程式碼、檢查清單) |
| **GXXXX 快速參考** | `docs/spec_walkthrough/GXXXX_QUICK_REFERENCE.md` (程式碼模式速查) |
| **OPT-2 測試指南** | `docs/OPT2_TESTING_GUIDE.md` |

### 問題排查

| 問題 | 文件 |
|-----|------|
| 視窗切換卡頓 | `docs/M8322CA_SpeedCurve_UI_Update_Report.md` |
| HID 讀取問題 | `HID_REPORT_PARSER_實作說明.md` |
| DI 注入問題 | `WPF_DI_DataContext綁定機制.md` |
| **晶片自動選擇不工作** | `docs/CHIP_INITIALIZATION_ANALYSIS.md` (已修復於 OPT-2) |

---

## 專案慣例總結

### ✅ 必須遵守

1. **Source Generators**：所有 ViewModel 使用 `[ObservableProperty]` 和 `[RelayCommand]`
2. **DI 注入**：所有服務透過建構子注入
3. **TextBox 綁定**：`UpdateSourceTrigger=LostFocus`
4. **非同步 I/O**：所有 I/O 操作使用 `async/await`
5. **錯誤處理**：`[RelayCommand]` async 方法包裝 try-catch
6. **視窗管理**：子視窗不設定 `Owner`
7. **HID 讀取**：使用事件驅動，禁止輪詢
8. **日誌隱私**：MXXXX 晶片在 User Mode 下使用 `ShouldHideRegisterDetails()` 保護暫存器資訊

### ⚠️ 效能考量

1. **重量級控制項**：優先使用預先創建 + Visibility 切換
2. **ScottPlot 刷新**：必須非同步執行（Background 優先級）
3. **Grid 嵌套**：不超過 3 層
4. **資源引用**：優先使用 `StaticResource`（除非必須動態）

### 📝 文件要求

1. **設計時支援**：新 ViewModel 提供範例資料
2. **單元測試**：所有 `[RelayCommand]` 和 Service 公開方法
3. **日誌記錄**：關鍵操作和系統錯誤
4. **註解說明**：使用繁體中文

---

## Latest Updates (最新更新)

詳細變更紀錄請參見 [CHANGELOG.md](CHANGELOG.md)。以下僅列出近期重要變更摘要：

| 日期 | 重要變更 |
|------|---------|
| 2026-02-04 | I2C Test View 多晶片同步、GXXXX I2C 位址修復、RegisterViewViewModel 重構（-14.3%）、啟動死鎖修復、Debug→Logger.Debug 遷移 |
| 2026-02-03 | OperationMode 持久化修復、I2C Test View 配置持久化、批次 I2C 日誌 |
| 2026-02-02 | G8202pViewModel 重構（-38%）、VoltageControlHelper、AutoWrite 重複寫入修復 |
| 2026-01-30 | MXXXX User Mode 日誌隱私保護 |
| 2026-01-29 | 日誌冗餘修復（-77%）、獨立模式快取禁用 |

---

**最後更新**：2026-02-06
**維護者**：開發團隊
