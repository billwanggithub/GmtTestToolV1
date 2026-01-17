# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-17 21:15
> **Current Phase:** UI Refinement & Multi-Chip Integration

## 🛠 Technical Context (Environment)

* **OS:** Windows 11
* **Framework:** .NET 9.0 (WPF)
* **Architecture:** MVVM (CommunityToolkit.Mvvm) - Hierarchical Navigation
* **Communication:** USB HID (HidSharp)
* **Build Tools:** dotnet CLI
* **Deployment:** Single-file publish supported
* **Plotting:** ScottPlot 5.1 (Optimized with Decimation & Throttling)
* **Web Sync:** SignalR (Embedded Kestrel) - Bidirectional WPF ↔ HTML

## 📋 Active Task List (Kanban)

### 🔄 In Progress (正在進行)

- [ ] **M8322CA UI 微調**: 檢查紫色標籤在 different system scaling 下的對齊情況。
- [ ] 韌體更新實測與時序微調 (待硬體回饋)
- [ ] 暫存器自動化驗證腳本開發
- [ ] **I2C/UART 多封包快取優化**: 提升大數據量傳輸效率。

### ⏳ Pending (待辦)

- [ ] 補齊更多單元測試 (擴展至 Communication Layer)
- [ ] 擴展動態下拉選單同步至其他晶片系列 (如 M8160)

### ✅ Recently Completed (最近完成)

- [x] **MXXXX Programming Module Code Simplification** (2026-01-17):
    - **Boilerplate Reduction**: Introduced `RunAsync` and `HandleModeSwitchAsync` helpers to unify busy/status/error handling across MXXXX ViewModels.
    - **Architecture**: Refactored `MxxxxViewModel` and `ProgrammingModeViewModel` to be more data-driven and cohesive.

- [x] **Register Data Structure Code Simplification** (2026-01-17):
    - **ValueFormatter**: Introduced a centralized helper for numeric formatting and parsing, eliminating duplication in `RegisterModel`.
    - **Build Stability**: Fixed `CS8618` warning in `M8322caViewModel` ensuring cleaner builds.

- [x] **硬體服務層與韌體更新模組重構** (2026-01-17):
    - **Guarded Execution**: `I2cOverHidService` 與 `UartOverHidService` 全面採用 `ExecuteGuardedAsync` 模式，統一處理連線檢查、Boot 模式防護與資源鎖定。
    - **FirmwareUpdateService**: 使用 `BinaryPrimitives` 與 C# Range Syntax 現代化二進位操作，並移除手動位移運算。
    - **代碼簡化**: 消除硬體服務中的重複佇列清理與超時邏輯，提升可維護性。

- [x] **WPF-HTML Sync Code Simplification** (2026-01-17):
    - **Data-Driven**: Replaced manual `switch` and dictionary mapping in `M8322caViewModel` with a registry-based system (`RegisterSync`), reducing boilerplate.
    - **Direct ID Matching**: Standardized HTML IDs to match WPF Property Names (PascalCase) for zero-configuration binding.
    - **Generic JS**: Refactored `speedcurve.js` to handle any field or list update dynamically without manual mapping code.

- [x] **MXXXX 系列 UI 重構與 PGM 選項優化** (2026-01-17):
    - **UI 調整**: 將 PGM (Pattern/Cascadable) 選項與「Web View」按鈕從頂部工具列移至左側側邊欄 (`Left Sidebar`)，改善視覺重心並統一操作邏輯。
    - **按鈕整合**: 在側邊欄新增「RPM Plot」按鈕，支援在 Online 模式下隨時重新開啟繪圖視窗。

- [x] **M8160 晶片定義整合與 Tag 屬性實作** (2026-01-17):
    - **定義合併**: 完成 `M8160.json` 與全域 `MXXXX.json` 的合併，實現單一入口管理 MXXXX 系列所有晶片.
    - **編輯器擴充**: 在 `ChipEditDialog` 中新增 `Tag` 屬性編輯功能，確保晶片中繼資料完整性.
    - **模型清理**: 移除了無效的 `IpdClLevelValue` 欄位與相關邏輯（確認不符合硬體定義）.

- [x] **RPM Plot 視窗重構 (ScottPlot 5)** (2026-01-15):
    - **架構升級**: 實作 `RpmPlotWindow`，使用與 Plot Module 一致的 `PlotViewModel` 架構，取代舊版 `PlotTestViewModel`。
    - **自動化註冊**: 進入 Online 模式時透過 `MxxxxOperationService` 自動向繪圖引擎註冊 "RPM" 訊號，支援即時數據流顯示。

- [x] **HTML Speed Curve 同步與 OOO 佈局修正** (2026-01-16):
    - **同步增效**: `speedcurve.js` 新增支援 `configMode`、`soType` 等標頭控制項的雙向同步.
    - **佈局校正**: 修正 HTML 端 OOO (Out of Operating) 模式的欄位順序 (YP3-YP1, XP1-XP3) 與選項內容，使其與 WPF 介面 1:1 對應.

## 🚧 Current Obstacles / Known Issues (卡點)
* **UsbCdcTransport** 目前尚未支援 `SendMixedDataAsync` (暫不影響目前 HID 主流操作)。
* **HTML Web View 離線問題**: 部分環境下 SignalR 可能因 CDN 或防火牆導致鏡像頁面連線失敗 (詳見 `HANDOFF_SpeedCurve_Debug.md`)。

## 📝 Handoff Notes (交接筆記)

### 重要架構決策

* **RunAsync Pattern for Commands** (2026-01-17):
    - Introduced a generic `RunAsync` helper in MXXXX ViewModels to unify `IsBusy` management, status messaging, and exception logging. Use this pattern for all new hardware commands.

* **Sidebar 為主的操作邏輯** (2026-01-17):
    - PGM 與 繪圖按鈕已統一至左側側邊欄。若未來新增 MXXXX 系列功能，請優先考慮放置於側邊欄而非頂部工具列.

* **RPM Plot 整合**:
    - `RpmPlotWindow` 依賴 `IPlotService`。當 `MxxxxViewModel` 關閉時，必須確保呼叫 `StopOperation()` 以釋放訊號訂閱，避免記憶體洩漏.

* **Speed Curve 切換機制** (2026-01-14):
    - 已從「DataTrigger 動態創建」改為「預先創建 + Visibility 切換」。
    - 注意：若未來新增第 5 個速度曲線模式，請在 Grid 中新增對應的預先創建控制項.

* **硬體服務開發規範** (2026-01-17):
    - **Guarded Execution**: 新增或修改硬體通訊服務 (`Services/Hardware/*.cs`) 時，必須使用 `ExecuteGuardedAsync` Helper 方法來確保「連線狀態檢查」、「Boot 模式防護」與「Semaphore 鎖定」的一致性。禁止手動複製貼上這些樣板代碼.

### 效能優化規範

* **渲染優化三原則**:
    1. 所有繪圖元件的 `Refresh()` 必須透過 `Dispatcher.BeginInvoke` + `Background` 優先級執行。
    2. `OnDataContextChanged` 中的繪圖調用必須使用 `Dispatcher.BeginInvoke` + `Loaded` 優先級延遲執行。
    3. 使用 `_isInitialized` 和 `_isDrawing` 防護機制避免重複繪圖.

### 技術文件

* **WPF-HTML 同步**: 遵循 `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` 中的 Rule #5 & #6.
* **M8322CA 優化**: 詳細歷程參見 `docs/M8322CA_SpeedCurve_UI_Update_Report.md`.

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved. Add handoff notes for significant architectural changes.