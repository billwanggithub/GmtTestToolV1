# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 📑 目錄

- [快速開始](#快速開始)
- [專案概覽](#專案概覽)
- [核心架構](#核心架構)
- [開發規範](#開發規範)
- [常見工作流程](#常見工作流程)
- [效能與最佳化](#效能與最佳化)
- [文件索引](#文件索引)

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
```

### 清理作業

**自動清理保留檔名**：使用 slash command 清除 Windows 保留檔名（NUL, CON, PRN 等）

```
/delete-reserved-files
```

此命令會自動掃描專案根目錄並刪除任何保留名稱檔案。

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

- **Singleton**：`ILogger`, `MainViewModel`, `ConsoleViewModel`, `I2cConfigService`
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

- **UART over USB/HID**：`UartOverHidService` + `UsbHidTransport`
- **I2C over USB/HID**：`I2cOverHidService` + `UsbHidTransport`
- **UART over USB/CDC**：`UartOverHidService` + `UsbCdcTransport`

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

### 4. 視窗管理規範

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

### 4. 設計時資料支援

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

### 功能指南

| 主題 | 文件 |
|-----|------|
| 標籤欄位監控 | `TaggedFields/TAGGED_FIELDS_DEMO.md` |
| 值變更高亮 | `REGISTER_COLOR_HIGHLIGHTING.md` |
| 設計時預覽 | `DESIGN_TIME_DATA.md` |
| 速度曲線優化 | `docs/SpeedCurve_Performance_Optimization_Summary.md` |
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

**最後更新**：2026-01-23
**維護者**：開發團隊
