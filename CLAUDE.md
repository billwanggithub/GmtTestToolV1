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

#### 條件中斷點

在 Visual Studio 或 Rider 中設定條件中斷點以追蹤特定情況：

- **追蹤特定暫存器**：在 `RegisterViewViewModel` 中設定條件 `registerItem.Register.Name == "CTRL_REG"`
- **追蹤特定位址**：在硬體服務中設定條件 `address == 0x0010`
- **追蹤特定晶片**：在 `MainViewModel` 中設定條件 `SelectedChipName == "M8322CA"`

#### 即時診斷

- **ConsoleWindow**：顯示即時日誌（Debug/Information/Warning/Error），檢視 → Console
- **USB 連線問題**：
  - 檢查 `UsbDeviceManager._currentDevice` 是否為 null
  - 檢查 `UsbConnectionViewModel.IsConnected` 狀態
  - 查看 `usbconfig.json` 中的 VID/PID 是否正確
- **I2C 通訊問題**：
  - 檢查 `I2cConfigService.CurrentConfig.DeviceAddress` 是否正確
  - 檢查 `I2cConfigService.CurrentConfig.Clock` 時脈設定
  - 查看硬體回應超時設定（預設 1000ms）
- **暫存器載入問題**：
  - 檢查 `chips/` 資料夾中的 JSON 檔案格式
  - 使用 `EmbeddedResourceHelper.GetAvailableChips()` 查看可用晶片
  - 檢查 JSON 解析錯誤日誌

#### 效能分析

- **ScottPlot 渲染卡頓**：
  - 檢查是否使用 `Dispatcher.BeginInvoke(..., DispatcherPriority.Background)`
  - 確認 `_isDrawing` 防護旗標正常運作
  - 檢查資料點數量（建議使用 Decimation）
- **UI 凍結**：
  - 檢查是否在 UI Thread 執行長時間 I/O 操作
  - 確認所有硬體通訊使用 `async/await`
  - 使用 Visual Studio Profiler 分析 UI Thread 阻塞
- **記憶體洩漏**：
  - 檢查事件訂閱是否正確取消（`-=` 運算子）
  - 檢查子視窗 `Closed` 事件處理器
  - 使用 dotMemory 或 Visual Studio Memory Profiler

#### 日誌級別控制

```csharp
// 在 appsettings.json 中調整日誌級別
{
  "Logging": {
    "MinimumLevel": "Debug"  // Verbose, Debug, Information, Warning, Error
  }
}
```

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

**範例用法**：

```csharp
// 批次寫入（帶長度前綴）
await uartService.WriteMultipleRegistersWithLengthAsync(0x10, new uint[] { 0xAA, 0xBB, 0xCC });

// 重新載入記憶體
await mxxxxProtocol.ReloadMemoryDataAsync();

// eFuse 寫入（需明確確認！）
await mxxxxProtocol.ProgramEfuseAsync(address: 0x10, length: 1, confirmed: true);

// 握手檢查
byte response = await mxxxxProtocol.PerformHandshakeAsync(data: 0xAA, expectedResponse: 0xAA);
```

**安全注意事項**：
- ⚠️ **eFuse 命令（A7/A8）不可逆**：必須設定 `confirmed = true` 才能執行
- 所有 eFuse 操作都會記錄 WARNING 級別日誌
- A6 命令可能影響所有記憶體區域，建議延遲 50ms
- A9 握手預設超時 2 秒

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

#### 設計原則

- **目的**：保護 MXXXX 晶片在生產環境中的敏感暫存器資訊
- **範圍**：僅適用於 MXXXX 晶片家族 + User Mode 組合
- **不影響**：其他晶片家族（GXXXX 等）和其他操作模式（BackDoor/Engineering）

#### 實作模式

```csharp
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
```

#### 日誌記錄規範

```csharp
// ✅ 正確：條件式日誌記錄
if (ShouldHideRegisterDetails())
{
    _logger.Information($"[R] 讀取暫存器 {registerItem.Register.Name}");
}
else
{
    _logger.Information($"[R] 讀取 0x{address:X} = 0x{value:X}");
}

// ❌ 錯誤：直接記錄敏感資訊
_logger.Information($"[R] 讀取 0x{address:X} = 0x{value:X}");
```

#### 適用操作類型

必須使用 `ShouldHideRegisterDetails()` 檢查的日誌位置：

1. **手動讀取**（`ReadSingleRegister`）：`[R] 讀取...`
2. **手動寫入**（`WriteSingleRegister`）：`[W] 寫入...`
3. **自動寫入**（`PerformAutoWriteIfNeeded`）：`[AutoWrite] 寫入...`
4. **自動驗證**（`VerifyRegisterWrite`）：
   - `[AutoVerify] 讀取...以驗證寫入`
   - `[AutoVerify] 驗證成功...`
   - `[AutoVerify] 驗證失敗...`

#### 日誌行為矩陣

| 晶片家族 | 操作模式 | 暫存器位址 | 暫存器數值 | 範例日誌 |
|---------|---------|-----------|-----------|---------|
| MXXXX | User Mode | ❌ 隱藏 | ❌ 隱藏 | `[R] 讀取暫存器 REG_CTRL` |
| MXXXX | BackDoor Mode | ✅ 顯示 | ✅ 顯示 | `[R] 讀取 0x0010 = 0x5A` |
| MXXXX | Engineering Mode | ✅ 顯示 | ✅ 顯示 | `[R] 讀取 0x0010 = 0x5A` |
| GXXXX | Any Mode | ✅ 顯示 | ✅ 顯示 | `[R] 讀取 0x0010 = 0x5A` |
| Other | Any Mode | ✅ 顯示 | ✅ 顯示 | `[R] 讀取 0x0010 = 0x5A` |

#### 保護與可見性

**保護的資訊**：
- ✅ 暫存器實體位址（防止記憶體地圖洩漏）
- ✅ 暫存器數值（防止敏感配置洩漏）
- ✅ 周邊基礎位址（計算所得位址不記錄）

**仍然可見的資訊**：
- ✅ 暫存器功能名稱（如 "MOTOR_SPEED"）
- ✅ 操作成功/失敗狀態
- ✅ 驗證結果（通過/失敗）
- ✅ UI 狀態訊息

**參考文件**：`docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md`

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

#### GXXXX 晶片的模式選單控制

GXXXX 晶片系列具有特殊的選單顯示邏輯，限制某些功能僅在 Engineering Mode 下可用：

**選單顯示規則**：

| 選單項目 | User Mode | BackDoor Mode | Engineering Mode |
|---------|-----------|---------------|------------------|
| Load Register Definition | ❌ | ❌ | ✅ |
| Security Tools | ❌ | ❌ | ✅ |
| View & Edit | ❌ | ❌ | ✅ |
| **I2C Test** | ✅ | ✅ | ✅ |
| UART Tests | ❌ | ❌ | ✅ |
| **GPIO Test** | ✅ | ✅ | ✅ |
| PWM Test | ❌ | ❌ | ✅ |

**實作模式**：

```csharp
// MainViewModel.cs 中的控制屬性
public bool IsGxxxxChipSelected => CurrentFamilyViewModel is Families.GxxxxViewModel;

// 針對不同選單項目的細緻控制
public bool ShowModeSensitiveMenu =>
    IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode;

public bool ShowI2cTest => IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode;
public bool ShowGpioTest => IsGxxxxChipSelected ? true : IsBackDoorOrEngineeringMode;
public bool ShowUartTests => IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode;
public bool ShowPwmTest => IsGxxxxChipSelected ? ShowGxxxxEngineeringMenu : IsBackDoorOrEngineeringMode;
```

**重要**：
- 其他晶片系列（MXXXX 等）維持原有邏輯（BackDoor/Engineering 模式都顯示）
- 屬性變更通知必須在晶片切換和模式切換時觸發
- XAML 綁定使用對應的控制屬性而非直接使用 `IsBackDoorOrEngineeringMode`

#### G8202P 電壓控制實作模式

G8202P 使用 `VoltageControlHelper` 類別來消除重複程式碼：

**Helper 類別模式**（推薦用於雙暫存器控制）：
```csharp
// 1. 建立 Helper 類別 (Helpers/VoltageControlHelper.cs)
public class VoltageControlHelper
{
    public RegisterItemViewModel? Lsb { get; set; }
    public RegisterItemViewModel? Msb { get; set; }
    public decimal BaseVoltage { get; }
    public decimal StepSize { get; }

    public List<decimal> GenerateItemList(int totalSteps = 1024) { }
    public int SyncFromRegisters() { }
    public void UpdateRegisters(int value, bool isInitializing) { }
    public async Task ReadAsync() { }
    public async Task WriteAsync() { }
}

// 2. ViewModel 中使用 Dictionary 管理
private readonly Dictionary<string, VoltageControlHelper> _voltageControls = new();

// 初始化
InitializeVoltageControlHelpers()
{
    _voltageControls["vpos1"] = new VoltageControlHelper("VPOS1", 2.0m, 0.01m);
    _voltageControls["vpos2"] = new VoltageControlHelper("VPOS2", 5.0m, 0.015m);
    // ...
}

// 3. 簡化的屬性變更處理器
partial void OnVpos1ValueChanged(int value) =>
    _voltageControls["vpos1"].UpdateRegisters(value, _isInitializing);
```

**AutoWrite 機制原則**：
```csharp
// ❌ 錯誤：手動調用 WriteRegisterCommand 會造成重複寫入
partial void OnVpos1ValueChanged(int value) {
    _vpos1Lsb.Register.Value = newValue;
    _vpos1Msb.Register.Value = newValue;
    // 不要這樣做：
    _vpos1Lsb.WriteRegisterCommand.ExecuteAsync(null);  // 重複！
    _vpos1Msb.WriteRegisterCommand.ExecuteAsync(null);  // 重複！
}

// ✅ 正確：僅更新 Register.Value，讓 AutoWrite 處理硬體寫入
partial void OnVpos1ValueChanged(int value) {
    if (_isInitializing) return;
    _vpos1Lsb.Register.Value = newValue;  // 觸發 ValueChangedByUser 事件
    _vpos1Msb.Register.Value = newValue;  // AutoWrite 自動寫入硬體
    _vpos1Lsb.CheckValueChange();         // 更新 UI 變更標記
    _vpos1Msb.CheckValueChange();
}
```

**原因**：
- 更改 `Register.Value` 會觸發 `ValueChangedByUser` 事件
- I2C 協定連接時自動啟用 AutoWrite
- AutoWrite 偵測到事件後自動寫入硬體
- 手動調用 WriteRegisterCommand 會造成同一暫存器被寫入兩次

**參考**：`ViewModels/G8202pViewModel.cs` (lines ~375-555), commit `3a2e73c`

---

## 效能與最佳化

### 速度曲線切換優化（重要案例）

**問題**：使用 DataTrigger 動態創建 UserControl 導致切換時長時間無回應（2-5秒）

**解決方案**：預先創建 + Visibility 切換

```xml
<!-- ❌ 錯誤：動態創建 -->
<ContentControl>
    <DataTrigger Binding="{Binding Mode}" Value="0">
        <Setter Property="Content">
            <HeavyControl/>  <!-- 每次切換都重新創建！ -->
        </Setter>
    </DataTrigger>
</ContentControl>

<!-- ✅ 正確：預先創建 + Visibility -->
<Grid>
    <HeavyControl Visibility="{Binding Mode,
        Converter={StaticResource NumericEqualityToVisibilityConverter},
        ConverterParameter=0}"/>
    <HeavyControl2 Visibility="{Binding Mode,
        Converter={StaticResource NumericEqualityToVisibilityConverter},
        ConverterParameter=1}"/>
</Grid>
```

**效能改善**：
- 切換時間：2-5秒 → <100ms（95%+改善）
- CPU 使用率：80-100% → <5%（95%改善）
- 權衡：首次載入 +2秒，記憶體 +4-6MB

**參考文件**：
- `docs/M8322CA_SpeedCurve_UI_Update_Report.md`（完整報告）
- `docs/SpeedCurve_Performance_Optimization_Summary.md`（快速摘要）

### 非同步渲染三原則

```csharp
// 1. Refresh() 使用 Background 優先級
Dispatcher.BeginInvoke(() => Plot.Refresh(),
    DispatcherPriority.Background);

// 2. OnDataContextChanged 使用 Loaded 優先級
Dispatcher.BeginInvoke(() => DrawSpeedCurve(),
    DispatcherPriority.Loaded);

// 3. 防護機制
if (!_isInitialized || _isDrawing) return;
```

### I2C 參數同步

**跨視圖同步**：Register View ↔ `I2cConfigService` ↔ I2C Test View

```csharp
// 訂閱變更事件
_i2cConfigService.ConfigChanged += OnI2cConfigChanged;

// 更新參數（避免循環通知）
private void OnPropertyChanged()
{
    if (!_isUpdatingFromService)
    {
        _i2cConfigService.UpdateClock(value, sender: this);
    }
}

// 處理外部變更
private void OnI2cConfigChanged(object? sender, ConfigChangedEventArgs e)
{
    if (sender != this) // 避免自我更新
    {
        _isUpdatingFromService = true;
        Clock = e.NewValue;
        _isUpdatingFromService = false;
    }
}
```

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

### 2026-02-04

**I2C Test View 多晶片模式同步** ✅
- **功能**：I2C Test View 現在會自動同步當前活動晶片 Tab 的 I2C 位址
- **行為**：切換晶片 Tab 時，I2C Test View 自動更新為當前晶片的位址
- **用途**：無需手動修改 I2C Test View 的位址即可測試不同晶片
- **根本原因**：`[ObservableProperty]` 不會在值未變更時觸發 OnChanged 處理器
  - 設定 `I2cDeviceAddress = 0x90` 當值已經是 `0x90` 時不會觸發 `OnI2cDeviceAddressChanged()`
  - 事件鏈在到達 I2cConfigService 前就中斷
- **解決方案**：直接調用 `I2cConfigService.UpdateDeviceAddressAsync()` 而不依賴屬性 setter
- **實作**：
  - `SyncI2cAddressToConfigServiceAsync()` 現在直接更新配置服務（RegisterViewViewModel.cs:~1247）
  - `GxxxxViewModel.UpdateActiveRegisterView()` 在 Tab 變更時觸發同步（GxxxxViewModel.cs:~933）
- **日誌**：顯示完整事件鏈：
  ```
  [MultiChip Sync] Current chip I2C address: 0xE6 → Syncing to I2C Test View
  [I2cConfigService] ConfigChanged event raised, forwarding to I2cConfigChanged. DeviceAddress=0xE6
  [I2C Test View] Received config update from I2cConfigService: Device Address: 0xE6
  [I2C Test View] Config updated - DisplayDeviceAddress is now: 0x73
  ```
- **測試結果**：
  - ✅ G8202P Tab → I2C Test View 顯示 0x48 (7-bit) / 0x90 (8-bit)
  - ✅ G8202L Tab → I2C Test View 顯示 0x73 (7-bit) / 0xE6 (8-bit)
  - ✅ 事件傳播透過日誌確認
- **修改檔案**：
  - `ViewModels/RegisterViewViewModel.cs`（修復同步方法直接調用配置服務）
  - `ViewModels/Families/GxxxxViewModel.cs`（在 Tab 變更時觸發同步）

**GXXXX 多晶片 I2C 位址修復與優化**
- **問題**：多晶片模式下 I2C 位址顯示錯誤的 0xA0 而非晶片特定位址
- **根本原因**：多個複合問題：
  1. `SyncSettingsToHardwareService()` 使用共享 ViewModel 屬性 (0xA0) 覆寫服務的 DeviceAddress
  2. JSON 中的 7-bit 位址未在服務創建前轉換為 8-bit 格式
  3. 協議切換提前返回，阻止相同協議下的位址更新
  4. 每個 Tab 獨立載入 GXXXX.json（共 6 次）
- **修復內容**：
  1. **I2C 位址顯示**：每個晶片現在正確顯示其特定的 8-bit I2C 位址
     - G8202P: `0x90`（7-bit 位址 0x48 的 8-bit 格式）
     - G8202L: `0xE6`（7-bit 位址 0x73 的 8-bit 格式）
  2. **重複 JSON 載入**：GXXXX.json 現在載入一次並在所有 Tab 間共享
  3. **協議切換偵測**：現在偵測協議和位址的變更
  4. **獨立模式位址隔離**：防止共享配置覆寫晶片特定位址
- **關鍵變更**：
  - 新增 `ParseI2cAddress()` 輔助方法進行 7-bit 到 8-bit 位址轉換（RegisterViewViewModel.cs:~1579）
  - 修改 `SwitchProtocol()` 在服務創建前轉換位址（RegisterViewViewModel.cs:~1510）
  - 修復 `SyncSettingsToHardwareService()` 在獨立模式下跳過 DeviceAddress 同步（RegisterViewViewModel.cs:~635）
  - 在 GxxxxViewModel 新增 `PreloadChipDefinitionsAsync()` 快取晶片定義（GxxxxViewModel.cs:~632）
  - 創建 `SelectChipByNameWithPreloadedChipsAsync()` 接受預解析的晶片（RegisterViewViewModel.cs:~1313）
  - 增強協議變更偵測以包含位址變更（RegisterViewViewModel.cs:~1470）
- **效能影響**：
  - JSON 檔案讀取：6 次 → 1 次（減少 83%）
  - 每個晶片 Tab 維護正確的獨立 I2C 位址
  - 消除重複的「載入晶片定義檔: GXXXX.json」日誌訊息
- **測試結果**：
  - ✅ G8202P 顯示正確位址：0x90
  - ✅ G8202L 顯示正確位址：0xE6
  - ✅ 每個 Tab 維護獨立的 I2C 位址
  - ✅ GXXXX.json 載入一次，在 Tab 間共享
  - ✅ 清晰的日誌，協議切換訊息正確
- **修改檔案**：
  - `ViewModels/RegisterViewViewModel.cs`（7 處關鍵變更）
  - `ViewModels/Families/GxxxxViewModel.cs`（預載入優化）
  - `Services/Hardware/HardwareControlService.cs`（修復後移除除錯日誌）
- **建置狀態**：✅ 0 錯誤，0 警告

**RegisterViewViewModel 大規模重構**（Commit: 1581eea）
- **目的**：將 3,977 行的 "God Class" 重構為遵循 SOLID 原則的模組化架構
- **成果**：減少 569 行（-14.3%），提取到 5 個專門服務
- **Phase 1: 核心輔助服務**（-360 行）
  - `Helpers/RegisterTreeFilter.cs`（149 行）：暫存器樹狀過濾和搜尋邏輯
  - `Helpers/I2cAddressResolver.cs`（177 行）：I2C 位址解析和周邊提取
  - `Services/JsonExportService.cs`（228 行）：JSON 匯出操作
- **Phase 2: 批次操作服務**（-148 行）
  - `Services/RegisterBatchOperationService.cs`（431 行）：批次讀取/寫入/驗證操作
  - 支援進度回調、分頁邏輯和指令延遲
- **Phase 3: 工具輔助服務**（-61 行）
  - `Helpers/RegisterViewHelper.cs`（171 行）：CRC 計算、格式化、樹狀導航
- **優勢**：
  - ✅ 改善可測試性：服務可獨立進行單元測試
  - ✅ 更好的可維護性：變更限制在特定服務
  - ✅ 增強可重用性：服務可供其他 ViewModels 使用
  - ✅ 更清晰的程式碼：ViewModel 專注於協調，而非實作
  - ✅ 零破壞性變更：所有功能完整保留
- **建置狀態**：✅ 0 錯誤，0 新警告
- **重構模式**：確立可重用模式供其他大型 ViewModels 參考

**詳細不匹配項目列表（批次操作後）**
- **目的**：Read All/Write All 後顯示所有驗證失敗的暫存器完整清單
- **功能**：
  - 在 Console 視窗列出所有不匹配暫存器的詳細資訊
  - 顯示周邊名稱、暫存器名稱、位址、重置值、當前值
  - 尊重隱私設定（MXXXX + User Mode 隱藏位址/數值）
  - 使用警告層級日誌，並加上標題/結尾標記（"=== 不匹配項目列表 ==="）
- **輸出格式**：
  - 隱私模式（MXXXX + User）：`[周邊名稱] 暫存器名稱`
  - 正常模式：`[周邊名稱] 暫存器名稱 @ 0x位址: 預設=0x重置值, 當前=0x當前值`
- **優勢**：
  - 易於識別哪些特定暫存器驗證失敗
  - 提供完整除錯資訊
  - 可在 Console 視窗日誌中搜尋
  - 遵循現有隱私保護架構
- **修改檔案**：`ViewModels/RegisterViewViewModel.cs`（新增 31 行）

**簡化啟動流程（移除平行任務執行）**
- **變更**：
  - 移除 Task.Run() 和 Task.WhenAll() 對電源服務的平行化
  - 改為直接循序執行
  - 簡化錯誤處理（從 AggregateException 改為標準 try-catch）
  - 新增詳細除錯日誌記錄電源服務初始化
- **優勢**：
  - 程式碼更簡單、更易維護
  - 線性執行流程更易除錯
  - 無實際效能影響（僅有一個任務是平行的）
  - 更清晰的錯誤訊息
- **修改檔案**：`App.xaml.cs`, `GmtTestTool.csproj`

**啟動死鎖和循環依賴修復**
- **問題**：應用程式啟動時在多個點卡住
- **修復的問題**：
  1. **RegistryCacheService 死鎖**：
     - 應用程式在 RegistryCacheService.cs:53 卡住，嘗試在初始化期間存取 Logger
     - **解決方案**：新增延遲載入的 logger，使用可為 null 的 `_logger` 欄位
     - 在 Initialize() 期間使用 Debug.WriteLine 而非 Logger
     - 當 Logger 未就緒時使用條件式日誌記錄，回退到 Debug.WriteLine
  2. **LoggerService ↔ OperationModeService 循環依賴**：
     - 應用程式在 LoggerService.cs:157 卡住，嘗試取得 IOperationModeService
     - **解決方案**：從 LoggerService 建構子移除自動模式訂閱
     - 建立公開的 InitializeModeSubscription() 方法用於延遲初始化
     - 在所有服務就緒後於 App.xaml.cs 調用 InitializeModeSubscription()
  3. **硬體初始化重複**：
     - 硬體初始化序列執行兩次（重複日誌）
     - **解決方案**：從 MainViewModel 移除重複調用，依賴 UsbConnectionViewModel 的自動初始化
  4. **屬性初始化期間 UART 配置重複**：
     - 載入配置時 ApplyUartSettingsAsync() 被多次調用
     - **解決方案**：使用 _isUpdatingFromService 檢查保護 ApplyUartSettingsAsync() 調用
- **服務初始化順序（已修復）**：
  1. BuildServiceProvider()
  2. RegistryCacheService.Initialize()（使用 Debug.WriteLine）
  3. 取得 ILogger（LoggerService 建立，尚未訂閱模式）
  4. 取得 LanguageService
  5. 取得 ConfigurationManager
  6. logger.InitializeModeSubscription()（安全：所有服務就緒）
  7. USB 自動偵測
  8. OnDeviceConnected
  9. 硬體初始化（僅一次）
- **修改檔案**（7 個）：App.xaml.cs, LoggerService.cs, RegistryCacheService.cs, ILogger.cs, IOperationModeService.cs, MainViewModel.cs, RegisterViewViewModel.cs

**Debug.WriteLine 遷移至 Logger.Debug**
- **目的**：將所有 Visual Studio 除錯輸出移至 Console 視窗，以 [DEBUG] 訊息顯示
- **變更**：
  - 移除所有 `System.Diagnostics.Debug.WriteLine` 調用（30+ 處）
  - 替換為 `Logger.Debug()` 以顯示在 Console 視窗
  - ConfigurationManager 新增 ILogger 依賴注入
  - 移除非必要的 UI 診斷訊息（SpeedCurve 控制項）
- **影響範圍**：
  - ✅ 啟動流程日誌：Registry 快取、語言服務、配置管理器全部可見
  - ✅ 操作模式變更日誌現在顯示在 Console 視窗
  - ✅ 配置遷移過程完整記錄
  - ✅ 統一的日誌基礎設施，無需查看 VS 輸出視窗
- **修改檔案**（10 個）：App.xaml.cs, ConfigurationManager.cs, LanguageService.cs, RegistryCacheService.cs, IOperationModeService.cs, M8322ViewModelBase.cs, 4 個 SpeedCurve 控制項

**Auto Verify 日誌可見性修復**
- **問題**：啟用 AutoWrite + AutoVerify 時看不到驗證日誌
- **根本原因**：`VerifyRegisterWrite()` 使用 `_logger.Debug()` 僅在 Debug 建置中可見
  - Auto Write 驗證使用 `Debug` 層級（Release 中被 `#if DEBUG` 停用）
  - 手動寫入驗證使用 `Information` 層級（總是可見）
  - 不一致的日誌層級導致用戶困惑
- **解決方案**：將 Auto Verify 日誌從 `Debug` 改為 `Information` 層級
  - 修改 `RegisterViewViewModel.cs` 第 3785, 3789, 3797, 3801 行
  - 讀取操作：`[AutoVerify] 讀取暫存器 {name} 以驗證寫入`
  - 成功驗證：`[AutoVerify] 驗證成功: {name} = 0x{value}`
  - 失敗日誌已使用 `Warning` 層級（保持不變）
- **影響**：
  - ✅ Auto Verify 日誌現在在 Debug 和 Release 建置中都可見
  - ✅ 與手動寫入驗證行為一致
  - ✅ 隱私過濾 `ShouldHideRegisterDetails()` 保持完整
  - ✅ MXXXX + User Mode 組合仍然隱藏位址/數值
- **用戶體驗改善**：用戶現在可以在 Console 視窗中看到即時的自動驗證反饋

### 2026-02-03

**OperationMode 持久化修復**（Commit: edce5b1）
- **問題**：操作模式無法從 Registry 恢復，每次啟動都重設為 UserMode
- **根本原因**：DI 服務初始化順序錯誤
  - OperationModeService 在 RegistryCacheService.Initialize() 之前被創建
  - LoggerService 構造函數間接觸發 OperationModeService 創建
  - OperationModeService 從空快取讀取（count=0），獲得預設值
- **解決方案**：在任何服務請求之前先初始化 RegistryCacheService
- **影響**：
  - ✅ 操作模式正確持久化到 Registry（HKCU\Software\GmtTestTool260101）
  - ✅ BackDoorMode/EngineeringMode 在重新啟動後恢復
  - ✅ 狀態列在啟動時顯示正確模式
- **文件更新**：CLAUDE.md 新增第 4 節「DI 容器服務初始化順序（關鍵）」

**I2C Test View 配置持久化修復**（Commit: e0d5dfb）
- **問題**：I2cTestViewModel 儲存到舊的獨立檔案，未遵循 OPT-6 統一配置架構
- **解決方案**：
  - I2cTestViewModel：使用 I2cConfigService.SaveAsync()
  - UserPreferencesService：修正路徑為根目錄 appsettings.json
  - GmtTestTool.csproj：使用明確檔案清單而非萬用字元
- **影響**：
  - ✅ I2C Test View 正確儲存/載入根目錄 appsettings.json
  - ✅ 執行時不再建立重複的 configuration/appsettings.json
  - ✅ 完全符合 OPT-6 統一配置架構
- **UI 改善**：進階設定使用可摺疊的 Expander 控制項

**批次操作詳細 I2C 日誌**（Commit: a0df56a）
- 為 Read All / Write All 操作新增暫存器層級的除錯日誌
- 格式：`[I2C Read/Write] 0x{address} = 0x{value}`
- 僅適用於 I2C 協定（UART 維持摘要模式）
- 無隱私過濾：始終顯示完整詳細資訊以供除錯
- 修改位置：RegisterViewViewModel.cs（行 ~2714, ~2732, ~2924, ~2936）

**清理過時建置工件**（Commit: 225e34f）
- 移除建置日誌（build_log.txt, build_output*.txt）
- 移除配置備份（*.json.bak）
- 移除臨時 Python 腳本（convert_m8160.py, inspect_excel.py）
- 移除舊的調查檔案

### 2026-02-02

**G8202pViewModel 全面重構**
- 建立 `VoltageControlHelper` 類別消除 ~400 行重複程式碼
- 程式碼減少：949 行 → ~590 行（38% 減少）
- 電壓控制邏輯從 6 × 100+ 行簡化為字典模式
- 將 113 行的 `StartReadFault()` 分割為 6 個專注方法
- 將初始化邏輯分割為 5 個專門方法
- 簡化命令方法從 40 行到 8 行
- 優勢：DRY 原則、單一職責、易於除錯、更好的錯誤隔離、可重用性、可測試性
- 修改檔案：
  - `Helpers/VoltageControlHelper.cs`（新增 - 115 行）
  - `ViewModels/G8202pViewModel.cs`（修改 - 38% 減少）
- 測試狀態：✅ dotnet build 成功（0 警告，0 錯誤）

**G8202P Voltage Controls Fix**
- 修復 VPOS/VNEG ComboBox 變更時的重複硬體寫入問題
- 移除手動 WriteRegisterCommand 調用，改依賴 AutoWrite 機制
- 減少 50% I2C 匯流排流量（每次變更從 4 次寫入降至 2 次）
- 新增 CheckValueChange() 調用支援變更追蹤視覺化
- Commit: `3a2e73c`

**CLAUDE.md 優化**
- 檔案大小從 1770 行減少至 ~900 行（50% 減少）
- 提取專門文件：
  - [OPT6_CONFIGURATION_ARCHITECTURE.md](docs/OPT6_CONFIGURATION_ARCHITECTURE.md) - 配置架構詳解
  - [TROUBLESHOOTING_GUIDE.md](docs/TROUBLESHOOTING_GUIDE.md) - 完整問題排查指南
  - [CHIP_DEFINITION_GUIDE.md](docs/CHIP_DEFINITION_GUIDE.md) - 晶片 JSON 定義指南
  - [CHANGELOG.md](CHANGELOG.md) - 歷史變更紀錄
- 改善導航和可讀性，保留所有快速參考資料

### 2026-01-30

**MXXXX User Mode Logging Privacy Feature**
- 實作 MXXXX 晶片在 User Mode 下的暫存器日誌隱私保護
- 新增 `ShouldHideRegisterDetails()` 方法
- MXXXX + User Mode: 僅顯示暫存器名稱
- 其他組合: 顯示完整位址和數值
- 文件：[MXXXX_USER_MODE_LOGGING_PRIVACY.md](docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md)

### 2026-01-29

**Log Verbosity Fix**
- 修復多晶片模式重複操作（30 行日誌 → 5-8 行）
- 獨立模式禁用快取避免多重訂閱
- I2C 服務日誌優化
- 日誌檔案減少 77%
- 文件：[LOG_VERBOSITY_FIX_2026-01-29.md](docs/LOG_VERBOSITY_FIX_2026-01-29.md)

**完整歷史變更**：參見 [CHANGELOG.md](CHANGELOG.md)

---

**最後更新**：2026-02-03
**維護者**：開發團隊
