# GEMINI.md

本文件提供 **GmtTestTool** 專案的背景資訊、核心架構與開發規範，供 Gemini 快速理解專案現狀。

## 🚀 專案摘要 (Project Overview)

**GmtTestTool** 是一款 WPF 應用程式，用於微控制器 (MCU) 暫存器的視覺化、編輯與硬體互動。支援多種晶片定義 (JSON)、USB (HID/CDC) 通訊，並具備強大的即時繪圖與硬體測試功能。

---

## 🛠 關鍵技術規範 (Technical Standards)

### 1. 開發慣例 (Coding Style)

- **語言**: **C# (WPF .NET 9.0)**。
- **MVVM**: 使用 `CommunityToolkit.Mvvm` (8.4.0)。
  - **屬性定義**: 必須優先使用 `[ObservableProperty]` (Source Generator)。
  - **命令定義**: 必須優先使用 `[RelayCommand]`。對於非同步命令，應處理 `Task` 並考慮 `CanExecute` 狀態。
  - **禁止手動實作**: 避免手動撰寫 `INotifyPropertyChanged` 或 `RelayCommand` 實例化程式碼，除非有特殊需求。
- **UI 設計**:
  - 優先使用 `<DockPanel>` 進行佈局 (Top/Bottom/Left/Center)，減少過度嵌套的 `<Grid>` (不超過 3 層)。
  - 所有 `TextBox` 綁定應設定 `UpdateSourceTrigger=LostFocus`，並搭配 `helpers:TextBoxBehavior.UpdateSourceOnEnterOrTab="True"`。這確保使用者按下 Enter 或 Tab 時會強制觸發 `UpdateSource` (同步 Register/Field/CRC) 並將焦點保留在原處。
  - 使用 `CustomMessageBox` 取代 `System.Windows.MessageBox`。
- **非同步與執行緒安全**:
  - 所有 I/O 綁定操作 (硬體、檔案) 必須使用 `Async/Await`。
  - **Semaphore 同步機制**: 在存取硬體匯流排或共享資源時，必須使用 `SemaphoreSlim` 實作非同步鎖定，以防止同時存取造成的封包衝突或死鎖 (Lock)。

### 2. 硬體通訊架構 (Hardware Stack)

- **傳輸層 (ITransportLayer)**:
  - **UsbHidTransport**: 基於 `HidSharp`，採用**事件驅動**非同步讀取，絕無 CPU 輪詢 (No Polling)。
  - **UsbCdcTransport**: 虛擬序列埠通訊 (Serial Port)，支援儀器通訊。
- **協議層**: `I2cOverHidService`, `UartOverHidService`, `UartOverCdcService`。
- **自動初始化**: `HardwareInitializationService` 負責 USB 連接後的自動初始化序列 (GPIO -> I2C -> PWM)。

### 3. 繪圖模組 (Plot Module - ScottPlot 5)

- **高效能優化**:
  - **30 FPS 渲染節流 (Throttling)**。
  - **Min-Max 數據抽取 (Decimation)**：支援 10 萬點以上流暢顯示。
  - **ConcurrentQueue**: 確保線程安全的批次數據處理。
- **API 驅動**: 透過 `IPlotService` 提供全域非同步介面 (游標控制、訊號增刪、精確度設定)。

---

## 🏗 核心架構詳解 (Core Architecture Details)

### 1. MVVM Source Generators 範例

```csharp
// ✅ 正確：使用 Source Generator 自動生成屬性與命令
[ObservableProperty]
private string _name; 

[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
private async Task ReadRegister()
{
    // ...
}
```

### 2. 依賴注入生命週期 (DI Lifecycle)

所有服務與 ViewModel 皆透過 `ServiceCollectionExtensions.AddApplicationServices()` 註冊：

- **Singleton**: `ILogger`, `MainViewModel`, `ConsoleViewModel`, `I2cConfigService` (需保持狀態的全域服務)。
- **Transient**: `MainWindow`, `ConsoleWindow`, 子視窗 (每次開啟建立新實例)。
- **注入原則**: 嚴格使用**建構子注入 (Constructor Injection)**。

### 3. 事件驅動 HID 讀取機制 (Event-Driven HID)

⚠️ **禁止使用輪詢 (Polling)**。必須使用 `SemaphoreSlim` 搭配事件回調：

```csharp
// ✅ 正確：事件驅動
var data = await _hidReportParser.WaitForCommandAsync(timeout);
// 內部實作：Semaphore.WaitAsync() -> USB Interrupt Callback -> Queue -> Semaphore.Release()
```

### 4. 硬體服務層 Guarded Execution 模式

為減少重複檢查連線與資源鎖定代碼，所有硬體服務 (`UartOverHidService`, `I2cOverHidService`) 應採用 **Guarded Execution** 模式：

```csharp
private async Task ExecuteGuardedAsync(Func<Task> action, string name)
{
    if (!IsConnected) throw ...;
    if (IsBootDevice()) return; // Boot 保護
    if (!await _lock.WaitAsync(...)) throw ...;
    try { await action(); }
    finally { _lock.Release(); }
}
```

---

## 🛠 常見開發流程 (Common Workflows)

### 1. 新增視窗 (Adding New Window)

1. 在 `Views/` 建立 XAML + Code-behind。
2. 在 `ViewModels/` 建立對應 ViewModel (繼承 `ObservableObject`)。
3. 在 `ServiceCollectionExtensions` 註冊為 **Transient**。
4. **重要**: 子視窗**不設定 Owner** (避免層級問題)，依賴明確的 `Closed` 事件清理。

### 2. 新增硬體協定 (Adding Protocol)

1. 建立實作 `IHardwareInterface` 的服務類別。
2. 注入 `ITransportLayer` 處理底層通訊。
3. 在 DI 容器中註冊服務。
4. 更新 UI 允許使用者選擇新協定。

### 3. 欄位監控 (Tagged Fields)

使用 `RegisterLookupHelper` 與 `TaggedFieldsViewModel`：

```csharp
// 監控特定 Tag 的欄位並註冊變更事件
var taggedVM = new TaggedFieldsViewModel(logger);
taggedVM.LoadFields(registerTree, new[] { "MotorControl" });
taggedVM.RegisterAction("MotorControl", field => { ... });
```

---

## ⚡ 效能與最佳化 (Performance & Optimization)

### 1. 複雜介面切換優化 (Speed Curve Case)

針對重量級控制項 (如 ScottPlot)，**禁止**使用 `DataTrigger` 動態建立 UserControl。
**解決方案**: 使用 `Grid` 預先建立所有控制項，並透過 `Visibility` 進行切換。

- **效果**: 切換延遲由 2-5 秒降至 <100ms。

### 2. 非同步渲染原則

1. **優先級**: `Refresh()`應使用 `DispatcherPriority.Background`。
2. **初始化**: `OnDataContextChanged` 應使用 `DispatcherPriority.Loaded` 延遲繪圖。
3. **防重入**: 檢查 `_isInitialized` 與 `_isDrawing` 旗標。

---

## 📂 檔案結構與資源 (Resources)

- **配置路徑**: 所有設定檔 (`usbconfig.json`, `i2cconfig.json`, `appsettings.json`, `pwmconfig.json`) 皆位於 `configuration/` 資料夾。
- **晶片定義**: `chips/` 下的 JSON 檔案定義了暫存器結構。**優先級**: 檔案系統 `chips/` > 嵌入式資源 (Embedded Resource)。
- **動態表達式**: `JsonParser` 支援 `optionsFormula` (C# 腳本)，並在單一檔案發布時具備 Regex 備援機制。

---

## 🧠 核心邏輯與記憶 (Gemini Added Memories)

### 1. 啟動與連線流程 (Smart Startup Flow)

1. **USB 偵測**: 掃描 `usbconfig.json` 中的 VID/PID (由 `UsbDeviceManager` 背景監控，500ms 間隔)。
2. **韌體檢查**: 連接後比對 `appsettings.json` 版本的韌體。
3. **硬體初始化**: 執行 `HardwareInitializationService` 定義的初始化序列。
4. **JSON 載入**: 初始化 `RegisterViewViewModel` 並載入晶片定義。

### 2. 操作模式 (Operation Mode)

- **UserMode (預設)**: 隱藏 Tag 為 "backdoor" 的周邊節點。
- **全域快捷鍵**: 支援在**所有視窗**中使用以下組合鍵切換模式 (由 `App.xaml.cs` 透過 `EventManager.RegisterClassHandler` 實作)：
  - **BackDoorMode**: `[CTRL+SHIFT+ALT]+F11`。顯示所有隱藏暫存器。
  - **EngineeringMode**: `[CTRL+SHIFT+ALT]+F1`。顯示所有隱藏暫存器。
- **過濾與 CRC 邏輯**:
  - `RegisterViewViewModel.cs` 使用 `item.Peripheral.Tag.Contains("backdoor")` 進行判斷，而非 DisplayName。
  - **全域 CRC 計算**: 在 `RegisterViewViewModel` 中提供雙 CRC 顯示 (排除 backdoor 暫存器)。

### 3. I2C 設備位址邏輯

- 暫存器讀寫時，優先使用 Peripheral 定義的 `Address` 作為 8-bit I2C 位址。
- 若未定義，預設使用 `0x90` (寫入) / `0x91` (讀取)。
- **I2C 設定同步**: `I2cConfigService` 為單一訊號源 (Source of Truth)，各 ViewModel 需訂閱 `ConfigChanged` 事件以同步參數。

### 4. 繪圖模組互動規範 (Plot Module - ScottPlot 5)

- **互動邏輯**:
  - **游標開啟 (`IsShowCursor = true`)**: 左鍵磁吸式捕捉 (200px)，右鍵圖表平移 (Pan)。
  - **游標關閉 (`IsShowCursor = false`)**: 左鍵圖表平移 (Pan)，右鍵框選縮放 (Zoom Rect)。
- **縮放行為**:
  - 滾輪預設為水平縮放，`Ctrl+滾輪` 為垂直縮放。
  - 手動縮放或框選縮放後，會自動關閉「Y 軸自動對齊 (Auto Scale Y-Axes)」以維持視角。
- **性能優化**: 採用 30 FPS 節流渲染與 Min-Max 數據抽取，支援 10 萬點以上數據。

### 5. 專案開發補丁與注意事項 (Important Fixes & Notes)

- **單一檔案發佈 (Single-File Publish)**:
  - `GmtTestTool.csproj` 已開啟 `<PreserveCompilationContext>true</PreserveCompilationContext>`。
  - `JsonParser.cs` 使用延遲載入 (Lazy Load) `ScriptOptions` 並實作了 Regex 備援機制，解決 Roslyn 在單一檔案環境下無法處理 `Enumerable.Range` 的問題。
- **UI 元件管理**:
  - 位於 `TabControl` 內的視圖 (如 M8322CA 速度曲線) 必須在 `Loaded` 與 `Unloaded` 事件中管理事件訂閱 (如 `RequestPlotUpdate`)。
  - 使用 `DockPanel` 佈局，避免過度使用 `Grid`。
  - 速度曲線圖 (Speed Curve) 應採 **Piece-wise linear (折線)** 顯示，而非平滑曲線。
- **Mermaid 圖表**: 在 labels 中包含括號或特殊字元時，必須使用雙引號包裹，例如：`NodeName["Label (With Parentheses)"]`。

### 6. 資源管理與退出流程 (Resource & Lifecycle)

- **預防 Lock**: 硬體讀寫介面必須封裝於 `await _semaphore.WaitAsync()` 區塊中，確保指令序列化執行。
- **APP 退出機制**:
  - 在 `App.xaml.cs` 的 `OnExit` 或主視窗關閉事件中，必須明確呼叫資源釋放邏輯。
  - **自動釋放資源**: 斷開所有已連線的 USB/串列埠設備，並停止背景監控工作。
  - **關閉子視窗**: 程式結束前應主動走訪並關閉所有開啟中的子視窗 (如 Console, Plot 視窗)，確保無殘留處理程序。

### 7. UI 元件規範 (UI Standards)

- **CustomMessageBox**: 專案內禁止使用 `System.Windows.MessageBox`，必須使用自定義的 `CustomMessageBox` (支援字型大小、顏色、置頂等設定)。
- **ConsoleWindow**: 日誌輸出視窗支援文字編輯與 Serilog 整合。
- **日誌加密**: 所有寫入磁碟的日誌檔案必須進行加密處理。

### 8. 主視窗導航架構 (Hierarchical Navigation)

- **多層級 ViewModel**:
  - `MainViewModel`: 頂層容器，管理 `CurrentFamilyViewModel`。
  - `IChipFamilyViewModel` (e.g., `M8322ViewModel`): 系列層級，負責管理該系列下的具體型號導航。
  - `ISpecificChipViewModel` (e.g., `M8322caViewModel`): 具體型號層級，對應實際的功能操作視圖。
- **動態視圖解析**: 使用 WPF `DataTemplate` 與 `ContentControl` 實現 ViewModel-First 的導航模式。
- **M8322 整合**: M8322 系列已採用新架構，並包含 `M8322View` 與 `M8322caUserControl` (原 `M8322caTestUserControl`)。

---

## 📋 最近更新 (Latest Updates: 2026-01-12)

- **UI 架構重構**: 主視窗導入「系列 -> 型號」的動態導航架構，支援多晶片系列的擴充。
- **M8322 系列整合**: 實作了 `M8322ViewModel` 與 `M8322View`，並將原有的 M8322CA 測試介面整合為標準視圖元件。
- **元件重命名**: 將 `M8322caTestUserControl` 更名為 `M8322caUserControl` 以符合新的命名規範。
- **全域熱鍵**: 在 `App.xaml.cs` 透過 `EventManager.RegisterClassHandler` 實作了全域熱鍵支援，確保在任何子視窗皆可使用 `Ctrl+Shift+Alt+F11/F1` 切換操作模式。
- **執行緒安全**: 全面導入 `SemaphoreSlim` 保護硬體存取資源，預防多緒併發導致的死鎖。
- **生命週期優化**: 實作 APP 退出時的自動資源回收與子視窗強制關閉邏輯。
- **繪圖 API 擴充**: `IPlotService` 現支援游標可見性與位置控制、X/Y 軸小數位數精確度設定。
- **繪圖縮放優化**: 修復了框選縮放視覺反饋，並實作了滾輪水平縮放與 `Ctrl+滾輪` 垂直縮放。手動縮放時會自動關閉 Y 軸自動對齊模式以防止畫面跳動。
- **UX 優化**: 繪圖訊號點選感應範圍提升至 200px，並修正了點選訊號與圖表平移的事件衝突。
- **欄位監控**: `M8322caViewModel` 實作了欄位屬性變更日誌記錄與 `ComboBox` 清單變更時的強制刷新機制。
- **啟動修復**: 解決 Mutex 導致的啟動卡死問題 (Zombie Process)。
- **UX 與同步優化**: 實作了 `TextBoxBehavior.UpdateSourceOnEnterOrTab`，解決了暫存器編輯時按下 Enter/Tab 數值未即時同步至欄位與 CRC 的問題，同時實現了「原地更新」而不跳轉焦點的互動需求。
- **WPF 效能優化 (ScottPlot)**: 針對包含 ScottPlot 等重量級控制項的多視圖切換，應從「DataTrigger 動態創建」改為「Grid 預先創建 + Visibility 切換」，可將切換延遲從 2-5 秒降至 < 100ms。
- **非同步渲染策略**: 圖表更新應遵循：1. `OnDataContextChanged` 使用 `Loaded` 優先級延遲繪圖；2. `Refresh()` 使用 `Background` 優先級執行；3. 使用 `_isInitialized` 與 `_isDrawing` 防護機制避免重入。
- **XAML 資源最佳化**: 複雜控制項切換時，優先在子控制項內使用「內嵌樣式 (Inline Style)」與 `StaticResource`，避免 `DynamicResource` 的尋找開銷或全域資源合併導致的 `XamlParseException`。

### 9. 暫存器數值載入與儲存規範 (Register Loading & Saving Rules)

- **CRC 更新邏輯**：
  - **檔案 CRC (FileCrc)**：僅在成功載入暫存器快照 (Snapshot) 檔案後更新，代表數值基準。
  - **即時 CRC (ChipCrc)**：在載入定義、讀取硬體、數值變更、重置等任何影響當前數值的操作後皆會更新。
  - **初始狀態**：載入晶片定義 (JSON) 時，僅更新即時 CRC，檔案 CRC 保持不變 (預設 0x0000)。
- **中繼資料 (Metadata)**：儲存時必須包含 `ChipTag`、當前 `RegisterCrc` (0xXXXX)、`AppVersion`、`FirmwareVersion` 及 `Timestamp`。
- **自動檔名命名規則**最後更新**：2026-01-17
**維護團隊**：Motor Test APP Development Team
**版本**：v3.2 (MXXXX 模組簡化版)
  - **Prefix (前綴)**:
    - `UserMode`: 使用晶片 Tag 並移除末尾兩個大寫字母（例如 `M8322CA` -> `M8322`）。
    - `Engineering/Backdoor Mode`: 使用完整晶片 Tag（例如 `M8322CA`）。
  - **CRC**: 4 位大寫十六進位，計算所有非 Backdoor 暫存器。載入時直接比對內容數值，不依賴解析檔名。
  - **Timestamp**: 格式為 `yyyyMMdd_HHmmss`。
- **儲存加密邏輯**：
  - **UserMode**：強制執行 **AES 加密**。
  - **Non-UserMode**：彈出對話方塊詢問使用者是否加密。
- **載入與比對邏輯**：
  - **解密行為**：
    - **UserMode**：自動偵測並解密 (支援加密與純文字 JSON)。
    - **Non-UserMode**：自動偵測並解密。
  - **Chip Tag 比對**：
    - **UserMode**：若不相符則提示 **"晶片版本不合"** 並終止。
    - **Non-UserMode**：若不相符則提示型號差異，並詢問使用者是否自動切換晶片。**支援跨系列 (JSON 檔案) 的全域導航與 UI 自動切換。**

---

### 10. 暫存器視圖多視窗同步 (Register View Multi-Window Synchronization)

- **架構問題**: 為支援獨立視窗開啟 (`RegisterViewViewModel` 為 `Transient`)，原本每個視窗會建立獨立的 `RegisterModel`，導致數據不同步。
- **解決方案 (Shared Model Cache)**: 引入 `ChipModelCacheService` (Singleton)。
  - **Single Source of Truth**: 所有視窗請求同一晶片數據時，皆回傳**同一個** `PeripheralModel` 快取實例。
  - **資料同步**: 因共享底層 Model，任一視窗修改 `Model.Register.Value`，其他視窗透過 `PropertyChanged` 自動更新。
- **記憶體管理 (Vital)**:
  - **IDisposable**: `RegisterItemViewModel` 實作了 `IDisposable`。
  - **防止洩漏**: Model 為長生命週期物件 (Cached)，ViewModel 為短生命週期 (Transient)。ViewModel 必須在銷毀時 (`ClearRegisterTree`) 明確**取消訂閱** Model 事件，否則會導致 Memory Leak。

---

## 📋 最近更新 (Latest Updates: 2026-01-24)

- **啟動日誌優化與 M8322BB 誤選修復**:
  - **日誌減量**: 在 `MainViewModel` 引入 2 秒冷卻機制，防止晶片切換循環；在 `M8322caViewModel` 將非關鍵欄位變更日誌降為 Debug。
  - **預設晶片邏輯**: `RegisterViewViewModel` 不再自動選中第一個晶片 (M8322BB)。現僅依據 `appsettings.json` 或 Registry 設定進行選擇，若無設定則保持 `null`，解決啟動時因為預設選中而觸發的錯誤廣播。
  - **控制台配置**: 恢復了從 `appsettings.json` 下的 `console.maxLineCount` 讀取控制台行數限制的功能。
  - **建置修復**: 修正 `SystemSettings` 重複屬性導致的編譯錯誤。

## 📋 最近更新 (Latest Updates: 2026-01-13)

- **暫存器快照規範實作**:
  - 實作了強化的「暫存器載入與儲存」規則，包含中繼資料 (Metadata) 完整性、UserMode 強制加密與型號比對邏輯。
  - **UserMode 安全性**: 實作了載入非加密檔案時彈出 "File format Error!!" 的強制機制，並優化了型號比對訊息，僅顯示精簡型號以符合規範。
  - **Non-UserMode 互動**: 儲存時新增加密詢問對話方塊；載入型號不符時改為「提示差異並詢問切換」而非自動切換。
  - **版本同步**: 串聯 `MainViewModel` 與 `RegisterViewViewModel`，確保快照能正確記錄當前 APP 與硬體韌體版本。
- **CRC 同步修正**:
  - 修正了全域 CRC (REG) 計算邏輯，改為根據所有非 Backdoor 暫存器的「絕對位址」進行全域排序計算。
  - **重大修復**: 解決了非 8-bit 暫存器在快照載入時 CRC 校驗失敗的問題。
  - **位元組對齊**: 修正了 `CrcHelper` 會截斷高位元組的 Bug，現在統一採 Big-Endian 序列計算。
  - **模型強化**: 在 `RegisterValueEntry` 中新增 `Size` 屬性，確保從快照檔案計算 CRC 時與 UI 模型完全一致。
  - **驗證邏輯優化**: 載入後優先使用 UI 模型重算 CRC 並與檔案標記值比對，提高校驗準確度。
- **效能最佳化**: 在 `PeripheralModel` 導入了 `IsSuppressingCrcUpdate` 抑制機制，於大量資料載入 (ApplySnapshot)、全域讀取 (ReadAll) 及批次重置 (Reset) 期間暫停 CRC 計算，待操作完成後執行單次全域更新，大幅提升 UI 流暢度並解決計算不同步問題。

## 📋 最近更新 (Latest Updates: 2026-01-17)

- **韌體更新架構重構與修復**:
  - **HID 衝突預防**: 在 `UsbConnectionViewModel` 中實作了嚴格的模式檢查，當裝置為 "Boot" 模式時（PID 0x575A），**強制跳過**韌體版本查詢，防止與 `FirmwareUpdateService` 的燒錄指令發生 HID 通道衝突。
  - **狀態隔離機制**: 引入 `_isFirmwareUpdating` 旗標，在自動更新流程中暫停所有背景版本檢查，解決了更新過程中因裝置重啟導致的對話框無限彈出問題。
  - **智能等待邏輯**: 實作了「BOOT -> Normal」的狀態機等待邏輯。更新完成後，系統會等待最多 30 秒，直到確認裝置從 Bootloader 模式成功切換回 Normal App 模式後，才進行版本驗證，避免讀取到錯誤的 Bootloader 版本號。
  - **手動更新流程修正**: 移除了燒錄完成後不穩定的 2 秒延遲，改為直接重啟並提示使用者手動插拔（若 USB 未自動枚舉），恢復了手動更新的穩定性。
  - **詳細日誌診斷**: 在自動更新等待過程中新增了每 2 秒一次的狀態日誌，協助快速診斷 USB 連接與模式切換問題。
  - **Bootloader 救援與防護 (重大修復)**:
    - **Transport 層攔截**: 在 `UsbHidTransport` 中實作了指令白名單機制。當裝置處於 `Boot` 模式時，僅允許 `RTC`, `MEMORY` 等韌體更新指令，**自動攔截並丟棄** 所有 GPIO/UART/PWM 等應用層指令。這徹底解決了啟動時因自動初始化導致 Bootloader 狀態錯亂而無法更新的問題。
    - **啟動救援流程**: 完善了 `MainViewModel` 的啟動流程，當偵測到 Bootloader 裝置時，自動跳過硬體初始化並提示修復。
    - **直接燒錄模式**: `FirmwareUpdateService` 新增 `skipBootloaderEntry` 模式，允許對已處於 Boot 模式的裝置直接進行燒錄，無需重複進入

### ✅ Recently Completed (最近完成)

- [x] **MXXXX Programming Module Code Simplification** (2026-01-17):
  - **Boilerplate Reduction**: Introduced `RunAsync` and `HandleModeSwitchAsync` helpers to unify busy/status/error handling across MXXXX ViewModels.
  - **Architecture**: Refactored `MxxxxViewModel` and `ProgrammingModeViewModel` to be more data-driven and cohesive.
- [x] **Register Data Structure Code Simplification** (2026-01-17):
  - **Hardware Services**: `I2cOverHidService` 與 `UartOverHidService` 全面導入 `ExecuteGuardedAsync` 模式，統一處理連接檢查、Boot 模式防護與 `SemaphoreSlim` 資源鎖定，大幅減少重複代碼。
  - **Binary Optimization**: 使用 `System.Buffers.Binary.BinaryPrimitives` 與 `Span<T>` 優化位元組操作，提升效能與可讀性。
  - **Queue Management**: 統一硬體回應佇列的清理與超時處理邏輯。
  - **WPF-HTML Sync Simplification**: 將 `M8322caViewModel` 與 `speedcurve.js` 的同步邏輯重構為**資料驅動 (Data-Driven)** 模式。
    - **Registry Pattern**: 在 C# 中使用 `RegisterSync` 統一註冊欄位，取代手動 Switch/Dictionary。
    - **Direct ID Matching**: HTML ID 統一對應 WPF Property Name (PascalCase)，實現 JS 端零配置綁定。
    - **Generic JS**: `speedcurve.js` 現可自動處理任何傳入的欄位與清單更新。
- **針對性代碼重構 III (Refactoring III)**:
  - **MXXXX Programming Module**: 大幅簡化了 `MxxxxViewModel`, `ProgrammingModeViewModel`, `MxxxxApiTestViewModel`。
  - **RunAsync Pattern**: 導入 `RunAsync` 輔助方法統一處理 `IsBusy`、狀態訊息與異常日誌，減少了約 30% 的重複指令代碼。
  - **RunAsync Pattern**: 導入 `RunAsync` 輔助方法統一處理 `IsBusy`、狀態訊息與異常日誌，減少了約 30% 的重複指令代碼。
  - **邏輯整合**: 整合了模式切換 (`HandleModeSwitchAsync`) 與晶片解析邏輯，提升代碼可讀性與維護性。

## 📋 最近更新 (Latest Updates: 2026-01-23)

- **介面與體驗優化 (UI/UX)**:
  - **GXXXX 標籤頁權限控制**: 實作了 User Mode 下自動隱藏 "Test" 與 "Pattern Generator" 標籤頁的邏輯，確保終端使用者介面簡潔。
  - **G8202P 摺疊選單**: 為 "Fault Flags", "Bypass Flags", "PG Sel" 等群組新增 Expander 控制項 (預設收合)，優化空間利用。

- **新功能與架構遷移 (Features & Migration)**:
  - **動態 GPIO 配置**: 系統現支援由 `appsettings.json` 動態載入 GPIO 設定檔，並透過 `Tag` 屬性進行彈性映射，不再寫死於程式碼中。
  - **G8202P V1 遷移**: 完成了舊版 `G8202PPage` 到 V1 架構 (`G8202pUserControl`) 的完整遷移與綁定實作。

- **系統穩定性與修復 (Stability & Fixes)**:
  - **G8202p 執行緒安全**: 修復了 `StartReadFault` 背景輪詢時的 Cross-thread 異常，改用 Delegate 模式以確保執行緒安全。
  - **Main Window CRC Sync**: 修復了多晶片模式下主視窗 CRC 顯示不同步的問題，並實現了即時 (Live) 更新機制。移除主視窗 redundant 的 "REG:"/"FILE:" 標籤。

## 📋 最近更新 (Latest Updates: 2026-01-20)

- **暫存器存檔邏輯優化**:
  - 修復了存檔時韌體版本顯示為 "Unknown" 的 Bug。透過公開 `UsbConnectionViewModel` 與 `MainViewModel` 的韌體查詢 API，在存檔前自動檢查並嘗試重新獲取版本號，確保快照 Metadata 的準確性。
  - **GXXXX 家族相容性**: 實作了針對 GXXXX 系列的特殊處理邏輯，包含自動隱藏加密 UI 與強制純文字存檔，確保不因加密問題導致存檔異常。
  - **Backdoor 儲存控制**: 在非 User Mode 下儲存配置時，新增「是否包含 Backdoor 暫存器」的互動詢問，預設為排除以保護硬體關鍵數據，但保留開發便利性。

- [x] **WebView2 Automation & Debugging** (2026-01-20):
  - **Automated Testing**: Integrated `Playwright` and `pytest` for robust WebView UI testing. Created `test_m8322_webview.py` covering title verification, mode switching, data entry, and screenshot reporting.
  - **Debugging Guide**: Created `WEBVIEW_DEBUG_TUTORIAL.md` detailing the setup for remote debugging and generating HTML test reports.
  - **Bug Fixes**:
    - Fixed asynchronous dropdown population issues by implementing strict wait logic in tests.
    - Fixed "Ghost Chart" issue where the old profile points persisted after switching modes by clearing `window.currentChartPoints` in JS.
    - Fixed CCO profile dropdown synchronization (using incorrect element IDs).

- [x] **Register View UX Enhancements** (2026-01-20):
  - **Context-Aware Batch Operations**: Refactored `ReadAll` and `WriteAll` to target only the currently selected peripheral (or the peripheral containing the selected register/field).
  - **Deselect All**: Added "Deselect All" to context menus to clear tree selection, enabling global chip selection and reset logic.
  - **Log Precision**: Batch operation logs now display the specific peripheral name for improved diagnostics.
  - **Reliable Selection Sync**: Fixed synchronization issues where clearing selection in the UI didn't update the underlying ViewModel.
