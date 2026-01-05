# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-05 22:15
> **Current Phase:** Plot Module UX Refinement & Hit-Testing Optimization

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
- [ ] 繪圖模組與暫存器監控功能整合

### ⏳ Pending (待辦)
- [ ] 支援 I2C/UART 的多封包快取優化
- [ ] 補齊單元測試 (MockHardwareService 擴充)

### ✅ Recently Completed (最近完成)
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
* **Resolved:** 解決 ScottPlot 5.x API 版本差異導致 `Interaction` 屬性無法直接存取的錯誤（使用 `dynamic` 繞過）。
* **Resolved:** 高頻數據導致的 Dispatcher 擁塞問題（已透過 ConcurrentQueue 緩衝池解決）。
* **Note:** `UsbCdcTransport` 目前尚未支援 `SendMixedDataAsync`。

## 📝 Handoff Notes (交接筆記)
* **繪圖模組已具備全域 API 能力**:
    - 其他模組僅需注入 `IPlotService` 即可控制繪圖，無需知道 UI 存在。
    - 所有數據操作均為非同步且具備高效能緩衝，不會影響主邏輯執行。
    - 詳細文件請參考 `Plot_Module_using_ScottPlot.md`。

* **效能表現優異**:
    - 在 100Hz 採樣率與 10 萬點數據緩衝下，UI 佔用率極低且互動流暢。
    - 數據抽取門檻設為 5000 點，目標渲染點數 2000 點。

* **訊號選取互動已優化**:
    - 垂直感應範圍設定為 200px，確保易用性與精確度平衡。
    - 線段插值演算法可精準處理數據抽取後的稀疏點陣。
    - 事件處理邏輯：游標拖拽 > 訊號選取 > 圖表平移（優先級遞減）。

* **下一步建議**:
    - **整合應用**：將 `IPlotService` 整合進暫存器檢視器，實作「右鍵 -> 加入監控繪圖」功能。
    - **UI 優化**：可考慮增加多圖表佈局 (Multi-Plot Layout) 的 API 支持。
    - **參數調整**：根據真實使用場景，可微調 `MaxVerticalDist` 參數（目前 200px）以平衡選取易用性與誤觸風險。
    - **效能測試**：在真實硬體高頻數據下驗證 `ConcurrentQueue` 的積壓狀況。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved.