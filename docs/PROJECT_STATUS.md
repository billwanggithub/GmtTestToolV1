# 🚀 Project Status & Handoff Context

> **Last Updated:** 2026-01-16 23:08
> **Current Phase:** WPF-HTML Synchronization & Dynamic Dropdown Implementation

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

- [ ] **M8322CA UI 微調**: 檢查紫色標籤在不同系統縮放比例下的對齊情況 (from Handoff Notes)。
- [ ] 韌體更新實測與時序微調 (待硬體回饋)
- [ ] 暫存器自動化驗證腳本開發

### ⏳ Pending (待辦)

- [ ] 支援 I2C/UART 的多封包快取優化
- [ ] 補齊單元測試 (MockHardwareService 擴充)
- [ ] 擴展動態下拉選單同步至其他晶片系列

### ✅ Recently Completed (最近完成)

- [x] **M8322CA Output Driver 動態下拉選單同步** (2026-01-16):
    - **問題背景**:
        - HTML 介面使用硬編碼的 `<option>` 標籤，導致晶片定義變更時需手動同步。
        - WPF → HTML 單向同步失效，僅 HTML → WPF 有效。
        - 複合屬性 (PwmFrequency, FloatingPhase) 使用整數索引但 HTML 使用文字選項，導致同步錯誤。
    - **核心解決方案**:
        - **後端 (M8322caViewModel.cs)**:
            - 在 `BroadcastFullStateToWeb()` 新增 Output Driver 欄位數值與 ItemList 元數據（Line 643-690）。
            - 實作 `SetupOutputDriverFieldWatchers()` 方法訂閱 `Field.PropertyChanged` 事件（Line 893-918）。
            - 在 5 個動態列表更新方法的 `finally` 區塊加入 `ThrottleBroadcastFullStateToWeb()` 呼叫。
            - 修正 `OnPwmFrequencyChanged()` 與 `OnFloatingPhaseChanged()` 加入廣播機制（Line 1466, 1491）。
        - **前端 (m8322ca_interface_new.js)**:
            - 建立反向欄位映射 (reverseFieldMappings) 提升查找效率為 O(1)（Line 94-101）。
            - 在 `FullStateUpdated` 事件中新增 Output Driver 下拉選單動態填充邏輯（Line 498-507）。
            - 實作複合屬性特殊處理，使用 `selectedIndex` 而非 `value`（Line 522-536）。
            - 加入 `isSyncing` 防護機制避免無限迴圈（Line 510, 539）。
        - **HTML (m8322ca_interface_new.html)**:
            - 移除所有 7 個 Output Driver 下拉選單的硬編碼 `<option>` 標籤。
    - **關鍵 Bug 修正**:
        - **XP2 還原邏輯缺失**: 修正從 OOO 模式切換回 COO/CCO/COP 時，XP2 欄位仍顯示 OOO 降序數值的問題（Line 1340-1344）。
        - **驅動頻率同步失敗**: 修正 PwmFrequency 使用索引值導致的 HTML 選項錯位問題。
    - **技術亮點**:
        - **欄位監控器**: 透過 PropertyChanged 事件訂閱實現物件屬性內部變更偵測。
        - **反向映射最佳化**: 從 O(n) filter 改為 O(1) 字典查找。
        - **節流廣播機制**: 200ms 防抖計時器合併頻繁變更，降低 SignalR 流量。
    - **測試結果**: ✅ WPF ↔ HTML 完全雙向同步 | ✅ 動態下拉選單正確填充 | ✅ 執行階段列表變更即時同步 | ✅ 複合屬性索引對應正確
    - **文件產出**:
        - 更新 `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` (新增 Rule #5, #6 與最近改進章節)
        - 更新 `docs/M8322_Dynamic_Binding_Analysis.md` (新增 Section 4: WPF-HTML 同步)
        - 新增 `docs/OutputDriver_Dynamic_Dropdown_Implementation_2026-01-16.md` (完整實作摘要)
        - 新增 `docs/DOCUMENTATION_UPDATE_2026-01-16.md` (文件更新追蹤)
- [x] **M8322CA 速度曲線 UI 樣式更新與效能優化** (2026-01-14):
    - **標籤樣式升級**: 將速度曲線介面 (COO, CCO, OOO, COP) 及主配置分頁中的所有標籤從 `TextBlock` 改為紫色背景 (`#A080D0`) 的 `TextBox`。支援文字選取，並與一般暫存器欄位 (藍/綠背景) 形成鮮明視覺區隔。
    - **解決資源載入崩潰**: 修正了因 `ResourceDictionary` 重複初始化與 `StaticResource` 找不到資源導致的 `XamlParseException`。改採「內嵌樣式 (Inline Styles)」與「局部資源管理」策略，大幅提升資源解析的穩定性。
    - **消除切換卡頓 (UI Unresponsive)**:
        - **第一階段優化** (2026-01-14 初版):
            - **非同步渲染**: 將 ScottPlot 的 `Refresh()` 操作改為透過 `Dispatcher.BeginInvoke` (Background 優先級) 執行，防止重繪阻塞 UI 執行緒。
            - **初始化保護**: 實作 `_isInitialized` 與 `_isDrawing` 防護機制，避免在 UserControl 載入瞬間觸發多次無意義的重複繪圖。
            - **效能優化**: 將樣式引用從 `DynamicResource` 改回 `StaticResource` 並配合內嵌定義，消除了動態切換視圖時向上走訪資源樹的開銷。
        - **第二階段優化** (2026-01-14 修正版):
            - **根本原因**: 發現 `OnDataContextChanged` 中的 `DrawSpeedCurve()` 是同步調用，在視圖切換時立即阻塞 UI 執行緒進行繪圖計算。
            - **修正方案**: 將 `OnDataContextChanged` 中的同步調用改為非同步延遲執行 (`Dispatcher.BeginInvoke` with `Loaded` priority)，讓 WPF 優先完成視覺樹建立。
            - **影響範圍**: 所有四個速度曲線控制項 (COO, CCO, COP, OOO) 的 `Views/M8322ca/*Control.xaml.cs` 檔案。
        - **第三階段優化** (2026-01-14 終極版):
            - **真正的根本原因**: `M8322caUserControl.xaml` 使用 DataTrigger 動態創建 UserControl，每次切換時會同步創建新實例並初始化 ScottPlot（最重的同步操作）。
            - **策略轉換**: 從「動態創建」改為「預先創建 + Visibility 切換」。
            - **核心變更**: 在 `M8322caUserControl.xaml:428-468` 行，將 `ContentControl` + `DataTrigger` 改為 `Grid` + 四個預先創建的控制項，使用 `NumericEqualityToVisibilityConverter` 控制可見性。
            - **新增工具**: 創建 `NumericEqualityToVisibilityConverter` (`Converters/VisibilityConverters.cs`) 並註冊至 `Resources/Converters.xaml`。
            - **效能特性**: 首次載入稍慢（+1-2 秒），但後續切換極快（<5% CPU），記憶體增加約 4-6 MB。
    - **文件紀錄**: 完成 `docs/M8322CA_SpeedCurve_UI_Update_Report.md`，詳細紀錄三階段優化歷程、效能對比、設計權衡與經驗教訓。
- [x] **M8322CA 速度曲線 UI 重構與問題修復** (2026-01-13):
    - **UI 自動縮放與捲軸修復**: 移除了速度曲線控制項內部的捲軸，並將 padding 設為 0，確保 `GenericChipFamilyView` 中的外層 `Viewbox` 能正確接管縮放，解決了內容無法隨視窗大小調整的問題。
    - **欄位物件大小異常修正**: 移除了 `CanvasFieldTemplate` 中的 `Viewbox`，讓 XP/YP 等欄位控制項恢復自然尺寸，解決了顯示過大的問題。
    - **佈局結構優化**: 移除了所有速度曲線 XAML 中的冗餘 `Grid` 層級，將尺寸與背景屬性整合至 `ListBox`，並同步更新了後端 `ExportLayout` 邏輯。
    - **佈局一致性統一**:
        - 統一了 COO, CCO, COP, OOO 四種模式的圖表位置 (`Left=250`, `Top=15`)。
        - 統一了左側控制欄 (YP/RP) 的垂直排列規則：高位 (`25`), 中位 (`180`), 低位 (`380`)。
        - 統一了底部控制欄 (XP) 的水平排列規則。
        - 將 CCO 與 COP 模式的 `RP1` 與 `RP2` 位置互換，使 `RP2` (Limit) 位於頂部，`RP1` (Start) 位於底部，與 COO 模式一致。
        - 在 CCO 與 COP 模式中新增 `Min. Duty (%)` (YP1) 並定位於 `Top=340` (RP1 上方)。
    - **RPM Limit 下拉選單修復**: 解決了 COP 模式中 `RPM Limit` 與 `Latch` 顯示為 CheckBox 的問題。根本原因為 M8322CA 的 JSON 定義中 REG0B[0] 欄位缺少 `options` 屬性，導致 `JsonParser` 無法設置 `ItemList`。已直接在 `chips/MXXXX.json` 中補齊定義，並移除 ViewModel 中的臨時修補代碼，讓系統遵循正確的資料流程 (JSON → Parser → Model → UI)。
- [x] **CRC 演算法一致性修復與命名規範更新** (2026-01-13):
    - **CrcHelper 修正**: 修正了原本會將所有 `uint` 數值截斷為單一位元組的邏輯錯誤，改為根據暫存器 `Size` 動態分配位元組 (Big-Endian)，解決 16/32-bit 暫存器校驗失敗的問題。
    - **快照模型強化**: 在 `RegisterValueEntry` 中新增 `Size` 屬性，確保快照檔案具備完整的校驗中繼資料。
    - **自動檔名命名規則**: 實作智慧型前綴邏輯，`UserMode` 下自動移除型號字尾（如 `M8322CA` -> `M8322`），`EngineeringMode` 則保留完整標記，並整合 CRC 與時間戳記。
    - **驗證邏輯優化**: 在載入快照後優先使用具備完整中繼資料的 UI 樹模型重新計算基準 CRC，提高校驗準確度。
- [x] **CRC 同步修正與效能最佳化** (2026-01-13):
    - **全域 CRC 演算法修正**: 改採所有非 Backdoor 暫存器的「絕對位址」進行全域排序計算，確保 REG CRC 結果穩定且正確。
    - **大量更新效能最佳化**: 於 `PeripheralModel` 導入 `IsSuppressingCrcUpdate` 抑制機制，在 `ReadAll`、`ApplySnapshot` 與 `ResetVisibleRegisters` 期間暫停重複計算，大幅提升 UI 流暢度。
    - **同步邏輯完善**: 確保在批次操作結束後執行單次全域更新，解決 UI 顯示與底層數值不同步問題。

## 🚧 Current Obstacles / Known Issues (卡點)
* ~~**WPF 資源載入競爭**~~: ✅ 已解決 - 改用內嵌樣式 (Inline Styles) 策略。
* ~~**速度曲線切換卡頓**~~: ✅ 已徹底解決 - 改用預先創建 + Visibility 切換機制。
* **UsbCdcTransport** 目前尚未支援 `SendMixedDataAsync`。

## 📝 Handoff Notes (交接筆記)

### 重要架構決策

* **Speed Curve 切換機制** (2026-01-14 重大變更):
    - **架構**: 已從「DataTrigger 動態創建」改為「預先創建 + Visibility 切換」。
    - **原因**: 動態創建會在每次切換時同步初始化 ScottPlot（2-5 秒阻塞），預先創建僅需一次初始化，後續切換極快（<100ms）。
    - **位置**: `Views/M8322caUserControl.xaml:428-450` 使用 `Grid` + `NumericEqualityToVisibilityConverter`。
    - **權衡**: 首次載入增加 1-2 秒，記憶體增加 4-6 MB，但換來極佳的切換體驗。
    - **注意**: 若未來新增第 5 個速度曲線模式，請在 Grid 中新增對應的預先創建控制項，不要回到動態創建模式。

### 效能優化規範

* **Speed Curve 標籤規範**: 所有速度曲線相關標籤已統一為紫色 `TextBox` 樣式 (`#A080D0`)。若未來新增模式，應直接在子控制項中內嵌 `CurveLabelStyle` 以維持效能與一致性。
* **渲染優化三原則**:
    1. 所有繪圖元件的 `Refresh()` 必須透過 `Dispatcher.BeginInvoke` + `Background` 優先級執行。
    2. `OnDataContextChanged` 中的繪圖調用必須使用 `Dispatcher.BeginInvoke` + `Loaded` 優先級延遲執行。
    3. 使用 `_isInitialized` 和 `_isDrawing` 防護機制避免重複繪圖。

### 技術文件

* **詳細優化歷程**: 參見 `docs/M8322CA_SpeedCurve_UI_Update_Report.md`（三階段優化過程、效能對比、設計權衡）。
* **修改檔案清單**: 共修改 7 個檔案，新增 1 個 Converter，核心變更在 `M8322caUserControl.xaml`。

### WPF-HTML 動態同步架構 (2026-01-16 重大更新)

* **核心機制**: 使用 SignalR (Embedded Kestrel) 實現 WPF \u21d4 HTML 雙向即時同步。
* **關鍵模式**:
    - **Rule #5 - 欄位監控器 (Field Watchers)**: 對於 `RegisterItemViewModel` 類型欄位，必須訂閱 `Field.PropertyChanged` 事件並在 `NumericValue` 變更時觸發廣播。範例實作見 `M8322caViewModel.SetupOutputDriverFieldWatchers()`（Line 893-918）。
    - **Rule #6 - 複合屬性索引映射**: `PwmFrequency` 與 `FloatingPhase` 等複合屬性在 JavaScript 端必須使用 `element.selectedIndex` 而非 `element.value` 進行同步。
* **反向欄位映射**: 前端使用 `reverseFieldMappings` 字典將 WPF 欄位名稱映射至多個 HTML 元素 ID，查找效率從 O(n) 提升至 O(1)。
* **廣播觸發點**:
    - **初始化時**: `DoBinding()` 後呼叫 `SetupOutputDriverFieldWatchers()`。
    - **執行階段**: 所有 `Update*List()` 方法的 `finally` 區塊。
    - **複合屬性**: `On*Changed()` partial methods。
* **效能優化**: 使用 200ms 防抖計時器合併頻繁變更，避免 SignalR 流量爆增。
* **重要文件**:
    - `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` - 完整設計指南與故障排除
    - `docs/M8322_Dynamic_Binding_Analysis.md` - M8322 動態綁定行為分析
    - `docs/OutputDriver_Dynamic_Dropdown_Implementation_2026-01-16.md` - Output Driver 實作總結
* **未來擴展**: 若需為其他晶片系列新增 HTML 介面，請嚴格遵循上述 Rule #5 與 Rule #6，並參考 M8322CA 的完整實作範例。

---
**Instruction for AI:**
When updating this file, please keep the format consistent. Move completed tasks to "Recently Completed". Update the "Current Obstacles" if solved. Add handoff notes for significant architectural changes.