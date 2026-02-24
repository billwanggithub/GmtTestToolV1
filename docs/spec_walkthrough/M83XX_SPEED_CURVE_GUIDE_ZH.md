# 速度曲線 — 前端 / GUI 指南（M8322CA & M8314AA）

本文件為速度曲線模組的**前端 UI 開發者指南**，涵蓋 M8322CA 和 M8314AA 兩款晶片的 UI 架構、XAML 佈局規則、Canvas 拖曳系統、下拉選單規格、座標參考與效能優化。

> **後端邏輯**（暫存器、公式、繪圖演算法、RPM 計算）請參閱 [M8322CA_SPEED_CURVE_BACKEND_ZH.md](M8322CA_SPEED_CURVE_BACKEND_ZH.md)

**整合來源：**
- `M8322CA_SPEED_CURVE_DOCUMENTATION.md`
- `M8322CA_SPEED_CURVE_LAYOUT_GUIDE.md`
- `DRAGGABLE_CANVAS_LAYOUT_GUIDE.md`
- `M8322CA_SpeedCurve_UI_Update_Report.md`
- `M8322CA_UI_CONVERSION_SUMMARY.md`
- `M8322CA_UI_REFACTOR_REPORT_20260113.md`
- `SpeedCurve_Performance_Optimization_Summary.md`
- `M8322CA_Speed_Curve_Dynamic_Dropdown Lists.md`（下拉選單規格）
- `M8322_GUI_Speed_Curve_統整.md`（模式比較）
- `GuiTestSetting/M8314_Speed_Curve_WalkThrough.md`（M8314AA 操作說明）

---

## 目錄

1. [概覽](#1-概覽)
2. [晶片比較摘要](#2-晶片比較摘要)
3. [五種模式概覽與比較](#3-五種模式概覽與比較)
4. [UI 架構（可拖曳 Canvas）](#4-ui-架構可拖曳-canvas)
5. [XAML 佈局規則](#5-xaml-佈局規則)
6. [拖曳與縮放互動](#6-拖曳與縮放互動)
7. [下拉選單規格](#7-下拉選單規格)
8. [起轉行為視覺化](#8-起轉行為視覺化)
9. [問題排查與已解決問題](#9-問題排查與已解決問題)
10. [附錄 A：效能優化歷程](#附錄-a效能優化歷程)
11. [附錄 B：統一座標參考](#附錄-b統一座標參考)

---

## 1. 概覽

本文件為**速度曲線**模組的最終前端參考文件，涵蓋 **M8322CA** 和 **M8314AA** 兩款晶片。內容包含使用「可拖曳 Canvas」模式的 UI 實作、下拉選單規格及效能優化。

### 核心目標
1.  **精確 UI 重現**：複製參考設計佈局的速度曲線（COO、CCO、OOO、COP/CCC）。
2.  **執行時彈性**：允許 UI 元素透過拖放進行重新定位。
3.  **複雜邏輯**：處理暫存器之間的複雜依賴關係（例如 OOO 模式將 RP1 重映射為 XP3）。
4.  **即時視覺化**：使用 ScottPlot 5 動態繪製速度曲線。

---

## 2. 晶片比較摘要

M8322CA 和 M8314AA 共用相同的速度曲線架構，但在暫存器位址、位元寬度、公式及其專屬的第四模式上有所不同。

| 面向 | M8322CA | M8314AA |
|:---|:---|:---|
| **模式** | COO(0), CCO(1), OOO(2), COP(3) | COO(0), CCO(1), OOO(2), CCC(3) |
| **模式暫存器** | `Field0500` (0x05[1:0]) | `Field0400` (0x04[1:0]) |
| **專屬模式** | COP（Close-Open-Protection） | CCC（Close-Close-Close） |
| **YP1 位元寬度** | 6 位元（64 項，步進 0.782） | 5 位元（32 項，步進 1.564） |
| **YP2 位元寬度** | 6 位元（64 項） | 5 位元（32 項） |
| **RP2/YP3 項目數** | 64 | 63 |
| **OOO XP1 Shutdown** | 自訂固定列表 `{7.82, 4.695, 1.57, 0}` | 與標準模式相同的動態 XP1 列表 |
| **YP1 標籤重命名** | COO/COP 中為 "Min. Duty(%)" | 始終為 "YP1(%)"（MinDuty 單獨顯示） |
| **標題 RPM 標籤** | 閉環轉速（Close Loop RPM） | 開環轉速（Open Loop RPM） |
| **FG Ratio 欄位** | `Field0B02` (0x0B[7:2]) | `Field0900` (0x09[5:0]) |
| **視圖檔案** | `Views/M8322ca/` | `Views/M8314aa/` |
| **ViewModel** | `M8322caViewModel.cs` | `M8314aaViewModel.cs` |
| **基底類別** | `M8322ViewModelBase` | `M8314ViewModelBase` |
| **父控制項** | `M8322caUserControl.xaml` | `M8314aaUserControl.xaml` |

---

## 3. 五種模式概覽與比較

### M8322CA

速度曲線模式由暫存器 `0x05[1:0]`（`Field0500`）控制：

| 模式值 | 名稱 | 全稱 | 曲線特徵 | 繪圖線型 |
|:---:|:---:|:---|:---|:---:|
| 0 | **COO** | Close-Open-Open | 3 點曲線（XP1, XP2），RP1 為 Min Duty | 實線 |
| 1 | **CCO** | Close-Close-Open | 含 RP2 中間轉換點，XP2 處垂直跳變 | 實線 |
| 2 | **OOO** | Open-Open-Open | 4 點曲線，RP1→XP3 / RP2→YP3 重新映射 | **虛線** |
| 3 | **COP** | Close-Open-Protection | 同 COO 架構 + 橘色 RPM Limit 線 (Protect Level) | 實線+虛線+橘線 |

### M8314AA

速度曲線模式由暫存器 `0x04[1:0]`（`Field0400`）控制：

| 模式值 | 名稱 | 全稱 | 曲線特徵 | 繪圖線型 |
|:---:|:---:|:---|:---|:---:|
| 0 | **COO** | Close-Open-Open | 3 點曲線（XP1, XP2），RP1 為起始閉環值 | 實線+虛線 |
| 1 | **CCO** | Close-Close-Open | 含 RP2 中間轉換點，XP2 處垂直跳變 | 實線+虛線 |
| 2 | **OOO** | Open-Open-Open | 4 點曲線，RP1→XP3 / RP2→YP3 重新映射 | **虛線** |
| 3 | **CCC** | Close-Close-Close | 全閉環階梯函數，SD Duty 固定 6.3% | **實線** |

### 模式差異快速比較

| 特性 | COO | CCO | OOO | COP (M8322CA) | CCC (M8314AA) |
|:---|:---:|:---:|:---:|:---:|:---:|
| 曲線控制點數 | 2 (XP1, XP2) | 2 (XP1, XP2) | 3 (XP1, XP2, XP3) | 2 (XP1, XP2) | 2 (XP1, XP2) |
| RP1 用途 | Min Duty | 起始 Level | → XP3（重映射） | Min Duty | 第 1 閉環速度 |
| RP2 用途 | RPM 計算 | 中間 Level | → YP3（重映射） | RPM Limit 線 | 第 2 閉環速度 |
| YP1 標籤 (M8322CA) | Min. Duty(%) | YP1(%) | YP1(%) | Min. Duty(%) | — |
| YP1 標籤 (M8314AA) | YP1(%) | YP1(%) | YP1(%) | — | — |
| 右側 Y 軸（RPM） | 有 | 有 | 無 | 有 | 無 |
| XP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 | 標準 |
| YP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 | — (YP2→RP3) |
| XP1 Shutdown 列表 (M8322CA) | 標準 | 標準 | **自訂遞減** | 標準 | — |
| XP1 Shutdown 列表 (M8314AA) | 標準 | 標準 | 標準 | — | — |
| 適用晶片 | 兩者 | 兩者 | 兩者 | 僅 M8322CA | 僅 M8314AA |

### FG Ratio 行為（各模式 × 各場景）

> **詳細公式與 RP 計算基準**：參見 [後端指南 § 5.8](M8322CA_SPEED_CURVE_BACKEND.md#58-online-即時轉速公式硬體讀取)
> **完整 FG Ratio 對照表**：參見 [M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md)

各模式在不同場景下寫入 FG Ratio 暫存器的來源：

| | COO | CCO | COP | CCC | OOO |
|--|-----|-----|-----|-----|-----|
| **Online Ratio 來源** | 由 `0x89[6]` 決定 | 由 `0x89[6]` 決定 | 固定寫入**閉環** | 固定寫入**閉環** | 固定寫入**開環** |
| **`0x89[6]=0` 時** | 寫入開環轉速 | 寫入開環轉速 | — | — | — |
| **`0x89[6]=1` 時** | 寫入閉環轉速 | 寫入閉環轉速 | — | — | — |
| **Offline / PGM FG Ratio** | 閉環轉速 | 閉環轉速 | 閉環轉速 | 閉環轉速 | **開環轉速** |
| **RP1 計算基準** | 閉環轉速 × RP1% | 閉環轉速 × RP1% | 閉環轉速 × RP1% | 閉環轉速 × RP1% | — |
| **RP2 計算基準** | — | 閉環轉速 × RP2% | 閉環轉速 × RP2% | 閉環轉速 × RP2% | — |

> [!NOTE]
> - RP1 / RP2 計算不論 `0x89[6]` 為何，**一律以閉環轉速乘上百分比**。
> - **Offline / PGM 規則**：COO、CCO、COP、CCC 寫入**閉環轉速**設定值；OOO 寫入**開環轉速**設定值。
> - Save File 時亦遵循上述 Offline / PGM 規則。

### 共用邏輯
*   **繪圖**：所有曲線理論上從 `(0,0)` 開始。
*   **座標軸**：
    *   **X 軸**：輸入 Duty Cycle (%)。
    *   **Y 軸（左）**：輸出 Duty Cycle (%)。
    *   **Y 軸（右）**：輸出 RPM (%) — 僅 COO/CCO/COP 啟用（OOO 和 CCC 不啟用）。

### 模式細節（UI 觀點）

#### A. COO（Close-Open-Open）
*   **曲線結構**：
    *   **閉環（綠色實線）**：Shutdown → `(0,0) → (xp1ModeVal,0) → (xp1ModeVal,RP1) → (XP1,RP1)` | Minimum → `(0,RP1) → (XP1,RP1)`
    *   **開環（綠色虛線）**：`(XP1,YP1) → (XP2,YP2) → (100,100)`
*   **Min. Duty(%)**（M8322CA）：計算方式為 `YP1(%) * 0.5`，顯示為唯讀 TextBox（非 ComboBox）。YP1(%) 使用 `CanvasFieldTemplate` 單獨顯示。
*   **M8314AA**：YP1 始終標籤為 "YP1(%)"（不會重命名為 "Min. Duty(%)"）。MinDuty 顯示為獨立的唯讀欄位。
*   **參考線**：DeepSkyBlue 虛線（LineWidth=1.5），用於 XP1/YP1、XP2/YP2、100/100（從 Y 軸到點的水平線，從 X 軸到點的垂直線）。RP1 水平參考線橫跨整個圖表寬度（0→100），連接左右 Y 軸。
*   **XP1 Shutdown mode(%)**：在 Minimum 模式下停用（灰顯）（M8322CA: `Field0604 == 1`，M8314AA: `Field0406 == 1`）。控制項保持可見但不可互動。
*   **底部列佈局**：XP1 Shutdown/Min → XP1 Shutdown mode(%) → XP1(%) → XP2(%) 水平排列。

#### B. CCO（Close-Close-Open）
*   **曲線**：`起始 -> (XP1, RP1) -> (XP2, RP2) -> 跳變 -> (XP2, YP2) -> (100, 100)`
*   **關鍵差異**：XP2 處的垂直跳變（RP2 → YP2），代表從閉環到開環的轉換。
*   **使用的暫存器**：新增 `RP2` 用於中間閉環控制。
*   **底部列水平佈局與 COO 相同。XP1 Shutdown mode(%) 在 Min 模式下停用。**

#### C. COP（Close-Open-Protection）— 僅 M8322CA
*   **曲線結構**：
    *   **閉環（綠色實線）**：Shutdown → `(0,0) → (xp1ModeVal,0) → (xp1ModeVal,RP1) → (XP1,RP1)` | Minimum → `(0,RP1) → (XP1,RP1)` — 與 COO 相同
    *   **開環（綠色虛線）**：`(XP1,YP1) → (XP2,YP2) → (100,100)` — 與 COO 相同
*   **RPM Limit**：橘色 Scatter 線，Y = RP2，橫跨全寬 `{0,100}/{rp2,rp2}`（從 `Plot.Add.HorizontalLine` 改為 Scatter 以保持一致性）。
*   **Min. Duty(%)**：計算方式為 `YP1(%) * 0.5`，顯示為唯讀 TextBox（非 ComboBox）。YP1(%) 使用 `CanvasFieldTemplate` 單獨顯示 — 與 COO 相同模式。
*   **參考線**：DeepSkyBlue 虛線（LineWidth=1.5），用於 XP1/YP1、XP2/YP2、100/100（水平+垂直到座標軸）。RP1 水平參考線橫跨整個圖表寬度（0→100） — 與 COO 相同。
*   **狀態欄**：具有命名面板（`RunStopPointPanel`、`Open2ClosePointPanel`），透過 code-behind 切換可見性 — 與 COO 相同邏輯。
*   **XP1 Shutdown mode(%)**：在 Minimum 模式下停用（灰顯）（`Field0604 == 1`）。
*   **底部列佈局**：XP1 Shutdown/Min → XP1 Shutdown mode(%) → XP1(%) → XP2(%) 水平排列 — 與 COO/CCO 相同。

#### D. CCC（Close-Close-Close）— 僅 M8314AA
*   **曲線結構**：全閉環階梯函數。無 Close→Open 轉換。馬達始終處於閉環狀態。
    *   `(0,0) → (6.3,0) → (6.3,RP1) → (XP1,RP1) → (XP1,RP2) → (XP2,RP2) → (XP2,RP3) → (100,RP3)`
*   **SD Duty**：固定為 6.3%（硬編碼第一個點）。非使用者可調整的參數。
*   **Y 軸標籤**："RP(%)"（非 "YP(%)"）— 反映所有段都是閉環。
*   **Field0600 重命名**：在 CCC 模式下顯示為 "RP3(%)"（標準模式顯示 "YP2(%)"）。
*   **無右側 Y 軸**（無 RPM 顯示 — 不存在開環段）。
*   **參考線**：DeepSkyBlue 虛線，用於 XP1/XP2 垂直線 + RP1/RP2/RP3 水平線（全寬 0→100）。
*   **驗證**：XP2 ≥ XP1，RP3 ≥ RP2 ≥ RP1。違反時顯示橘色警告橫幅（`CccSpeedCurveWarning`）。
*   **無 XP1 Shutdown/Min 控制項** — 起始段始終為固定的 SD Duty 階梯。

#### 實線覆蓋層（COO、CCO、COP）

所有閉環模式在參考線**之後**繪製綠色實線覆蓋段，以防止 DeepSkyBlue 虛線參考線在視覺上遮蓋主曲線。共用覆蓋段：

1. **垂直跳變**：`(xp1ModeVal, 0)` → `(xp1ModeVal, rp1)` — 僅在非 Min 模式下繪製
2. **水平段**：`(xp1ModeVal, rp1)` → `(xp1, rp1)` — 僅在非 Min 模式下繪製
3. **開環↔閉環轉換垂直線**：`(xp1, rp1)` → `(xp1, yp1)` — 當 `|rp1 - yp1| > 0.01` 時繪製

CCO 額外繪製：
4. **對角線覆蓋**：`(xp1, rp1)` → `(xp2, rp2)`
5. **xp2 處的轉換**：`(xp2, rp2)` → `(xp2, yp2)` — 當 `|rp2 - yp2| > 0.01` 時繪製

> 參見[後端指南 § 4.6](M8322CA_SPEED_CURVE_BACKEND.md#46-實線覆蓋技術)瞭解完整實作細節。

#### E. OOO（Open-Open-Open）
*   **曲線**：`起始 -> (XP1, YP1) -> (XP2, YP2) -> (XP3, YP3) -> (100, 100)`
*   **暫存器重映射**：RP1 → XP3，RP2 → YP3
*   **XP1 Shutdown 列表**：
    *   **M8322CA**：使用自訂遞減列表 `{7.82, 4.695, 1.57, 0}`。
    *   **M8314AA**：使用與標準模式相同的動態 XP1 列表（無特殊 OOO 列表）。
*   **參考線**：DeepSkyBlue 虛線，從每個控制點（XP1-3/YP1-3 及端點 100/100）到兩個座標軸。
*   **狀態欄**：僅顯示起轉點(%)和停轉點(%)。Close loop → Open(%) 和 Open loop → Close(%) 永久隱藏（OOO 為純開環，無 Close/Open 轉換）。
*   **XP1 Shutdown mode(%)**：在 Minimum 模式下停用（灰顯）。
*   **順序驗證警告**：當 XP/YP 值違反所要求的排序：**XP3 > XP2 > XP1** 及 **YP3 > YP2 > YP1** 時，在右下角顯示橘色警告橫幅（`OooWarning_Container`，Canvas.Left=540，Canvas.Top=534.8，400×80）。警告顯示具體的違規值（例如 "XP2(28.1) ≤ XP1(31.3)"），由 `OooSpeedCurveWarning` ViewModel 屬性驅動。使用 `NotNullToVisibilityConverter` 進行自動顯示/隱藏。警告文字透過 `SpeedCurve_OooOrderRule` 資源鍵進行多語系支援。適用於 M8322CA 和 M8314AA 的 OOO 控制項。

---

## 4. UI 架構（可拖曳 Canvas）

### 4.1 M8322CA 父容器
*   **檔案**：`Views/M8322caUserControl.xaml`
*   **角色**：協調器。根據 `Field0500`（速度曲線模式）切換內容。
*   **標題列**：包含跨視圖保持的全域設定，包裹在 `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">` 中以實現響應式縮放：
    *   **Speed Curve Mode**（`Field0500`）
    *   **SO Type**（`Field0400`）
    *   **閉環轉速**（Close Loop RPM，`M8322RpmSettingCloseLoop`）
    *   **FG Ratio**（`Field0B02`）— 僅在 BackDoor/Engineering Mode 下可見
    *   **Cursor** — 切換 + 狀態文字

### 4.2 M8314AA 父容器
*   **檔案**：`Views/M8314aaUserControl.xaml`
*   **角色**：協調器。根據 `Field0400`（速度曲線模式）切換內容。
*   **標題列**：包含全域設定，包裹在 `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">` 中：
    *   **Speed Curve Mode**（`Field0400`）
    *   **SO Type**（`Field0300`）
    *   **開環轉速**（Open Loop RPM，`RpmSettingOpenLoop`）
    *   **FG Ratio**（`Field0900`）— 僅在 BackDoor/Engineering Mode 下可見
*   **注意**：M8314AA 標題列顯示**開環轉速**；M8322CA 顯示**閉環轉速**。

### 4.3 速度曲線視圖

#### M8322CA — `Views/M8322ca/`

| 視圖 | 模式 | 說明 |
| :--- | :--- | :--- |
| `SpeedCurveCooControl.xaml` | **COO**（Close-Open-Open） | 標準 3 點曲線。已移除 RP2 控制項。 |
| `SpeedCurveCcoControl.xaml` | **CCO**（Close-Close-Open） | 新增 `RP2` 設定用於 Close-Close 轉換。 |
| `SpeedCurveCopControl.xaml` | **COP**（Close-Open-Protection） | 新增 `RPM Limit` 線及設定。 |
| `SpeedCurveOooControl.xaml` | **OOO**（Open-Open-Open） | 使用獨特的 `XP3`/`YP3` 邏輯。包含特定的 `XP1 Shutdown/Min` 切換。 |

#### M8314AA — `Views/M8314aa/`

| 視圖 | 模式 | 說明 |
| :--- | :--- | :--- |
| `SpeedCurveCooControl.xaml` | **COO**（Close-Open-Open） | 使用 M8314AA 公式的標準 3 點曲線。 |
| `SpeedCurveCcoControl.xaml` | **CCO**（Close-Close-Open） | 新增 `RP2` 用於 Close-Close 轉換。 |
| `SpeedCurveOooControl.xaml` | **OOO**（Open-Open-Open） | 使用 M8314AA 公式的 `XP3`/`YP3`。 |
| `SpeedCurveCccControl.xaml` | **CCC**（Close-Close-Close） | M8314AA 專屬。全閉環階梯函數。 |

### 4.4 互動邏輯（可拖曳 vs 可點擊）
*   **容器**：`ListBox`，`ItemsPanel` 設定為 `Canvas`。
*   **拖曳**：在 `IsUserMode == false` 時於 code-behind 中啟用。
*   **衝突解決**：輔助方法 `IsInteractive(source)` 在點擊 `ComboBox`、`TextBox`、`Button` 或 `CheckBox` 等互動控制項時防止啟動拖曳。

### 4.5 Canvas 佈局模式

可拖曳 Canvas 結合了 `ListBox` 狀態管理（選取、樣式）與 `Canvas` 絕對定位。

#### 核心架構

*   **視圖（XAML）**：使用 `ListBox`，`ItemsPanel` 替換為 `Canvas`。項目以 `ListBoxItem` 靜態定義，使用硬編碼的 `Canvas.Left`、`Canvas.Top`、`Width`、`Height`。
*   **互動**：code-behind 處理滑鼠拖曳事件，直接操作 `Canvas` 附加屬性。

```xml
<ListBox x:Name="CanvasListBox"
         PreviewMouseLeftButtonDown="ListBox_PreviewMouseLeftButtonDown"
         PreviewMouseMove="ListBox_PreviewMouseMove">
    <ListBox.ItemsPanel>
        <ItemsPanelTemplate>
            <Canvas Background="White" />
        </ItemsPanelTemplate>
    </ListBox.ItemsPanel>

    <ListBox.ItemContainerStyle>
        <Style TargetType="ListBoxItem">
            <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
            <Setter Property="VerticalContentAlignment" Value="Stretch"/>
            <!-- ... ControlTemplate with OuterBorder ... -->
        </Style>
    </ListBox.ItemContainerStyle>

    <!-- 硬編碼靜態項目 -->
    <ListBoxItem Canvas.Left="10" Canvas.Top="10" Width="200" Height="40"
                 Content="{Binding MyField}"
                 ContentTemplate="{StaticResource FieldTemplate}"/>
</ListBox>
```

#### 靜態 vs 動態模式

| 特性 | 靜態模式（Static — 目前採用的） | 動態模式（Dynamic） |
| :--- | :--- | :--- |
| **定義位置** | XAML（`ListBoxItem`） | ViewModel（`ObservableCollection`） |
| **適用場景** | 介面面板固定，只需精確調整位置 | 項目數量不固定（例如從資料庫讀取） |
| **維護性** | 直觀，直接在 XAML 看到 UI 結構 | 邏輯複雜，但擴充性高 |
| **拖曳實作** | 使用 `Canvas.SetLeft` | 綁定 ViewModel 的 `X/Y` 屬性 |

#### 開發工作流程

1.  **初步估算**：在 XAML 中填入大概的 `Canvas.Left/Top` 與 `Width/Height`。
2.  **執行時調整**：啟動應用程式，利用拖曳功能直接在畫面上拖放到理想位置。
3.  **獲取座標**：在 `MouseUp` 事件中 `Debug.WriteLine` 輸出 `Canvas.GetLeft/Top` 數值。
4.  **回寫 XAML**：將座標數值填回 XAML 檔案，完成定版。

#### 常見問答

**問：為什麼圖表（Plot）是隱形的或只看到標題？**
答：通常是 `ListBoxItem` 的內容對齊預設為 `Left/Top`。需確保 `ItemContainerStyle` 中包含 `HorizontalContentAlignment="Stretch"` 與 `VerticalContentAlignment="Stretch"`。

**問：拖曳後重啟程式，位置會還原嗎？**
答：是的。拖曳僅供執行時調整以找尋最佳座標。調整後需手動將座標寫回 XAML。

---

## 5. XAML 佈局規則

### 5.1 高度與尺寸規範
*   **統一高度**：所有暫存器欄位物件（Field）與自定義顯示物件的容器初始高度均為 **40px**。
*   **例外項目**：
    *   **繪圖區（WpfPlot）**：尺寸由 XAML 獨立定義（通常為 680x450）。
    *   **狀態彙整區（Status Box）**：高度設定為 **80px**（雙行佈局）。
*   **參考寬度**：側邊欄位通常設定為 **220px**。
*   所有內部的 `TextBlock` 與 `TextBox` 必須設定 **`VerticalAlignment="Center"`**。

### 5.2 CanvasFieldTemplate（欄位物件範本）

為讓暫存器欄位在縮放時保持比例且高度一致，範本中須明確設定 `Width` 與 `Height`：

```xml
<DataTemplate x:Key="CanvasFieldTemplate">
    <Viewbox Stretch="Fill">
        <ContentControl
            Width="220"
            Height="40"
            Content="{Binding}"
            ContentTemplate="{StaticResource SimpleFieldNodeTemplate}" />
    </Viewbox>
</DataTemplate>
```

> **為什麼要設 Width/Height？** `SimpleFieldNodeTemplate` 內含長度不一的文字，若不固定寬高，`Viewbox` 會根據文字長度產生不同的縮放比例，導致視覺上的高度不一。

### 5.3 RegisterTextBoxStyle

所有文字框應套用 **`RegisterTextBoxStyle`** 以消除 Padding 導致的微小高度偏差。

### 5.4 實作模式

**直接欄位綁定**：
```xml
<ListBoxItem x:Name="YP2_Container"
             Canvas.Left="10" Canvas.Top="25" Width="220" Height="40"
             Content="{Binding Field0800}"
             ContentTemplate="{StaticResource CanvasFieldTemplate}"/>
```

**複合控制項（如 RPM 顯示）**：
```xml
<ListBoxItem x:Name="RP2_Rpm_Container" Canvas.Left="10" Canvas.Top="220" Width="220" Height="40">
    <Viewbox Stretch="Fill">
        <DockPanel Width="220" Height="40">
            <TextBlock Text="RP2" VerticalAlignment="Center" ... />
            <TextBox Style="{StaticResource RegisterTextBoxStyle}"
                     VerticalAlignment="Center" ... />
        </DockPanel>
    </Viewbox>
</ListBoxItem>
```

**狀態彙整區（Status Box）**：
```xml
<ListBoxItem x:Name="border_Container" Canvas.Left="10" Canvas.Top="550" Width="520" Height="80">
    <Viewbox Stretch="Fill">
        <StackPanel Orientation="Horizontal" Width="520" Height="80">
            <!-- 雙行佈局內容 -->
        </StackPanel>
    </Viewbox>
</ListBoxItem>
```

**圖形示意物件（Image Scaling）**：
```xml
<ListBoxItem x:Name="L_Floating_Img" Canvas.Left="20" Canvas.Top="60" Width="420" Height="180">
    <Viewbox Stretch="Fill">
        <Image Source="..." Width="420" Height="180" Stretch="Uniform"/>
    </Viewbox>
</ListBoxItem>
```

---

## 6. 拖曳與縮放互動

### 6.1 編輯模式
當 ViewModel 的 `IsEditMode` 為 True 時，`DraggableItemStyle` 觸發：
1.  顯示 **Orange 框線**與**背景色**。
2.  顯示右下角的 **ResizeThumb**。
3.  允許在畫布上拖拽 `ListBoxItem` 調整 `Canvas.Left/Top`。

### 6.2 拖曳邏輯（Code-Behind）

```csharp
private void ListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
{
    DependencyObject source = (DependencyObject)e.OriginalSource;
    if (IsInteractiveControl(source)) return;

    ListBoxItem? item = FindVisualParent<ListBoxItem>(source);
    if (item != null)
    {
        _dragStartPoint = e.GetPosition(CanvasListBox);
        _initialX = Canvas.GetLeft(item);
        _initialY = Canvas.GetTop(item);
        if (double.IsNaN(_initialX)) _initialX = 0;
        if (double.IsNaN(_initialY)) _initialY = 0;
        _isDragging = true;
    }
}

private void ListBox_PreviewMouseMove(object sender, MouseEventArgs e)
{
    if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
    {
        ListBoxItem? item = FindVisualParent<ListBoxItem>((DependencyObject)e.OriginalSource);
        if (item != null)
        {
            Point currentPoint = e.GetPosition(CanvasListBox);
            Canvas.SetLeft(item, _initialX + (currentPoint.X - _dragStartPoint.X));
            Canvas.SetTop(item, _initialY + (currentPoint.Y - _dragStartPoint.Y));
        }
    }
}
```

### 6.3 縮放補償

由於物件包裹在 `Viewbox Stretch="Fill"` 中，縮放時必須修正位移量：

```csharp
private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
{
    var (scaleX, scaleY) = GetScaleFactors();
    double deltaX = e.HorizontalChange / scaleX;
    double deltaY = e.VerticalChange / scaleY;
    item.Width += deltaX;
    item.Height += deltaY;
}

private (double ScaleX, double ScaleY) GetScaleFactors()
{
    if (MainViewbox.Child is FrameworkElement content)
    {
        double scaleX = MainViewbox.ActualWidth / content.ActualWidth;
        double scaleY = MainViewbox.ActualHeight / content.ActualHeight;
        return (scaleX, scaleY);
    }
    return (1.0, 1.0);
}
```

### 6.4 佈局匯出

視圖應實作 `ExportLayout()` 方法，遍歷 `CanvasListBox.Items`，讀取每個項目的 `Canvas.Left`、`Canvas.Top`、`Width`、`Height`，產生對應的 XAML 標籤字串供開發者貼回 XAML 檔案。

---

## 7. 下拉選單規格

所有速度曲線下拉選單共用相同的資料流程模式：

```
暫存器位元
    │
    ▼
FieldModel（透過 RegisterItemViewModel）
    │
    ▼
ItemList / ComboBoxList（動態計算的選項）
    │
    ▼
ComboBox（SelectedIndex = 暫存器值）
```

### 7.1 共用模式

#### FieldModel 結構

每個下拉選單透過 `RegisterItemViewModel` 屬性（例如 `Field0502`）存取，包含 `FieldModel`（`Field0502.Field`），具有：
- `Name` — 顯示標籤（例如 "XP1(%)"）
- `NumericValue` — 當前選取的暫存器值
- `ItemList` — ComboBox 中顯示的下拉項目（簡單下拉選單用）
- `ComboBoxList` — `ComboBoxDataModel` 列表（FG Ratio / RPM 下拉選單用）
- `FormattedValue` — 當前索引的顯示值

#### 值保留模式

重建 `ItemList` 後，呼叫 `Field.Refresh()` 強制 WPF 綁定更新：

```csharp
field.ItemList = newList;
field.Refresh();   // 觸發所有顯示屬性的 PropertyChanged
```

### 7.2 速度曲線下拉選單

以下所有下拉選單在 `UpdateSpeedCurveLists()` 內一起重建，該方法受 `_isUpdatingSpeedCurveLists` 重入旗標保護以防止遞迴。

#### Xp1Var — XP1(%)

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0502` | `Field0303` |
| 暫存器 | REG 0x05, bits [7:2] | REG 0x03, bits [7:3] |
| 位元寬度 | 6 位元 | 5 位元 |
| 項目數 | 32 | 32 |

```csharp
// 兩款晶片：32 項，相同公式
Field.ItemList = Enumerable.Range(0, 32)
    .Select(i => (object?)FormattableString.Invariant($"{i * 1.564:F3}"))
    .ToList();
```

**範例（32 項）：** `0.000, 1.564, 3.128, 4.692, ... , 48.484`

#### Xp2Var — XP2(%)

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0600` | `Field0402` |
| 暫存器 | REG 0x06, bits [3:0] | REG 0x04, bits [5:2] |
| 位元寬度 | 4 位元（16 個選項） | 4 位元（16 個選項） |
| ItemList 類型 | 動態，模式相關 | 動態，模式相關 |

```csharp
if (isOOO)
    ItemList[i] = format(75 - (15 - i) * 3.128, 3 decimals)   // Base 75
else
    ItemList[i] = format(i * 3.128 + 53.08, 3 decimals)       // Base 53.08
```

**範例（預設，16 項）：** `53.080, 56.208, 59.336, ... , 100.000`
**範例（OOO，16 項）：** `28.080, 31.208, 34.336, ... , 75.000`

#### Yp1Var — YP1(%)

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0700` | `Field0500` |
| 暫存器 | REG 0x07, bits [5:0] | REG 0x05, bits [4:0] |
| 位元寬度 | 6 位元（64 個選項） | **5 位元（32 個選項）** |
| 步進 | **0.782** | **1.564** |

```csharp
// M8322CA：64 項
ItemList[i] = format(i * 0.782, 3 decimals)

// M8314AA：32 項
ItemList[i] = format(i * 1.564, 3 decimals)
```

**範例（M8322CA，64 項）：** `0.000, 0.782, 1.564, 2.346, ... , 49.266`
**範例（M8314AA，32 項）：** `0.000, 1.564, 3.128, 4.692, ... , 48.484`

#### Yp2Var — YP2(%) / RP3(%)

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0800` | `Field0600` |
| 暫存器 | REG 0x08, bits [5:0] | REG 0x06, bits [4:0] |
| 位元寬度 | 6 位元（64 個選項） | **5 位元（32 個選項）** |
| 步進 | **0.782** | **1.564** |
| 偏移量 | **50.734** | **51.516** |

```csharp
// M8322CA（標準）：
ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)        // 64 項
// M8322CA（OOO）：
ItemList[i] = format(75 - (63 - i) * 0.782, 3 decimals)     // 從 75 遞減

// M8314AA（標準）：
ItemList[i] = format(i * 1.564 + 51.516, 3 decimals)        // 32 項
// M8314AA（OOO）：
ItemList[i] = format(75 - (31 - i) * 1.564, 3 decimals)     // 從 75 遞減
// M8314AA（CCC）：公式與標準相同，但欄位重命名為 "RP3(%)"
```

**範例（M8322CA 預設，64 項）：** `50.734, 51.516, 52.298, ... , 100.000`
**範例（M8314AA 預設，32 項）：** `51.516, 53.080, 54.644, ... , 100.000`

#### Rp1Var — RP1(%) / XP3(%)

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0900` | `Field0700` |
| 暫存器 | REG 0x09, bits [5:0] | REG 0x07, bits [5:0] |
| 位元寬度 | 6 位元（64 個選項） | 6 位元（64 個選項） |
| 名稱變更 | "RP1(%)" 或 "XP3(%)" | "RP1(%)" 或 "XP3(%)" |

```csharp
if (isOOO)
    Field.Name = "XP3(%)";
    ItemList[i] = format(100 - (63 - i) * 0.782, 3 decimals)
else
    Field.Name = "RP1(%)";
    ItemList[i] = format(i * 0.782, 3 decimals)
```

**範例（預設，64 項）：** `0.000, 0.782, 1.564, ... , 49.266`
**範例（OOO，64 項）：** `50.734, 51.516, 52.298, ... , 100.000`

#### Rp2Var — RP2(%) / YP3(%)

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0A00` | `Field0800` |
| 暫存器 | REG 0x0A, bits [5:0] | REG 0x08, bits [5:0] |
| 位元寬度 | 6 位元（64 個選項） | 6 位元（**63 個選項**） |
| 名稱變更 | "RP2(%)" 或 "YP3(%)" | "RP2(%)" 或 "YP3(%)" |

```csharp
// 兩款晶片：相同公式
ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)

// 名稱變更
if (isOOO) Field.Name = "YP3(%)";
else        Field.Name = "RP2(%)";
```

> **M8314AA**：RP2 使用 63 項（0-62）而非 64 項（0-63）。

**範例（M8322CA，64 項）：** `50.734, 51.516, 52.298, ... , 100.000`
**範例（M8314AA，63 項）：** `50.734, 51.516, 52.298, ... , 99.218`

#### Xp1ModeVar — XP1 Shutdown Mode(%)

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0806` | `Field0806` |
| 暫存器 | REG 0x08, bits [7:6] | REG 0x08, bits [7:6] |
| 位元寬度 | 2 位元（4 個選項） | 2 位元（4 個選項） |

**標準模式（COO/CCO/COP/CCC）：**

```csharp
double xp1Val = XP1_Field.NumericValue * 1.564;
Field0806.Field.ItemList = new List<object?>
{
    $"{xp1Val:F3}",                                        // 選項 0：XP1 原始值
    $"{Math.Max(0, Math.Round(xp1Val - 3.125, 3)):F3}",   // 選項 1：XP1 - 3.125
    $"{Math.Max(0, Math.Round(xp1Val - 6.25, 3)):F3}",    // 選項 2：XP1 - 6.25
    $"{Math.Max(0, Math.Round(xp1Val - 9.375, 3)):F3}",   // 選項 3：XP1 - 9.375
};
```

每個選項從當前 XP1 值減去逐漸增大的偏移量：**0、3.125、6.25、9.375**。值的下限為 0。

**OOO 模式 — 僅 M8322CA** 使用固定的自訂遞減列表：

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 7.82 |
| 1 | 4.695 |
| 2 | 1.57 |
| 3 | 0 |

> **M8314AA**：OOO 模式使用與標準模式**相同的動態 XP1 列表**（無特殊固定列表）。

### 7.3 RPM 設定下拉選單

> **FG Ratio 完整參考**（SO Type 對照表、Online 轉速公式、各模式 Ratio 來源、Save File 規則）：參見 [M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md)

RPM 下拉選單使用 `List<ComboBoxDataModel>` 搭配 `SelectedValue`/`SelectedValuePath` 綁定，而非 `ItemList`。

#### FG Ratio

| 屬性 | M8322CA | M8314AA |
|---|---|---|
| ViewModel 欄位 | `Field0B02` | `Field0900` |
| 暫存器 | REG 0x0B, bits [7:2] | REG 0x09, bits [5:0] |
| 位元寬度 | 6 位元（64 筆） | 6 位元（64 筆） |

兩款晶片始終使用 `soValue = 4`（固定值）。

```csharp
decimal soValue = 4;
var rawTable = new List<ComboBoxDataModel>();
for (uint i = 0; i < 64; i++)
{
    if (i == 0x00 || i == 0x20)
        rawTable.Add(new ComboBoxDataModel(i, null));              // null 項目（已過濾）
    else if (i < 0x20)
        rawTable.Add(new ComboBoxDataModel(i,
            Math.Round(30690m * i * 4 / 31m / soValue, 1)));       // 遞增公式
    else
        rawTable.Add(new ComboBoxDataModel(i,
            Math.Round(30690m * 4 / (i - 0x20) / soValue, 1)));   // 反比公式
}

var sortedTable = rawTable
    .Where(x => x.Value != null)
    .OrderBy(x => Convert.ToDecimal(x.Value))
    .ToList();
```

重點：
- 暫存器值 `0x00` 和 `0x20` 產生 null 項目並被排除
- 對於 `i < 0x20`：RPM 線性增長（遞增）
- 對於 `i >= 0x20`（排除 `0x20`）：RPM 成反比
- 最終列表有 **62 筆**（64 - 2 個 null），依 RPM 值遞增排序

#### 閉環轉速（Close Loop RPM）— M8322CA

| 屬性 | 詳情 |
|---|---|
| ViewModel 屬性 | `RpmSettingCloseLoop` |
| 選取屬性 | `RpmSettingCloseLoopSelectedIndex`（類型：`uint?`，定義於 `M8322ViewModelBase`） |
| 資料來源 | `sortedTable`（來自 `UpdateFgRatioList()`） |
| 可見性 | OOO 模式（索引 2）時隱藏 |

#### 開環轉速（Open Loop RPM）— M8314AA

| 屬性 | 詳情 |
|---|---|
| ViewModel 屬性 | `RpmSettingOpenLoop` |
| 選取屬性 | `RpmSettingOpenLoopSelectedIndex`（類型：`uint?`） |
| 資料來源 | `sortedTable`（來自 `UpdateFgRatioList()`） |

FG Ratio 暫存器寫回：當使用者選擇 RPM 值時，選中項目的索引會寫入 FG Ratio 暫存器。

#### 依模式自動分配 RPM 設定

當速度曲線模式變更時，`AutoAssignRpmSelections(mode)` 驗證並自動分配選取值。兩個下拉選單在未選取時（`null` 或 `0`）**始終**預設為最大 RPM（排序列表的最後一項），不論模式為何。

| 模式 | M8322CA | M8314AA |
|:---|:---|:---|
| COO | CloseLoop 預設為最大值；OpenLoop 同步為 CloseLoop 的值 | CloseLoop 預設為最大值；OpenLoop 同步為 CloseLoop 的值 |
| CCO | 兩者預設為最大值（獨立） | 兩者預設為最大值（獨立） |
| COP | CloseLoop 預設為最大值；OpenLoop 同步為 CloseLoop 的值 | — |
| CCC | — | CloseLoop 預設為最大值；OpenLoop 同步為 CloseLoop 的值 |
| OOO | 兩者預設為最大值（獨立） | 兩者預設為最大值（獨立） |

### 7.4 更新觸發器

#### M8322CA — 由 `M8322caViewModel` 中的 `OnFieldPropertyChanged()` 管理：

| 觸發欄位 | 動作 | 防護旗標 |
|---|---|---|
| `Field0500`（模式）或 `Field0502`（XP1） | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0900`（RP1）或 `Field0A00`（RP2）或 `Field0B02`（FG Ratio） | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0502`/`Field0600`/`Field0700`/`Field0800`/`Field0900`/`Field0A00`/`Field0604`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0400`（SO Type，REG 0x04） | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

#### M8314AA — 由 `M8314aaViewModel` 中的 `OnSpeedCurveFieldPropertyChanged()` 管理：

| 觸發欄位 | 動作 | 防護旗標 |
|---|---|---|
| `Field0400`（模式）或 `Field0303`（XP1） | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0700`（RP1）或 `Field0800`（RP2）或 `Field0900`（FG Ratio） | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0303`/`Field0402`/`Field0500`/`Field0600`/`Field0700`/`Field0800`/`Field0406`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0300`（SO Type，REG 0x03） | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

所有節流方法使用 `Dispatcher.BeginInvoke`，優先級為 `DispatcherPriority.DataBind`，以合併同一週期內的多個變更。

---

## 8. 起轉行為視覺化

起轉行為由 XP1 Min Mode 控制（M8322CA: `Field0604` 0x06[4]；M8314AA: `Field0406` 0x04[6]）。

### 8.1 Shutdown 模式（Min Mode = 0）

輸出 Duty 從 0% 開始，達到閾值後跳變。

#### 情況 1：XP1 Shutdown Mode (%) ≠ 0

```
          輸出 Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 │-------•
          │       │
          │       │ ← 垂直跳變
     0% ──┼───────•────────────────── 輸入 Duty (%)
          0    XP1Mode
```

- **起轉點** = XP1 Shutdown Mode (%) + 1.2
- **停轉點** = XP1 Shutdown Mode (%)

#### 情況 2：XP1 Shutdown Mode (%) = 0，XP1 ≠ 0（僅 COO/COP）

```
          輸出 Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 │-------•
          │
     0% ──•────────────────────────── 輸入 Duty (%)
          0
```

- **起轉點** = 0
- 從原點直接線性上升至 (XP1, RP1)

#### 情況 3：XP1 Shutdown Mode (%) = 0，XP1 = 0（僅 COO/COP）

- **起轉點** = 0
- **Close loop → Open loop** = 0

### 8.2 Min 模式（Min Mode = 1）

輸出 Duty 從最低轉速（RP1 或 YP1）開始，保持水平至 XP1。

```
          輸出 Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 •════════•
          │
          │
     0% ──┼────────────────────────── 輸入 Duty (%)
          0       XP1
```

- **起轉點** = 0（馬達從 0% 輸入即以最低轉速運轉）

---

## 9. 問題排查與已解決問題

### 9.1 UI 縮放 / 自動適配修正（2026-01-13）

*   **問題：** 在 `GenericChipFamilyView` 中，M8322ca 的子頁面出現內部捲軸，內容無法隨視窗大小自動縮放。
*   **解決方案：** 在所有 M8322ca 子控制項中將 `ListBox` 的 `Padding` 設為 0，並禁用捲軸：`ScrollViewer.HorizontalScrollBarVisibility="Disabled"` 與 `VerticalScrollBarVisibility="Disabled"`。
*   **結果：** 外層 `Viewbox` 正確接管縮放，UI 完美適應容器空間。

### 9.2 欄位尺寸 — CanvasFieldTemplate Viewbox 移除

*   **問題：** XP1、XP2、XP3、YP1、YP2、YP3 等欄位在 UI 上比其他物件大很多。
*   **根本原因：** `CanvasFieldTemplate` 內部的 `<Viewbox Stretch="Fill">` 強制拉伸至 220x40 容器。
*   **解決方案：** 移除 `CanvasFieldTemplate` 中的 `Viewbox`，讓欄位控制項恢復自然尺寸。

### 9.3 佈局結構優化 — Grid 移除

*   **動作：** 移除所有速度曲線 XAML 中的 `<Grid x:Name="MainGrid" ...>` 包裹層。
*   **優化：** 將尺寸（`Width=1000`、`Height=700`）與背景色直接移至 `CanvasListBox`，減少視覺樹深度。
*   **後端同步：** 更新 `.xaml.cs` 中的 `ExportLayout()` 方法，改為引用 `CanvasListBox`。

### 9.4 RPM Limit ItemList 缺失 — JSON 選項修正

*   **問題：** `RPM Limit`（REG0B[0]）與 `RPM Limit Latch`（REG01[4]）在 COP 模式顯示為 CheckBox 而非 ComboBox。
*   **根本原因（2026-01-14）：** M8322CA 的 JSON 中 REG0B[0] 欄位缺少 `options` 屬性。
*   **修復：** 在 `chips/MXXXX.json` 中補齊 `options` 定義，移除 ViewModel 和 XAML 中的臨時修補代碼。

### 9.5 佈局對齊 — 統一座標

統一四大模式的座標以確保切換時視覺一致。詳見[附錄 B](#附錄-b統一座標參考)。

### 9.6 COO/OOO/互動修正（2026-01-09）

*   **COO 模式**：隱藏 RP2，將 YP1 重命名為 'Min. Duty(%)'，啟用右側 RPM Y 軸。
*   **OOO 模式**：修正 XP2 反轉公式（Base 75%），實作 XP1 Shutdown 自訂列表 `{7.82, 4.695, 1.57, 0}`，變更線型為虛線。
*   **ComboBox 錯誤**：解決 Engineering Mode 下 ComboBox 無法點擊問題（拖曳層攔截事件），新增 `IsInteractive` 判定。
*   **RPM 同步**：修正 Close Loop Speed ComboBox 未觸發 RPM 顯示更新的問題。

### 9.7 閉環點錯誤修正（2026-02-17）

*   **問題：** 在 Shutdown 模式中，當 `xp1ModeVal == 0` 時，曲線缺少從 `(0,0)` 到 `(xp1ModeVal, rp1/yp1)` 的垂直跳變點。
*   **根本原因：** `(xp1ModeVal, rp1/yp1)` 點被放置在 `if (xp1ModeVal > 0)` 條件塊內部，導致 `xp1ModeVal == 0` 時該點被跳過。
*   **修復：** 將該點移到 `if` 塊外部，確保在所有 Shutdown 情境下都包含此點。
*   **影響範圍：** M8322CA 和 M8314AA 的 COO、CCO、COP/CCC、OOO 四個模式的 code-behind 繪圖邏輯。

### 9.8 標題列溢出 — Viewbox 包裹（2026-02-17）

*   **問題：** Speed Curve 分頁的標題列（Speed Curve、SO Type、開環轉速、FG Ratio、Cursor）在視窗寬度較窄時會溢出並被裁剪，尤其在 BackDoor/Engineering Mode 下 FG Ratio 可見時。
*   **解決方案：** 將標題 `StackPanel` 包裹在 `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">` 中，使標題內容隨可用寬度等比縮放。
*   **影響範圍：** `M8322caUserControl.xaml` 和 `M8314aaUserControl.xaml` 的 Speed Curve 分頁標題。
*   **行為：** 視窗變窄時標題等比縮小，變寬時等比放大，`HorizontalAlignment="Left"` 確保左對齊。

### 9.9 RPM 下拉選單初始載入時為空（2026-02-17）

*   **問題：** M8314AA 和 M8322CA 的速度曲線 RPM 下拉選單（開環轉速/閉環轉速）在初始載入時顯示為空白，使用者必須手動選擇。
*   **根本原因（M8314AA）：** `InitializeDynamicBindingsAsync()` 中的初始化順序錯誤 — `UpdateSpeedCurveLists()` 在 `UpdateFgRatioList()` **之前**被呼叫，導致 `AutoAssignRpmSelections()` 執行時 RPM 列表尚未建立。
*   **根本原因（M8322CA）：** `AutoAssignRpmSelections()` 只針對當前模式設定對應的下拉選單，未預先設定另一個下拉選單的預設值。
*   **修復：**
    1.  M8314AA：交換初始化順序，先呼叫 `UpdateFgRatioList()` 再呼叫 `UpdateSpeedCurveLists()`
    2.  M8314AA + M8322CA：簡化 `AutoAssignRpmSelections()`，在模式判斷前先統一為兩個下拉選單設定預設值（最大 RPM）
*   **影響範圍：** `ViewModels/M8314aaViewModel.cs`、`ViewModels/M8322caViewModel.cs`

### 9.10 COP 全面改造 — 分段曲線（2026-02-17）

*   **問題：** COP 模式原為單一實線曲線，無參考線，RPM Limit 使用 `HorizontalLine`。
*   **修復：** 完全重寫 COP 繪圖邏輯，對齊 COO/CCO 架構：
    *   Close Loop（綠色實線）+ Open Loop（綠色虛線）分離繪製
    *   RPM Limit 改用 Scatter 繪製
    *   新增 DeepSkyBlue 虛線參考線（XP1/YP1、XP2/YP2、100/100 + RP1 全寬）
    *   新增綠色實線覆蓋段防止參考線遮蓋曲線
    *   Status Box 加入 `RunStopPointPanel`、`Open2ClosePointPanel` 可見性切換
    *   Min. Duty(%) 改為唯讀 TextBox，YP1(%) 獨立顯示
    *   底部橫排佈局對齊 COO/CCO
*   **XAML 變更：** 所有控制項重新定位，座標已更新至附錄 B。

### 9.11 OOO 速度曲線點順序驗證（2026-02-17）

*   **需求：** OOO 模式的 XP/YP 值必須遵循遞增順序：XP3 > XP2 > XP1，YP3 > YP2 > YP1。若違反此規則，應通知使用者。
*   **實作：**
    1.  在 `M8322caViewModel` 和 `M8314aaViewModel` 新增 `OooSpeedCurveWarning` 屬性（`[ObservableProperty]`）
    2.  在兩個 `SpeedCurveOooControl.xaml.cs` 的 `DrawSpeedCurve()` 中，計算 XP/YP 後驗證順序
    3.  違規時設定警告訊息（含具體違規值），合規時清除
    4.  非 OOO 模式切換時在 `UpdateSpeedCurveLists()` 清除警告
*   **UI 元素：** 橘色 TextBlock（`#FFF3E0` 背景、`#E65100` 文字），Canvas 右下角（540, 534.8），400×80
*   **多語系支援：** `SpeedCurve_OooOrderRule` 資源鍵（en-US / zh-TW / zh-CN）
*   **影響範圍：** M8322CA 和 M8314AA 的 OOO 速度曲線控制項

### 9.12 M8314AA CCC/COO/CCO 順序驗證（2026-02-23）

*   **需求：** M8314AA 的 CCC、COO、CCO 模式各自有 XP/RP/YP 順序驗證，與 OOO 類似的橘色警告機制。
*   **CCC**：驗證 XP2 ≥ XP1，RP3 ≥ RP2 ≥ RP1（`CccSpeedCurveWarning`）
*   **COO**：驗證 YP2 ≥ YP1 ≥ RP1 及 XP 順序（`CooSpeedCurveWarning`）
*   **CCO**：驗證 YP2 ≥ RP2 ≥ YP1 ≥ RP1 及 XP 順序（`CcoSpeedCurveWarning`）
*   **影響範圍：** `M8314aaViewModel.cs` 及對應的 `Views/M8314aa/SpeedCurve*Control.xaml.cs`

---

## 附錄 A：效能優化歷程

### A.1 問題描述

**症狀**：切換速度曲線配置（COO/CCO/COP/OOO）時，應用程式長時間無回應（2-5 秒）

**根本原因**：`M8322caUserControl.xaml` 使用 DataTrigger 動態創建 UserControl，每次切換時會同步創建新實例並初始化 ScottPlot（最重的同步操作）

### A.2 三階段優化時間線

#### 第一階段：非同步渲染（初始）

- 將 `SpeedCurvePlot.Refresh()` 改為 `Dispatcher.BeginInvoke` + `DispatcherPriority.Background`
- 引入 `_isInitialized` 旗標與 `_isDrawing` 互斥鎖
- 將首次繪圖延遲到 `DispatcherPriority.Loaded`
- **結果**：停頓感降低但仍有改善空間

#### 第二階段：非同步 DataContextChanged（修正）

- `OnDataContextChanged` 中的 `DrawSpeedCurve()` 仍為同步執行
- 改為 `Dispatcher.BeginInvoke(..., DispatcherPriority.Loaded)` 延遲執行
- 影響所有速度曲線控制項（M8322CA 和 M8314AA）
- **結果**：仍有長時間無回應，因控制項創建本身是同步的

#### 第三階段：預先創建 + Visibility 切換（最終方案）

從 DataTrigger 動態創建改為預先創建 + Visibility 切換：

```xaml
<!-- 修改前：動態創建 -->
<ContentControl>
    <DataTrigger Binding="{Binding Field0500.Field.NumericValue}" Value="0">
        <Setter Property="Content">
            <localM8322ca:SpeedCurveCooControl/>  <!-- 同步創建，阻塞 UI -->
        </Setter>
    </DataTrigger>
</ContentControl>

<!-- 修改後：預先創建 + Visibility 切換 -->
<Grid>
    <localM8322ca:SpeedCurveCooControl
        Visibility="{Binding Field0500.Field.NumericValue,
                    Converter={StaticResource NumericEqualityToVisibilityConverter},
                    ConverterParameter=0}" />
    <localM8322ca:SpeedCurveCcoControl Visibility="..." />
    <localM8322ca:SpeedCurveOooControl Visibility="..." />
    <localM8322ca:SpeedCurveCopControl Visibility="..." />
</Grid>
```

> `M8322caUserControl.xaml` 和 `M8314aaUserControl.xaml` 都使用此相同的預先創建 + Visibility 模式。

### A.3 效能指標

| 指標 | 修改前（動態創建） | 修改後（Visibility 切換） | 改善幅度 |
|-----|-----------------|----------------------|---------|
| 首次載入時間 | ~1.5 秒 | ~3.5 秒 | -2 秒（初始化 4 個控制項） |
| 首次切換延遲 | 2-5 秒（無回應） | < 100 ms | **95%+** |
| 後續切換延遲 | 1-3 秒（每次創建） | < 100 ms | **90%+** |
| 切換時 CPU | 80-100% | < 5% | **95%** |
| 記憶體使用 | 基準 | +4-6 MB | 增加（可接受） |

### A.4 非同步渲染原則

```csharp
// 原則 1：Refresh() 使用 Background 優先級
Dispatcher.BeginInvoke(() => SpeedCurvePlot.Refresh(), DispatcherPriority.Background);

// 原則 2：OnDataContextChanged 使用 Loaded 優先級延遲
Dispatcher.BeginInvoke(() => DrawSpeedCurve(), DispatcherPriority.Loaded);

// 原則 3：防護機制避免重複繪圖
if (!_isInitialized || _isDrawing) return;
```

### A.5 修改的檔案

**M8322CA：**
1. **Converters/VisibilityConverters.cs** — 新增 `NumericEqualityToVisibilityConverter`
2. **Resources/Converters.xaml** — 註冊 Converter
3. **Views/M8322caUserControl.xaml** — 核心架構變更
4. **Views/M8322ca/SpeedCurveCooControl.xaml.cs** — OnDataContextChanged 優化
5. **Views/M8322ca/SpeedCurveCcoControl.xaml.cs** — OnDataContextChanged 優化
6. **Views/M8322ca/SpeedCurveCopControl.xaml.cs** — OnDataContextChanged 優化
7. **Views/M8322ca/SpeedCurveOooControl.xaml.cs** — OnDataContextChanged 優化

**M8314AA：**
8. **Views/M8314aaUserControl.xaml** — 相同的預先創建 + Visibility 模式
9. **Views/M8314aa/SpeedCurveCooControl.xaml.cs** — OnDataContextChanged 優化
10. **Views/M8314aa/SpeedCurveCcoControl.xaml.cs** — OnDataContextChanged 優化
11. **Views/M8314aa/SpeedCurveCccControl.xaml.cs** — OnDataContextChanged 優化
12. **Views/M8314aa/SpeedCurveOooControl.xaml.cs** — OnDataContextChanged 優化

---

## 附錄 B：統一座標參考

統一各模式佈局座標以確保模式切換時的視覺一致性。

### M8322CA — COO / CCO / COP / OOO

COO、CCO、COP 模式均採用底部四欄橫排佈局（XP1 Shutdown/Min → XP1 Shutdown mode → XP1 → XP2）。

| 元件 | COO | CCO | COP | OOO |
| :--- | :--- | :--- | :--- | :--- |
| **圖表 (Plot)** | `250, 15` (680x450) | `250, 15` (680x450) | `250, 15` (680x450) | `250, 15` (680x450) |
| **高位 (YP2/YP3)** | `10, 25` | `10, 25` | `12.8, 14.1` | `10, 25` |
| **RP2 欄位** | — | `10, 57` | `8.6, 56.3` | — |
| **RP2 RPM** | — | `10, 89` | `10, 91.5` | — |
| **RPM Limit (B00)** | — | — | `11.4, 126.8` | — |
| **RPM Limit Latch (B0104)** | — | — | `11.4, 163.2` | — |
| **閉環轉速** | `11.4, 191.5` | `12.4, 215.8` | `10, 215` | — |
| **Min. Duty(%)** | `10, 300` | `13.6, 300.3` | `10, 300` | — |
| **YP1 (%)** | `10, 340` | `12.4, 337.8` | `10, 340` | `10, 380` |
| **RP1 欄位** | `10, 380` | `14.7, 377.3` | `10, 380` | — |
| **RP1 RPM** | `10, 420` | `13.6, 411.5` | `10, 420` | — |
| **XP1 Shutdown/Min** | `10, 479.6` | `14.7, 466.3` | `8.6, 474.7` | `17.1, 440.8` |
| **XP1 Shutdown mode(%)** | `242, 481.3` | `257.8, 469` | `249.2, 472.9` | `15.7, 482.6` |
| **XP1 (%)** | `474.9, 483.2` | `481.2, 467.8` | `477.8, 469.9` | `250, 482` |
| **XP2 (%)** | `705.7, 482` | `707.9, 466.7` | `709.9, 471.1` | `485, 482` |
| **XP3 (%)** | — | — | — | `720, 482` |
| **順序警告** | — | — | — | `540, 534.8` (400x80) |
| **狀態欄 (Status Box)** | `10, 550` (520x80) | `10, 515` (520x80) | `8.6, 527` (520x80) | `12.8, 534.8` (520x80) |

> **Canvas 尺寸**：COO `1000x700`，CCO `1000x610`，COP `1000x700`，OOO `960x620`
>
> **XP1 Shutdown mode(%) 行為**：在 Minimum 模式下使用 `IsEnabled = false`（停用/灰顯），不再隱藏（`Visibility.Collapsed`）。適用於所有模式。

### M8314AA — CCC 佈局

CCC 模式使用簡化佈局，無 XP1 Shutdown/Min 控制項。固定 SD Duty = 6.3% 的起始段為硬編碼。

| 元件 | CCC |
| :--- | :--- |
| **圖表 (Plot)** | 與 COO 佈局類似 (680x450) |
| **RP3(%) (Field0600)** | 左側邊欄 |
| **RP2(%) (Field0800)** | 左側邊欄 |
| **RP1(%) (Field0700)** | 左側邊欄 |
| **XP1(%) (Field0303)** | 底部列 |
| **XP2(%) (Field0402)** | 底部列 |
| **順序警告（CCC）** | 右下角（與 OOO 警告類似） |
| **狀態欄 (Status Box)** | 左下角 |

> M8314AA 的 COO/CCO/OOO 佈局遵循與 M8322CA 相同的一般模式，但使用 M8314AA 專屬的欄位綁定（Field0303 用於 XP1、Field0402 用於 XP2 等）。

---

*整合日期：2026-02-16 | 更新日期：2026-02-23（新增 FG Ratio Reference 中的 Online Test Ratio 行為表）*
*另請參閱：[M8322CA_SPEED_CURVE_BACKEND.md](M8322CA_SPEED_CURVE_BACKEND.md) 瞭解暫存器邏輯、公式與繪圖演算法*
*另請參閱：[M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md) 瞭解 FG Ratio 表、SO Type 映射與 Online RPM 公式*
