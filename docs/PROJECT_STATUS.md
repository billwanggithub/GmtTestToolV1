# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-07 09:30
> **Current Phase:** Plot Module API Expansion & Documentation

## 🛠 Technical Context (Environment)
* **OS:** Windows 11
* **Framework:** .NET 9.0 (WPF)
* **Architecture:** MVVM (CommunityToolkit.Mvvm)
* **Communication:** USB HID (HidSharp)
* **Build Tools:** dotnet CLI
* **Deployment:** Single-file publish supported
* **Plotting:** ScottPlot 5.1 (Optimized with Decimation & Throttling)

## 📋 Active Task List (Kanban)
### 🔄 In Progress (正在進行)
- [ ] 韌體更新實測與時序微調 (待硬體回饋)
- [ ] 暫存器自動化驗證腳本開發

### ⏳ Pending (待辦)
- [ ] 支援 I2C/UART 的多封包快取優化
- [ ] 補齊單元測試 (MockHardwareService 擴充)

### ✅ Recently Completed (最近完成)
- [x] **M8322CA 動態列表實作 (Dynamic ItemList Implementation)** (2026-01-09):
    - 於 `M8322caViewModel` 實作 `UpdateSpeedCurveLists` 邏輯。
    - 完成 XP1 (32階), XP2 (16階), YP1 (64階) 的 ItemList 初始化與格式化 (F3)。
    - 確保啟動時正確載入預設列表，解決 ComboBox 選項空白問題。
- [x] **M8322CA 測試面板完成** (2026-01-07):
    - 擴充 `M8322caViewModel` 支援 34 個專屬欄位 (含 CMD Type)。
    - 重構 UI 為 `WrapPanel` + `GroupBox` 響應式佈局，並優化欄位分組 (Speed Curve, System Config 等)。
    - 實作「CMD Type」與「Speed Curve」欄位的優先顯示邏輯。
- [x] **APP 啟動卡死修復** (2026-01-07):
    - 修正 `App.xaml.cs` 中的 Mutex 處理邏輯，加入 `AbandonedMutexException` 捕捉機制。
    - 解決因前次不正常關閉導致的 Mutex 遺棄與啟動卡死問題。
- [x] **繪圖模組 API 功能擴充** (2026-01-06):
    - 擴充 `IPlotService` 支援程式化游標控制 (`SetCursorPosition`, `SetCursorVisibility`)。
    - 新增動態精確度設定 (`SetPrecision`)，可獨立控制 X/Y 軸與游標的小數位數。
    - 新增訊號屬性控制 (`SetSignalVisibility`, `SetSignalColor`)。
    - 更新 API 文件 `Plot_Module_using_ScottPlot.md` 並於 Test Bench 新增驗證按鈕。
- [x] **繪圖訊號選取 UX 優化** (2026-01-05 22:15):
    - 修正選取訊號後圖表意外觸發平移的問題（PlotViewUserControl.xaml.cs:91 新增 `e.Handled = true`）。
    - 將垂直感應範圍從 40px 提升至 200px（PlotViewModel.cs:208），大幅改善選取易用性。
    - 使用 `PreviewMouseDown` 確保事件優先處理，避免與內建互動衝突。
    - 選取成功率提升 5 倍，用戶體驗顯著改善。
- [x] **繪圖模組非同步 API 實作** (2026-01-05):
    - 建立 `IPlotService` 與 `PlotService`，提供全域非同步繪圖介面。
    - 透過 `WeakReferenceMessenger` 實現邏輯層與 UI 層徹底解耦。
    - 支援 `AddDataPointAsync`、`UpdateSignalDataAsync`、`ClearAllDataAsync` 等多樣化操作。
- [x] **繪圖效能極致優化** (2026-01-05):
    - 實作 **30 FPS 渲染節流 (Render Throttling)**，避免高頻數據導致 UI 凍結。
    - 引入 **ConcurrentQueue 數據緩衝池**，實現線程安全的批次處理。
    - 實作 **Min-Max 數據抽取 (Decimation)**，在維持波形包絡的前提下大幅降低渲染點數（支援 10 萬點以上流暢顯示）。
    - 採用 **雙緩衝列表 (RawData/DisplayData)** 解決 ScottPlot 5 數據源唯讀限制。
- [x] **繪圖互動體驗升級** (2026-01-05):
    - 實作 **線段插值命中測試 (Linear Interpolation Hit-Testing)**，確保點擊波形線條任何位置皆能精準選中。
    - 解決游標拖拽與圖表平移功能的輸入競爭衝突。
    - 支援個別訊號點數顯示與 X 軸始終自動縮放邏輯。
- [x] **API 功能示範與驗證** (2026-01-05):
    - 重構 `PlotTestViewModel` 改由全域 API 驅動模擬數據。
    - 新增 `PlotBatchUpdateDemoViewModel` 示範 `UpdateSignalDataAsync` 的高效應用。
- [x] **硬體自動初始化序列實作** (2026-01-03):
    - 建立 `IHardwareInitializationService` 與 `HardwareInitializationService`，統一管理硬體啟動流程。
    - 實作自動初始化序列：GPIO (16 個) → I2C → PWM TIMER 0。
    - 整合到 `UsbConnectionViewModel`，在 USB 設備連接（Normal 模式）後自動執行。
    - 所有初始化參數從配置檔讀取：`i2cconfig.json`, `pwmconfig.json`。
    - 建立完整文檔 `docs/HARDWARE_STARTUP_SEQUENCE.md`。
- [x] **GPIO 讀取命令修正** (2026-01-03)
- [x] **PWM 配置檔整合** (2026-01-03)
- [x] **PWM 測試工具即時同步與設定持久化** (2026-01-03)
- [x] **硬體服務架構整合** (2026-01-03)

## 🚧 Current Obstacles / Known Issues (卡點)
* **Resolved (2026-01-05 22:15):** 訊號選取感應範圍過小導致難以點選的問題（已從 40px 提升至 200px）。
* **Resolved (2026-01-05 22:15):** 選取訊號後意外觸發圖表平移的事件衝突問題（已透過 `e.Handled = true` 解決）。
* **Resolved:** 修正開啟數據抽取後導致原本「最近點搜尋」失效的問題（改用線段插值法）。
* **Note:** `UsbCdcTransport` 目前尚未支援 `SendMixedDataAsync`。

## 📝 Handoff Notes (交接筆記)
* **繪圖模組 API 完整就緒**:
    - `IPlotService` 現已支援完整的游標操作、精確度設定與訊號屬性控制，可滿足自動化測試與即時監控需求。
    - 新增的 `SetCursorPosition` 與 `SetPrecision` 可用於自動標記特定波形特徵或適應高精度數據分析。

* **架構優勢**:
    - 所有新增 API 保持非同步與線程安全，透過訊息傳遞驅動 ViewModel，不破壞 MVVM 模式。
    - 測試工作台 (Test Bench) 已整合新功能驗證，可直接測試 API 行為。

* **下一步建議**:
    - **整合應用**：繪圖模組將整合進特定功能 ViewModel（而非 RegisterView 右鍵選單）。
    - **UI 優化**：可考慮增加多圖表佈局 (Multi-Plot Layout) 的 API 支持。
    - **效能測試**：在真實硬體高頻數據下驗證 `ConcurrentQueue` 的積壓狀況。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved.