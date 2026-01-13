# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-13 16:30
> **Current Phase:** UI Architecture Refactoring & System Reliability Optimization

## 🛠 Technical Context (Environment)
* **OS:** Windows 11
* **Framework:** .NET 9.0 (WPF)
* **Architecture:** MVVM (CommunityToolkit.Mvvm) - Hierarchical Navigation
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
- [x] **CRC 演算法一致性修復與命名規範更新** (2026-01-13):
    - **CrcHelper 修正**：修正了原本會將所有 `uint` 數值截斷為單一位元組的邏輯錯誤，改為根據暫存器 `Size` 動態分配位元組（Big-Endian），解決 16/32-bit 暫存器校驗失敗的問題。
    - **快照模型強化**：在 `RegisterValueEntry` 中新增 `Size` 屬性，確保快照檔案具備完整的校驗中繼資料。
    - **自動檔名命名規則**：實作智慧型前綴邏輯，`UserMode` 下自動移除型號字尾（如 `M8322CA` -> `M8322`），`EngineeringMode` 則保留完整標記，並整合 CRC 與時間戳記。
    - **驗證邏輯優化**：在載入快照後優先使用具備完整中繼資料的 UI 樹模型重新計算基準 CRC，提高校驗準確度。
- [x] **CRC 同步修正與效能最佳化** (2026-01-13):
    - **全域 CRC 演算法修正**：改採所有非 Backdoor 暫存器的「絕對位址」進行全域排序計算，確保 REG CRC 結果穩定且正確。
    - **大量更新效能最佳化**：於 `PeripheralModel` 導入 `IsSuppressingCrcUpdate` 抑制機制，在 `ReadAll`、`ApplySnapshot` 與 `ResetVisibleRegisters` 期間暫停重複計算，大幅提升 UI 流暢度。
    - **同步邏輯完善**：確保在批次操作結束後執行單次全域更新，解決 UI 顯示與底層數值不同步問題。
- [x] **UI 架構重構 (UI Architecture Refactoring)** (2026-01-12):
    - 導入 `IChipFamilyViewModel` 與 `ISpecificChipViewModel` 介面。
    - 實作「系列 -> 型號」的動態導航架構 (Hierarchy Navigation)。
    - 重構 `MainWindow` 為 `DockPanel` + `ContentControl` 模式，移除硬編碼視圖。
- [x] **M8322 系列整合** (2026-01-12):
    - 建立 `M8322ViewModel` (系列容器) 與 `M8322View` (系列視圖)。
    - 整合 `M8322caViewModel` 至新架構中。
    - 將 `M8322caTestUserControl` 更名為 `M8322caUserControl` 並修正相關引用。
- [x] **全域熱鍵支援 (Global Hotkeys)** (2026-01-09):
    - 於 `App.xaml.cs` 透過 `EventManager.RegisterClassHandler` 實作全域熱鍵。
    - 支援 `Ctrl+Shift+Alt+F11/F1` 在任何視窗切換 BackDoor/Engineering 模式。
- [x] **Speed Curve 互動游標實作 (Cursor Feature)** (2026-01-09):
    - **封裝互動輔助類別**：實作 `SpeedCurvePlotHelper` 統整 ScottPlot 5 游標邏輯，支援滑鼠座標轉座標數值與最近點吸附 (Snapping)。
    - **多模式整合**：將游標功能整合至 COO、CCO、COP、OOO 四種控制項，並於狀態區塊提供 CheckBox 開關與即時數值顯示。
    - **UI 優化**：更新狀態區塊佈局，確保游標座標文字 (`XP: XX.X%, YP: YY.Y%`) 清晰易讀。
- [x] **M8322CA Speed Curve Tuning 完整實作** (2026-01-09):
    - **多模式 UI 支援**：實作 COO、CCO、COP、OOO 四種速度曲線模式的獨立佈局與 UserControl。
    - **Draggable Canvas 架構**：引入「可拖曳畫布」機制，允許在工程模式下自由調整所有參數控制項的位置，以達成像素級的介面還原。
    - **互動修正**：解決了 ComboBox 在拖曳層中無法點擊的問題 (`IsInteractive` check)。
    - **OOO 模式專屬邏輯**：
        - 實作 XP1 Shutdown Mode 的自定義遞減列表 `{7.82, 4.695, 1.57, 0}`。
        - 修正 XP2 列表計算公式為 Base 75%。
        - 實作 OOO 模式下的暫存器重映射 (RP1->XP3, RP2->YP3)。
        - 繪圖邏輯支援 Shutdown (階梯狀) 與 Min Mode (平坦狀) 的啟動行為。
    - **COO/COP 模式優化**：
        - 隱藏不必要的 RP2 控制項。
        - 啟用右側 Y 軸顯示 RPM (%)。
        - 修正起轉/停轉點的計算邏輯。
    - **RPM 計算修正**：更新公式為 `(Duty% * CloseLoopRPM / 100)`，並確保取值來源與精度正確。
    - **全方位日誌**：針對模式切換、參數變更、繪圖刷新加入詳細日誌。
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

## 🚧 Current Obstacles / Known Issues (卡點)
* **Note:** `UsbCdcTransport` 目前尚未支援 `SendMixedDataAsync`。

## 📝 Handoff Notes (交接筆記)
* **Speed Curve 模組完成**:
    - `M8322caUserControl` (原 `M8322caTestUserControl`) 現在是一個功能完整的速度曲線調校工具，具備即時繪圖、拖曳佈局調整與複雜的參數連動邏輯。
    - 所有核心邏輯（OOO 模式重映射、啟動行為、RPM 計算）皆已驗證並與 Legacy V0 專案對齊。
    - 文件已更新至 `docs/M8322CA_SPEED_CURVE_DOCUMENTATION.md`。

* **架構優勢**:
    - **Draggable Canvas** 模式證明了其在「高擬真儀表板」場景下的價值，未來可應用於其他類似需求的晶片面板。
    - **ViewModel 動態綁定** 機制成功處理了複雜的 Register-to-UI 映射與計算依賴。

* **下一步建議**:
    - **參數持久化**：考慮將使用者拖曳後的 Canvas 座標儲存至設定檔，以便下次啟動時恢復自定義佈局。
    - **更多驗證**：在真實硬體上驗證 RPM 計算與實際轉速的吻合度。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved.