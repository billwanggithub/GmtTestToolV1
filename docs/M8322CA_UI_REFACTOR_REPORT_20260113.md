# M8322CA 速度曲線 UI 重構與問題修復報告

**日期：** 2026-01-13
**狀態：** 已完成

## 1. UI 縮放與自動適應修正 (Auto-Fit Fix)
*   **問題：** 在 `GenericChipFamilyView` 中，M8322ca 的子頁面會出現內部捲軸，導致內容無法隨著視窗大小自動縮放。
*   **解決方案：** 
    *   在所有 M8322ca 子控制項（OutputDriver, SpeedCurve...）中，將內部 `ListBox` 的 `Padding` 設為 0。
    *   明確禁用捲軸：`ScrollViewer.HorizontalScrollBarVisibility="Disabled"` 與 `VerticalScrollBarVisibility="Disabled"`。
*   **結果：** 外層的 `Viewbox` 現在能正確接管縮放，使 UI 完美適應容器空間。

## 2. 物件大小異常修正 (Field Resizing)
*   **問題：** XP1, XP2, XP3, YP1, YP2, YP3 等欄位控制項在 UI 上看起來比其他物件大很多。
*   **根本原因：** `CanvasFieldTemplate` 內部使用了 `<Viewbox Stretch="Fill">` 包裹 `ContentControl`，強制欄位控制項拉伸以填滿 220x40 的容器。
*   **解決方案：** 移除 `CanvasFieldTemplate` 中的 `Viewbox`，讓欄位控制項恢復其自然尺寸。

## 3. 佈局結構優化 (XML & CS Refactor)
*   **動作：** 移除了所有速度曲線 XAML 中的 `<Grid x:Name="MainGrid" ...>` 包裹層。
*   **優化：** 將尺寸 (`Width=1000`, `Height=700`) 與背景色直接移至 `ListBox` (CanvasListBox) 上，減少視覺樹深度。
*   **後端同步：** 更新了 `.xaml.cs` 中的 `ExportLayout()` 方法，將原本引用 `MainGrid` 的邏輯改為引用 `CanvasListBox`，並更新匯出的 XAML 標籤結構。

## 4. 四大模式佈局統一化 (Layout Alignment)
為了確保模式切換時視覺的一致性，統一了以下座標：
*   **圖表 (Plot)**：統一至 `Canvas.Left="250"`, `Canvas.Top="15"`。
*   **左側控制欄 (Y-Axis Group)**：
    *   **高位 (YP2/YP3)**：`Top="25"`。
    *   **中位 (RP2/YP2/RP1)**：`Top="180"`。
    *   **低位 (YP1/RP1)**：`Top="380"`。
*   **底部控制欄 (X-Axis Group)**：
    *   **XP1 Shutdown/Min (開關)**：`Top="482"`。
    *   **XP1 Shutdown mode (%) (數值)**：`Top="525"`。
    *   **XP1 (%)**：`Left="250"`, `Top="482"`。
    *   **XP2 (%)**：`Left="485"`, `Top="482"`。
*   **狀態欄 (Status Box)**：統一移至右下角或下方，CCO 模式寬度調整為 `518.0` 以容納橫向排列。

## 5. 根本原因修復：RPM Limit 列表遺失 (ItemList Logic)
*   **問題：** `RPM Limit` (REG0B[0]) 與 `RPM Limit Latch` (REG01[4]) 在 COP 模式下顯示為 CheckBox 而非 ComboBox。
*   **根本原因 (2026-01-14 確認)：**
    *   M8322CA 的 JSON 定義中，REG0B[0] 欄位**完全缺少** `options` 屬性 (`chips/MXXXX.json` line 1724-1730)。
    *   對比其他晶片（如 M8322BB）在相同位置有正確的 `options: ["Lock", "YP1 Duty"]`。
    *   這導致 `JsonParser` 無法為這個欄位設置 `ItemList`，UI 模板因無選項列表而回退到 CheckBox 顯示。
*   **修復方式 (最終版本)：**
    1.  **源頭修正**：直接在 `chips/MXXXX.json` 中為 REG0B[0] 補齊缺失的 `options` 定義。
    2.  **移除修補代碼**：刪除 `M8322caViewModel.cs` 中的臨時資料注入邏輯（原 line 431-434 和 467-470）。
    3.  **移除特殊案例**：刪除 XAML 中硬編碼的 ComboBox，回歸通用的 `CanvasFieldTemplate`。
*   **結果：** 完全符合 MVVM 架構，系統遵循正確的資料流程 (JSON → JsonParser → FieldModel → RegisterItemViewModel → UI)，不需在 View 或 ViewModel 層使用特殊案例代碼。

## 修改檔案清單
1.  `Views/M8322ca/OutputDriverControl.xaml`
2.  `Views/M8322ca/SpeedCurveCcoControl.xaml` (.xaml & .cs)
3.  `Views/M8322ca/SpeedCurveCooControl.xaml` (.xaml & .cs)
4.  `Views/M8322ca/SpeedCurveCopControl.xaml` (.xaml & .cs)
5.  `Views/M8322ca/SpeedCurveOooControl.xaml` (.xaml & .cs)
6.  `ViewModels/M8322caViewModel.cs` (移除臨時修補代碼)
7.  `chips/MXXXX.json` (2026-01-14 新增：補齊 M8322CA REG0B[0] 的 options 定義)
