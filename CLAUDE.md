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

- **依賴注入設定**：`Extensions/ServiceCollectionExtensions.cs`
- **硬體服務**：`Services/Hardware/I2cOverHidService.cs`, `UartOverHidService.cs`
- **主 ViewModel**：`ViewModels/MainViewModel.cs`
- **暫存器邏輯**：`ViewModels/RegisterViewViewModel.cs`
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

### 4. 多執行緒安全規範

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

## OPT-6: 配置整合架構

### 概述

OPT-6 將 I2C、UART、PWM 三個獨立的配置檔案整合到 `appsettings.json`，並建立統一的配置服務架構。

### 架構設計

#### 配置服務層次結構

```
IConfigService<T>                    ← 統一介面
    ↓
BaseConfigService<T>                 ← 抽象基礎類別（共用邏輯）
    ↓
├── I2cConfigService                 ← I2C 配置服務
├── UartConfigService                ← UART 配置服務
└── PwmConfigService                 ← PWM 配置服務
    ↓
SystemSettings (appsettings.json)         ← 統一儲存
    ├── I2c: I2cConfig
    ├── Uart: UartConfig
    └── Pwm: PwmConfig
```

#### ConfigurationManager

負責統一初始化和自動遷移：

```csharp
public class ConfigurationManager
{
    // 在 App.xaml.cs 啟動時調用
    public async Task InitializeAsync()
    {
        // 1. 檢測舊配置檔案 (i2cconfig.json, uartconfig.json, pwmconfig.json)
        // 2. 自動遷移到 appsettings.json
        // 3. 備份舊檔案為 .bak
        // 4. 載入所有配置服務
    }
}
```

### 配置遷移流程

**首次啟動（有舊配置）**：

1. 偵測到 `i2cconfig.json`、`uartconfig.json`、`pwmconfig.json`
2. 載入舊配置內容
3. 寫入 `appsettings.json` 對應的巢狀屬性
4. 將舊檔案重命名為 `.bak`（保留備份）
5. 完成遷移

**後續啟動**：

直接從 `appsettings.json` 載入配置

### 使用配置服務

#### 在 ViewModel 中注入

```csharp
public class UartTestViewModel : ObservableObject
{
    private readonly UartConfigService _uartConfigService;

    public UartTestViewModel(UartConfigService uartConfigService)
    {
        _uartConfigService = uartConfigService;
    }

    // 讀取配置
    var config = _uartConfigService.CurrentConfig;

    // 更新配置
    await _uartConfigService.UpdateBaudRateAsync(9600);
}
```

#### 事件驅動同步（跨視圖）

```csharp
// 訂閱配置變更事件
_i2cConfigService.I2cConfigChanged += OnI2cConfigChanged;

// 處理配置變更
private void OnI2cConfigChanged(object? sender, I2cConfigChangedEventArgs e)
{
    if (sender == this) return; // 避免循環通知

    // 更新 UI
    Clock = e.Config.Clock;
}
```

### 新增配置服務

**步驟**：

1. 建立配置模型類別 (繼承自 `Models/` 目錄)
2. 建立配置服務（繼承 `BaseConfigService<T>`）
3. 在 `SystemSettings.cs` 新增巢狀屬性
4. 在 `ServiceCollectionExtensions` 註冊為 Singleton
5. 在 `ConfigurationManager` 加入遷移邏輯（若需要）

**範例**：

```csharp
// 1. 配置模型
public class GpioConfig
{
    public int Pin { get; set; }
    public string Mode { get; set; }
}

// 2. 配置服務
public class GpioConfigService : BaseConfigService<GpioConfig>
{
    protected override GpioConfig GetConfigFromSettings(SystemSettings settings)
        => settings.Gpio ?? new();

    protected override void SetConfigToSettings(SystemSettings settings, GpioConfig config)
        => settings.Gpio = config;
}

// 3. SystemSettings.cs
public GpioConfig Gpio { get; set; } = new();

// 4. ServiceCollectionExtensions.cs
services.AddSingleton<GpioConfigService>();
```

### 優勢

- ✅ **單一配置檔案**：簡化部署和版本控制
- ✅ **模組化設計**：各配置服務獨立，易於維護
- ✅ **事件驅動同步**：跨視圖參數自動同步
- ✅ **自動遷移**：向後兼容舊配置檔案
- ✅ **統一架構**：所有配置服務使用相同模式

### 注意事項

- 配置服務必須註冊為 **Singleton**（確保全域唯一）
- 使用 `Debug.WriteLine` 記錄啟動階段事件（避免 OPT-4 死鎖）
- 舊配置檔案會被備份為 `.bak`，不會被刪除

### 已知問題與修復

#### ⚠️ 死鎖問題（已修復）

**問題描述**：應用程式在啟動時卡住，兩個進度對話框重疊顯示。

**根本原因**：`BaseConfigService<T>` 中的 `UpdateConfigAsync()` 方法造成**重複鎖定**：

```csharp
// ❌ 錯誤：重複獲取同一個鎖
protected async Task UpdateConfigAsync(Action<T> updateAction, object? sender = null)
{
    await _lock.WaitAsync();  // ← 第一次獲取鎖
    try
    {
        updateAction(_currentConfig);
        await SaveAsync();  // ← SaveAsync() 又嘗試獲取同一個鎖！死鎖！
        OnConfigChanged(...);
    }
    finally
    {
        _lock.Release();
    }
}
```

**原因分析**：
- `SemaphoreSlim` **不是可重入鎖**（non-recursive lock）
- 同一個線程不能兩次獲取同一個 `SemaphoreSlim`
- 第二次 `WaitAsync()` 會永遠等待，造成死鎖

**修復方案**：建立不帶鎖的核心方法 `SaveAsyncCore()`

```csharp
// ✅ 正確：分離帶鎖和不帶鎖的方法
public async Task SaveAsync()
{
    await _lock.WaitAsync();
    try
    {
        await SaveAsyncCore();  // 調用不帶鎖的核心方法
    }
    finally
    {
        _lock.Release();
    }
}

private async Task SaveAsyncCore()  // 不帶鎖的核心實現
{
    var settings = await Task.Run(() => SystemSettings.Load(_configFilePath));
    SetConfigToSettings(settings, _currentConfig);
    await Task.Run(() => SystemSettings.Save(settings, _configFilePath));
}

protected async Task UpdateConfigAsync(Action<T> updateAction, object? sender = null)
{
    await _lock.WaitAsync();
    try
    {
        updateAction(_currentConfig);
        await SaveAsyncCore();  // ✅ 調用不帶鎖的核心方法，避免重複鎖定
        OnConfigChanged(...);
    }
    finally
    {
        _lock.Release();
    }
}
```

**經驗教訓**：
- 在非同步方法中使用 `SemaphoreSlim` 時，務必避免在鎖內部調用其他也會獲取同一個鎖的方法
- 使用 "Core" 模式分離帶鎖和不帶鎖的實現
- C# 的 `lock` 關鍵字是可重入的，但 `SemaphoreSlim` 不是

### 配置檔案架構（2026-01-28 更新）

#### appsettings.json 位置變更

`appsettings.json` 已從 `configuration/` 資料夾移至專案根目錄：

```
專案結構：
GmtTestTool/
├── appsettings.json              ← 主要配置檔（OPT-6 統一配置）
├── configuration/
│   ├── usbconfig.json            ← USB 配置（嵌入式資源）
│   ├── gpioconfig.json           ← GPIO 配置
│   └── *.json.bak                ← 遷移備份

輸出目錄：
bin/Debug/net9.0-windows/
├── appsettings.json              ← 從根目錄複製
└── configuration/
    └── gpioconfig.json           ← GPIO 配置
```

**影響的檔案**：
- `Models/SystemSettings.cs`: 預設路徑更新為 `BaseDirectory/appsettings.json`
- `Services/Infrastructure/BaseConfigService.cs`: 配置檔案路徑更新
- `Services/Infrastructure/ConfigurationManager.cs`: 遷移目標路徑更新
- `GmtTestTool.csproj`: 新增根目錄 `appsettings.json` 複製規則

#### usbconfig.json 嵌入式資源

`configuration/usbconfig.json` 已設為嵌入式資源，不再複製到輸出目錄：

**配置**：
```xml
<!-- GmtTestTool.csproj -->
<EmbeddedResource Include="configuration\usbconfig.json">
  <CopyToOutputDirectory>Never</CopyToOutputDirectory>
</EmbeddedResource>

<None Update="configuration\usbconfig.json">
  <CopyToOutputDirectory>Never</CopyToOutputDirectory>
</None>
```

**載入機制**：
- 優先從檔案系統載入（允許使用者覆蓋）
- 若檔案不存在，從嵌入式資源載入
- 使用 `EmbeddedResourceHelper.LoadJsonFile(filePath, "configuration")`

**影響的檔案**：
- `Helpers/EmbeddedResourceHelper.cs`: 新增 `resourceFolder` 參數支援
- `Models/SystemConfig.cs`: 使用 `EmbeddedResourceHelper` 載入配置
- `Services/Infrastructure/UsbDeviceManager.cs`: 移除 `File.Exists()` 檢查
- `ViewModels/UsbConnectionViewModel.cs`: 移除 `File.Exists()` 檢查

#### RegisterViewViewModel UART 配置遷移

`RegisterViewViewModel` 已完成 OPT-6 遷移，不再直接存取 `uartconfig.json`：

**變更**：
- ❌ 移除：`SaveUartSettings()` 方法（直接檔案存取）
- ✅ 新增：注入 `UartConfigService`
- ✅ 新增：`OnUartConfigChanged()` 事件處理器
- ✅ 更新：屬性變更處理器使用 `UartConfigService.UpdateXxxAsync()`

**優點**：
- 統一使用 OPT-6 配置服務架構
- 跨視圖參數自動同步（RegisterView ↔ UART Test View）
- 配置持久化到 `appsettings.json`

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
  "devices": [
    {
      "name": "M8322 Series",
      "chips": [
        {
          "name": "M8322CA",
          "hardwareVersion": "1.0",
          "addressSize": 8,
          "valueSize": 8,
          "peripherals": [
            {
              "name": "Control Registers",
              "baseAddress": 0,
              "tag": "",
              "registers": [
                {
                  "name": "CTRL_REG",
                  "addressOffset": 0,
                  "defaultValue": 0,
                  "access": "RW",
                  "description": "主控制暫存器",
                  "fields": [
                    {
                      "name": "ENABLE",
                      "bitOffset": 0,
                      "bitWidth": 1,
                      "description": "啟用位元"
                    },
                    {
                      "name": "MODE",
                      "bitOffset": 1,
                      "bitWidth": 2,
                      "options": [
                        {"value": 0, "label": "Mode 0"},
                        {"value": 1, "label": "Mode 1"},
                        {"value": 2, "label": "Mode 2"}
                      ]
                    }
                  ]
                }
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

**關鍵欄位說明**：

| 欄位 | 層級 | 類型 | 說明 |
|------|------|------|------|
| `addressSize` | Chip | 8/16/32 | 位址顯示寬度（影響日誌格式） |
| `valueSize` | Chip | 8/16/32 | 數值顯示寬度（影響日誌格式） |
| `baseAddress` | Peripheral | uint | 周邊基礎位址（實際位址 = base + offset） |
| `tag` | Peripheral | string | 特殊標記（如 "backdoor" 周邊） |
| `addressOffset` | Register | uint | 暫存器位址偏移 |
| `access` | Register | string | "RW" (讀寫), "RO" (唯讀), "WO" (唯寫) |
| `defaultValue` | Register | uint | 預設值（用於 Reset 操作） |
| `bitOffset` | Field | int | 位元起始位置（LSB = 0） |
| `bitWidth` | Field | int | 位元寬度（1-32） |
| `options` | Field | array | 下拉選單選項（可選） |

**常見模式**：

1. **位元欄位（單一位元開關）**：
```json
{
  "name": "ENABLE",
  "bitOffset": 0,
  "bitWidth": 1
}
```

2. **數值欄位（多位元數值）**：
```json
{
  "name": "CLOCK_DIV",
  "bitOffset": 2,
  "bitWidth": 3,
  "description": "時脈分頻（0-7）"
}
```

3. **選項欄位（下拉選單）**：
```json
{
  "name": "MODE",
  "bitOffset": 4,
  "bitWidth": 2,
  "options": [
    {"value": 0, "label": "Normal"},
    {"value": 1, "label": "Sleep"},
    {"value": 2, "label": "Standby"}
  ]
}
```

4. **唯讀狀態暫存器**：
```json
{
  "name": "STATUS_REG",
  "addressOffset": 1,
  "defaultValue": 0,
  "access": "RO",
  "fields": [...]
}
```

5. **Backdoor 周邊（僅 Engineering Mode 顯示）**：
```json
{
  "name": "Security Registers",
  "baseAddress": 255,
  "tag": "backdoor",
  "registers": [...]
}
```

**驗證工具**：
- 使用線上 JSON 驗證器檢查語法錯誤
- 載入失敗時檢查 ConsoleWindow 的錯誤訊息
- 使用 `JsonParser.ParseJsonFile()` 方法進行除錯

**參考現有範例**：
- `chips/MXXXX.json`：完整的 M8322 系列定義
- `chips/GXXXX.json`：GXXXX 系列定義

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

## ⚠️ 常見陷阱與解決方案

### 1. 啟動死鎖 (OPT-4)

**症狀**：應用程式啟動時卡住，進度對話框重疊顯示

**根本原因**：
- 平行啟動任務中調用 Logger
- Logger 觸發 `ConsoleViewModel` 的 UI 更新
- UI 更新需要 `Dispatcher.Invoke` 到 UI Thread
- UI Thread 被 `Task.WaitAll()` 阻塞 → 死鎖

**解決方案**：
```csharp
// ❌ 錯誤：啟動任務中調用 Logger 會導致死鎖
Task.Run(async () => {
    var service = ServiceProvider.GetRequiredService<IMyService>();
    await service.InitializeAsync();
    Logger.Information("初始化完成");  // 死鎖風險！
});
Task.WaitAll(tasks);  // UI Thread 被阻塞

// ✅ 方案 1：使用 Debug.WriteLine 避免 UI Thread 依賴
Task.Run(async () => {
    var service = ServiceProvider.GetRequiredService<IMyService>();
    await service.InitializeAsync();
    System.Diagnostics.Debug.WriteLine("[Startup] 初始化完成");
});
Task.WaitAll(tasks);

// ✅ 方案 2：使用非阻塞的 Task.WhenAll
await Task.WhenAll(tasks);  // 不會阻塞 UI Thread
```

**參考文件**：`docs/OPT4_DEADLOCK_FIX.md`

### 2. 多晶片模式重複操作 (LOG-VERBOSITY-FIX)

**症狀**：單一 bit 變更產生 30+ 行日誌，操作重複執行

**根本原因**：
- `ChipModelCacheService` 返回共享的 `RegisterModel` 實例
- 多個 ViewModel 訂閱同一個模型
- 單次屬性變更觸發多個處理器

**解決方案**：
```csharp
// 在獨立模式下禁用快取（RegisterViewViewModel.cs）
private void LoadChipDefinition()
{
    if (_isIndependentMode)
    {
        // 獨立模式：不使用快取，避免多重訂閱
        _chipModelCacheService = null;
    }
}
```

**效能改善**：
- 日誌輸出：30 行 → 5-8 行（73-83% 減少）
- 消除重複的 CRC 更新和 AutoWrite/AutoVerify 操作

**參考文件**：`docs/LOG_VERBOSITY_FIX_2026-01-29.md`

### 3. NullReferenceException 在 DisconnectAsync

**症狀**：USB 斷線時隨機崩潰，出現 `NullReferenceException`

**根本原因**：TOCTOU（Time-Of-Check to Time-Of-Use）錯誤
```csharp
// ❌ 錯誤：檢查與使用之間的時間差
public async Task DisconnectAsync()
{
    if (_currentDevice != null)  // ← 檢查
    {
        // 另一個執行緒可能在此處將 _currentDevice 設為 null
        await _currentDevice.StopAsync();  // ← NullReferenceException！
        _currentDevice.Dispose();
    }
}
```

**解決方案**：使用 Snapshot Pattern（局部變數快照）
```csharp
// ✅ 正確：使用局部變數快照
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
- 賦值運算子複製**引用**（reference），而非物件本身
- 局部變數保存原始引用，即使 `_currentDevice` 被設為 null，局部變數仍然有效

**參考文件**：`docs/THREAD_SAFETY_FIX_USBDEVICEMANAGER.md`

### 4. AutoVerify 驗證失敗

**症狀**：寫入成功但驗證顯示「寫入值與讀回值不符」

**常見原因**：
1. **硬體延遲**：MCU 未完成寫入前就讀取
2. **唯讀位元**：某些位元是硬體控制的唯讀位元
3. **保留位元**：某些位元寫入後自動被清零

**解決方案**：
```csharp
// 方案 1：增加寫入後延遲（WriteSingleRegister, line ~3150）
await _hardwareService.WriteRegisterAsync(address, value, token);
await Task.Delay(10, token);  // 短暫延遲讓硬體穩定
await ReadSingleRegister(registerItem, token);

// 方案 2：禁用特定暫存器的 AutoVerify
// 在 JSON 中標記為唯讀或使用特殊 tag
{
  "name": "STATUS_REG",
  "access": "RO"  // 唯讀暫存器不會觸發 AutoVerify
}

// 方案 3：使用遮罩驗證（僅驗證可寫入位元）
// 需要在 RegisterModel 中新增 WritableMask 屬性
```

**位置**：`RegisterViewViewModel.VerifyRegisterWrite()` (line ~3644)

### 5. SemaphoreSlim 重複鎖定死鎖 (OPT-6)

**症狀**：應用程式卡住，進度對話框重疊顯示

**根本原因**：`SemaphoreSlim` **不是可重入鎖**（non-recursive lock）
```csharp
// ❌ 錯誤：重複獲取同一個鎖
protected async Task UpdateConfigAsync(Action<T> updateAction)
{
    await _lock.WaitAsync();  // ← 第一次獲取鎖
    try
    {
        updateAction(_currentConfig);
        await SaveAsync();  // ← SaveAsync() 又嘗試獲取同一個鎖！死鎖！
    }
    finally
    {
        _lock.Release();
    }
}
```

**解決方案**：使用 "Core" 模式分離帶鎖和不帶鎖的實現
```csharp
// ✅ 正確：公開方法帶鎖
public async Task SaveAsync()
{
    await _lock.WaitAsync();
    try
    {
        await SaveAsyncCore();  // 調用不帶鎖的核心方法
    }
    finally
    {
        _lock.Release();
    }
}

// 不帶鎖的核心實現（private）
private async Task SaveAsyncCore()
{
    var settings = await Task.Run(() => SystemSettings.Load(_configFilePath));
    SetConfigToSettings(settings, _currentConfig);
    await Task.Run(() => SystemSettings.Save(settings, _configFilePath));
}

// 內部調用使用不帶鎖的版本
protected async Task UpdateConfigAsync(Action<T> updateAction)
{
    await _lock.WaitAsync();
    try
    {
        updateAction(_currentConfig);
        await SaveAsyncCore();  // ✅ 調用不帶鎖的核心方法
        OnConfigChanged(...);
    }
    finally
    {
        _lock.Release();
    }
}
```

**參考文件**：OPT-6 死鎖修復（BaseConfigService.cs）

### 6. ScottPlot 渲染效能問題

**症狀**：切換速度曲線模式時 UI 卡頓 2-5 秒

**原因**：
1. **動態創建 UserControl**：使用 DataTrigger 每次切換都重新創建
2. **同步渲染**：Plot.Refresh() 在 UI Thread 同步執行
3. **缺少防護機制**：重複觸發渲染

**解決方案**：
```csharp
// 1. 預先創建 + Visibility 切換（參見「效能與最佳化」章節）

// 2. 非同步渲染（Background 優先級）
Dispatcher.BeginInvoke(() => Plot.Refresh(), DispatcherPriority.Background);

// 3. 防護機制
if (!_isInitialized || _isDrawing) return;
_isDrawing = true;
try
{
    Plot.Refresh();
}
finally
{
    _isDrawing = false;
}
```

**效能改善**：切換時間 2-5 秒 → <100ms（95%+ 改善）

**參考文件**：`docs/SpeedCurve_Performance_Optimization_Summary.md`

### 7. I2C 位址不同步

**症狀**：Register View 和 I2C Test View 顯示不同的設備位址

**原因**：兩個 ViewModel 未使用統一的配置服務

**解決方案**：使用 `I2cConfigService` 統一管理
```csharp
// ✅ 正確：注入 I2cConfigService
public class MyViewModel : ObservableObject
{
    private readonly I2cConfigService _i2cConfigService;

    public MyViewModel(I2cConfigService i2cConfigService)
    {
        _i2cConfigService = i2cConfigService;

        // 訂閱變更事件
        _i2cConfigService.ConfigChanged += OnI2cConfigChanged;
    }

    private void OnI2cConfigChanged(object? sender, I2cConfigChangedEventArgs e)
    {
        if (sender == this) return;  // 避免循環通知
        DeviceAddress = e.Config.DeviceAddress;
    }

    private async Task UpdateDeviceAddress(byte address)
    {
        await _i2cConfigService.UpdateDeviceAddressAsync(address, sender: this);
    }
}
```

**參考**：OPT-6 配置整合架構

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

### 2026-01-30

**MXXXX User Mode Logging Privacy Feature**
- 實作 MXXXX 晶片在 User Mode 下的暫存器日誌隱私保護
- 新增 `ShouldHideRegisterDetails()` 方法：檢測 MXXXX 晶片 + User Mode 組合
- 修改 5 個日誌記錄位置：ReadSingleRegister, WriteSingleRegister, PerformAutoWriteIfNeeded, VerifyRegisterWrite (3 處)
- **行為變更**：
  - MXXXX + User Mode: 僅顯示暫存器名稱（例：`[R] 讀取暫存器 REG_CTRL`）
  - 其他組合: 顯示完整位址和數值（例：`[R] 讀取 0x0010 = 0x5A`）
- **不影響**: GXXXX 晶片、Generic 晶片、BackDoor/Engineering 模式
- 新增完整技術文件：`docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md`
- 更新 CLAUDE.md 新增「日誌隱私保護規範」章節
- 編譯成功（0 警告，0 錯誤），等待硬體測試

### 2026-01-29

**Log Verbosity Fix - Multi-Chip Mode Duplicate Operations**
- 修復多晶片模式下的重複操作問題（1 bit 變更產生 ~30 行日誌 → ~5-8 行）
- **Bug #1**: `ChipModelCacheService` 共享 RegisterModel 實例導致多個 ViewModel 訂閱同一模型
  - 修復 `RegisterViewViewModel.cs:1805-1820`：獨立模式禁用快取
  - 消除所有重複的屬性變更通知、CRC 更新和 AutoWrite/AutoVerify 操作
- **Bug #2**: AutoVerify "額外寫入" 實際上是 Bug #1 的重複操作日誌交錯顯示（非獨立錯誤）
- **Bug #3**: 過度詳細的 DEBUG 日誌記錄
  - 修復 `I2cOverHidService.cs`（7 處）：單一暫存器操作減少日誌輸出
  - 僅在批次操作（count > 1）時記錄詳細資訊
  - 僅在 I2C 地址實際變更時記錄
- **效能影響**：日誌檔案減少 77%、減少 UI 執行緒工作、改善 UI 回應性
- **文件**：完整修復文件位於 `docs/LOG_VERBOSITY_FIX_2026-01-29.md`
- 編譯成功（0 警告，0 錯誤），等待硬體測試

### 2026-01-28

**配置檔案架構優化**
- `appsettings.json` 從 `configuration/` 移至專案根目錄，簡化專案結構
- 更新 `SystemSettings.cs`、`BaseConfigService.cs`、`ConfigurationManager.cs` 的預設路徑
- 更新 `GmtTestTool.csproj` 新增根目錄 `appsettings.json` 複製規則

**usbconfig.json 嵌入式資源化**
- `configuration/usbconfig.json` 設為嵌入式資源，不再複製到輸出目錄
- 擴展 `EmbeddedResourceHelper` 支援 `configuration` 資料夾的嵌入式資源
- 更新 `SystemConfigLoader`、`UsbDeviceManager`、`UsbConnectionViewModel` 移除 `File.Exists()` 檢查
- 支援使用者覆蓋：可在輸出目錄放置 `configuration/usbconfig.json` 覆蓋嵌入式資源

**RegisterViewViewModel UART 配置遷移完成**
- 完成 OPT-6 遷移，移除直接存取 `uartconfig.json` 的程式碼
- 注入 `UartConfigService`，使用統一配置服務架構
- 新增 `UartConfigChanged` 事件和 `UartConfigChangedEventArgs` 類別
- 移除 `SaveUartSettings()` 方法，屬性變更改用 `UartConfigService.UpdateXxxAsync()`
- 實現跨視圖參數自動同步（RegisterView ↔ UART Test View）

### 2026-01-27

**Configuration File Rename: system.json → appsettings.json**
- 全專案重新命名作業：9 個 C# 檔案 + 17 個 Markdown 檔案，共 89 處引用更新
- 符合 .NET 生態慣例，語意更清晰（應用程式設定）
- `ConfigurationManager` 自動遷移舊配置檔案（i2cconfig.json, uartconfig.json, pwmconfig.json）
- 無破壞性變更，向後兼容
- 編譯測試通過（0 警告，0 錯誤）

**UsbDeviceManager Thread Safety Fix**
- 修復 `DisconnectAsync()` 的 NullReferenceException（競爭條件）
- 使用 Snapshot Pattern（局部變數快照）避免 TOCTOU 錯誤
- 修復 `DisconnectAsync()` 和 `DisconnectSync()` 方法（3 處）
- 關鍵經驗：在多執行緒環境中，檢查與使用參考型別欄位之間必須使用局部變數快照
- 新增「多執行緒安全規範」章節到 CLAUDE.md

### 2026-01-25

**v3.7.0: 日誌檔案自動加密功能**
- 根據操作模式自動加密日誌: User/BackDoor Mode (XOR 加密), Engineering Mode (明文)
- 新增 `XorEncryptedFileSink`: 繞過 StreamWriter 緩衝,直接控制加密過程
- 修復 StreamWriter 緩衝導致的 XOR key 索引錯位問題
- 增強 `AutoDetectAndDecrypt`: 支援日誌檔案 (非 JSON) 解密
- 新增 `IsReadableText()` 檢查: 控制字元 <10% 判定為可讀文字
- 動態日誌引擎: 模式切換時自動關閉舊日誌並創建新日誌
- **BREAKING CHANGE**: 舊的加密日誌無法解密 (需重新產生)
- Commit: c167739 (8 files, +1251/-71 lines)

**OPT-6: 配置整合架構與死鎖修復**
- 統一 I2C/UART/PWM 配置到 `appsettings.json`,建立 `BaseConfigService<T>` 抽象基類
- 修復 `SemaphoreSlim` 重複鎖定死鎖:使用 "Core" 模式分離帶鎖和不帶鎖的實現
- 實作 `ConfigurationManager` 自動遷移舊配置檔案
- 完成 `PwmTestViewModel` 遷移到 `PwmConfigService`

**MainWindow UI 結構文件與選單控制優化**
- 建立完整的 `MAINWINDOW_UI_STRUCTURE.md` (545 lines),涵蓋選單、工具列、狀態列和 Visibility 控制矩陣
- 優化 `ShowUartTests` 邏輯:新增 MXXXX 晶片專屬判斷 (BackDoor Mode 顯示)
- 修正 PropertyChanged 通知邏輯:Operation Mode 變更時通知所有選單控制屬性

### 2026-01-24

**OPT-4: 啟動死鎖修復**
- 修復 `Task.WaitAll()` 導致的 UI Thread 死鎖
- 移除啟動任務中的 Logger 調用,改用 `Debug.WriteLine`
- 關鍵經驗:避免在平行啟動任務中調用 UI 依賴的服務

**OPT-2: 晶片選擇統一化**
- 實施 Template Method Pattern,建立 `ChipFamilyViewModelBase`
- 修復 `GenericChipFamilyViewModel` 自動選擇不工作的問題
- 消除 400+ 行重複代碼,整體減少 27%

---

**最後更新**：2026-01-29 18:00
**維護者**：開發團隊
