# Speed Curve — Frontend / GUI Guide (M8322CA & M8314AA)

本文件為速度曲線模組的**前端 UI 開發者指南**，涵蓋 M8322CA 和 M8314AA 兩款晶片的 UI 架構、XAML 佈局規則、Canvas 拖曳系統、下拉選單規格、座標參考與效能優化。

> **後端邏輯**（暫存器、公式、繪圖演算法、RPM 計算）請參閱 [M8322CA_SPEED_CURVE_BACKEND.md](M8322CA_SPEED_CURVE_BACKEND.md)

**Consolidated from:**
- `M8322CA_SPEED_CURVE_DOCUMENTATION.md`
- `M8322CA_SPEED_CURVE_LAYOUT_GUIDE.md`
- `DRAGGABLE_CANVAS_LAYOUT_GUIDE.md`
- `M8322CA_SpeedCurve_UI_Update_Report.md`
- `M8322CA_UI_CONVERSION_SUMMARY.md`
- `M8322CA_UI_REFACTOR_REPORT_20260113.md`
- `SpeedCurve_Performance_Optimization_Summary.md`
- `M8322CA_Speed_Curve_Dynamic_Dropdown Lists.md` (dropdown specs)
- `M8322_GUI_Speed_Curve_統整.md` (mode comparison)
- `GuiTestSetting/M8314_Speed_Curve_WalkThrough.md` (M8314AA walkthrough)

---

## Table of Contents

1. [Overview](#1-overview)
2. [Chip Comparison Summary](#2-chip-comparison-summary)
3. [Five-Mode Overview & Comparison](#3-five-mode-overview--comparison)
4. [UI Architecture (Draggable Canvas)](#4-ui-architecture-draggable-canvas)
5. [XAML Layout Rules](#5-xaml-layout-rules)
6. [Drag & Resize Interaction](#6-drag--resize-interaction)
7. [Dropdown Specifications](#7-dropdown-specifications)
8. [Startup Behavior Visualization](#8-startup-behavior-visualization)
9. [Troubleshooting & Resolved Issues](#9-troubleshooting--resolved-issues)
10. [Appendix A: Performance Optimization History](#appendix-a-performance-optimization-history)
11. [Appendix B: Unified Coordinate Reference](#appendix-b-unified-coordinate-reference)

---

## 1. Overview

This document serves as the definitive frontend reference for the **Speed Curve** module, covering both **M8322CA** and **M8314AA** chips. It covers the UI implementation using the "Draggable Canvas" pattern, dropdown specifications, and performance optimization.

### Core Goals
1.  **Exact UI Fidelity**: Replicate reference design layouts for speed profiles (COO, CCO, OOO, COP/CCC).
2.  **Runtime Flexibility**: Allow UI elements to be repositioned via drag-and-drop.
3.  **Complex Logic**: Handle intricate dependencies between registers (e.g., OOO mode remapping RP1 to XP3).
4.  **Real-time Visualization**: Plot the speed curve dynamically using ScottPlot 5.

---

## 2. Chip Comparison Summary

M8322CA and M8314AA share the same speed curve architecture but differ in register addresses, bit widths, formulas, and their exclusive fourth mode.

| Aspect | M8322CA | M8314AA |
|:---|:---|:---|
| **Modes** | COO(0), CCO(1), OOO(2), COP(3) | COO(0), CCO(1), OOO(2), CCC(3) |
| **Mode register** | `Field0500` (0x05[1:0]) | `Field0400` (0x04[1:0]) |
| **Exclusive mode** | COP (Close-Open-Protection) | CCC (Close-Close-Close) |
| **YP1 bit width** | 6-bit (64 items, step 0.782) | 5-bit (32 items, step 1.564) |
| **YP2 bit width** | 6-bit (64 items) | 5-bit (32 items) |
| **RP2/YP3 items** | 64 | 63 |
| **OOO XP1 Shutdown** | Custom fixed list `{7.82, 4.695, 1.57, 0}` | Same XP1-based dynamic list as standard modes |
| **YP1 label rename** | "Min. Duty(%)" in COO/COP | Always "YP1(%)" (MinDuty shown separately) |
| **Header RPM label** | 閉環轉速 (Close Loop RPM) | 開環轉速 (Open Loop RPM) |
| **FG Ratio field** | `Field0B02` (0x0B[7:2]) | `Field0900` (0x09[5:0]) |
| **View files** | `Views/M8322ca/` | `Views/M8314aa/` |
| **ViewModel** | `M8322caViewModel.cs` | `M8314aaViewModel.cs` |
| **Base class** | `M8322ViewModelBase` | `M8314ViewModelBase` |
| **Parent control** | `M8322caUserControl.xaml` | `M8314aaUserControl.xaml` |

---

## 3. Five-Mode Overview & Comparison

### M8322CA

Speed Curve Mode 由暫存器 `0x05[1:0]`（`Field0500`）控制：

| 模式值 | 名稱 | 全稱 | 曲線特徵 | 繪圖線型 |
|:---:|:---:|:---|:---|:---:|
| 0 | **COO** | Close-Open-Open | 3 點曲線（XP1, XP2），RP1 為 Min Duty | 實線 |
| 1 | **CCO** | Close-Close-Open | 含 RP2 中間轉換點，XP2 處垂直跳變 | 實線 |
| 2 | **OOO** | Open-Open-Open | 4 點曲線，RP1→XP3 / RP2→YP3 重新映射 | **虛線** |
| 3 | **COP** | Close-Open-Protection | 同 COO 架構 + 橘色 RPM Limit 線 (Protect Level) | 實線+虛線+橘線 |

### M8314AA

Speed Curve Mode 由暫存器 `0x04[1:0]`（`Field0400`）控制：

| 模式值 | 名稱 | 全稱 | 曲線特徵 | 繪圖線型 |
|:---:|:---:|:---|:---|:---:|
| 0 | **COO** | Close-Open-Open | 3 點曲線（XP1, XP2），RP1 為起始閉環值 | 實線+虛線 |
| 1 | **CCO** | Close-Close-Open | 含 RP2 中間轉換點，XP2 處垂直跳變 | 實線+虛線 |
| 2 | **OOO** | Open-Open-Open | 4 點曲線，RP1→XP3 / RP2→YP3 重新映射 | **虛線** |
| 3 | **CCC** | Close-Close-Close | 全閉環階梯函數，SD Duty 固定 6.3% | **實線** |

### Mode Differences Quick Comparison

| 特性 | COO | CCO | OOO | COP (M8322CA) | CCC (M8314AA) |
|:---|:---:|:---:|:---:|:---:|:---:|
| 曲線控制點數 | 2 (XP1, XP2) | 2 (XP1, XP2) | 3 (XP1, XP2, XP3) | 2 (XP1, XP2) | 2 (XP1, XP2) |
| RP1 用途 | Min Duty | Start Level | → XP3（重映射） | Min Duty | 第 1 閉環速度 |
| RP2 用途 | RPM 計算 | 中間 Level | → YP3（重映射） | RPM Limit 線 | 第 2 閉環速度 |
| YP1 標籤 (M8322CA) | Min. Duty(%) | YP1(%) | YP1(%) | Min. Duty(%) | — |
| YP1 標籤 (M8314AA) | YP1(%) | YP1(%) | YP1(%) | — | — |
| 右側 Y 軸（RPM） | 有 | 有 | 無 | 有 | 無 |
| XP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 | 標準 |
| YP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 | — (YP2→RP3) |
| XP1 Shutdown 列表 (M8322CA) | 標準 | 標準 | **自訂遞減** | 標準 | — |
| XP1 Shutdown 列表 (M8314AA) | 標準 | 標準 | 標準 | — | — |
| Chip Applicability | Both | Both | Both | M8322CA only | M8314AA only |

### FG Ratio 行為（各模式 × 各場景）

> **詳細公式與 RP 計算基準**：參見 [Backend Guide § 5.8](M8322CA_SPEED_CURVE_BACKEND.md#58-online-即時轉速公式硬體讀取)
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

### Common Logic
*   **Plotting**: All curves theoretically start at `(0,0)`.
*   **Axes**:
    *   **X-Axis**: Input Duty Cycle (%).
    *   **Y-Axis (Left)**: Output Duty Cycle (%).
    *   **Y-Axis (Right)**: Output RPM (%) — Enabled for COO/CCO/COP only (not OOO or CCC).

### Mode Specifics (UI Perspective)

#### A. COO (Close-Open-Open)
*   **Curve Structure**:
    *   **Close Loop (Solid green)**: Shutdown → `(0,0) → (xp1ModeVal,0) → (xp1ModeVal,RP1) → (XP1,RP1)` | Minimum → `(0,RP1) → (XP1,RP1)`
    *   **Open Loop (Dashed green)**: `(XP1,YP1) → (XP2,YP2) → (100,100)`
*   **Min. Duty(%)** (M8322CA): Calculated as `YP1(%) * 0.5`, displayed as a read-only TextBox (not a ComboBox). YP1(%) is shown separately using `CanvasFieldTemplate`.
*   **M8314AA**: YP1 is always labelled "YP1(%)" (never renamed to "Min. Duty(%)"). MinDuty is shown as a separate read-only field.
*   **Reference Lines**: DeepSkyBlue dashed lines (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100 (horizontal from Y-axis to point, vertical from X-axis to point). RP1 horizontal reference line spans full chart width (0→100) connecting left and right Y-axes.
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode (`Field0604 == 1` for M8322CA, `Field0406 == 1` for M8314AA). The control remains visible but non-interactive.
*   **Bottom Row Layout**: XP1 Shutdown/Min → XP1 Shutdown mode(%) → XP1(%) → XP2(%) horizontally.

#### B. CCO (Close-Close-Open)
*   **Curve**: `Start -> (XP1, RP1) -> (XP2, RP2) -> Jump -> (XP2, YP2) -> (100, 100)`
*   **Key Difference**: Vertical jump at XP2 (RP2 → YP2), representing close-to-open loop transition.
*   **Registers Used**: Adds `RP2` for intermediate close-loop control.
*   **Same bottom row horizontal layout as COO. XP1 Shutdown mode(%) disabled in Min mode.**

#### C. COP (Close-Open-Protection) — M8322CA Only
*   **Curve Structure**:
    *   **Close Loop (Solid green)**: Shutdown → `(0,0) → (xp1ModeVal,0) → (xp1ModeVal,RP1) → (XP1,RP1)` | Minimum → `(0,RP1) → (XP1,RP1)` — same as COO
    *   **Open Loop (Dashed green)**: `(XP1,YP1) → (XP2,YP2) → (100,100)` — same as COO
*   **RPM Limit**: Orange Scatter line at `Y = RP2` spanning full width `{0,100}/{rp2,rp2}` (changed from `Plot.Add.HorizontalLine` to Scatter for consistency).
*   **Min. Duty(%)**: Calculated as `YP1(%) * 0.5`, displayed as a read-only TextBox (not a ComboBox). YP1(%) is shown separately using `CanvasFieldTemplate` — same pattern as COO.
*   **Reference Lines**: DeepSkyBlue dashed lines (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100 (horizontal from Y-axis to point, vertical from X-axis to point). RP1 horizontal reference line spans full chart width (0→100) — same as COO.
*   **Status Box**: Has named panels (`RunStopPointPanel`, `Open2ClosePointPanel`) with code-behind visibility toggling — same logic as COO.
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode (`Field0604 == 1`).
*   **Bottom Row Layout**: XP1 Shutdown/Min → XP1 Shutdown mode(%) → XP1(%) → XP2(%) horizontally — same as COO/CCO.

#### D. CCC (Close-Close-Close) — M8314AA Only
*   **Curve Structure**: Full closed-loop step function. No Close→Open transition. Motor is always in closed loop.
    *   `(0,0) → (6.3,0) → (6.3,RP1) → (XP1,RP1) → (XP1,RP2) → (XP2,RP2) → (XP2,RP3) → (100,RP3)`
*   **SD Duty**: Fixed at 6.3% (hardcoded first point). Not a user-adjustable parameter.
*   **Y-axis label**: "RP(%)" (not "YP(%)") — reflects that all segments are closed-loop.
*   **Field0600 renamed**: Shows as "RP3(%)" in CCC mode (standard modes show "YP2(%)").
*   **No right Y-axis** (no RPM display — no open-loop segment exists).
*   **Reference Lines**: DeepSkyBlue dashed for XP1/XP2 vertical + RP1/RP2/RP3 horizontal (all full-width 0→100).
*   **Validation**: XP2 ≥ XP1, RP3 ≥ RP2 ≥ RP1. Orange warning banner when violated (`CccSpeedCurveWarning`).
*   **No XP1 Shutdown/Min controls** — the start segment is always the fixed SD Duty step.

#### Solid Overlay Lines (COO, CCO, COP)

All Close-loop modes draw green solid overlay segments **after** reference lines to prevent dashed DeepSkyBlue reference lines from visually covering the main curve. Common overlay segments:

1. **Vertical jump**: `(xp1ModeVal, 0)` → `(xp1ModeVal, rp1)` — non-Min mode only
2. **Horizontal segment**: `(xp1ModeVal, rp1)` → `(xp1, rp1)` — non-Min mode only
3. **Open↔Close transition vertical**: `(xp1, rp1)` → `(xp1, yp1)` — when `|rp1 - yp1| > 0.01`

CCO additionally draws:
4. **Diagonal overlay**: `(xp1, rp1)` → `(xp2, rp2)`
5. **Transition at xp2**: `(xp2, rp2)` → `(xp2, yp2)` — when `|rp2 - yp2| > 0.01`

> See [Backend Guide § 4.6](M8322CA_SPEED_CURVE_BACKEND.md#46-solid-overlay-technique) for full implementation details.

#### E. OOO (Open-Open-Open)
*   **Curve**: `Start -> (XP1, YP1) -> (XP2, YP2) -> (XP3, YP3) -> (100, 100)`
*   **Register Remapping**: RP1 → XP3, RP2 → YP3
*   **XP1 Shutdown List**:
    *   **M8322CA**: Uses custom descending list `{7.82, 4.695, 1.57, 0}`.
    *   **M8314AA**: Uses the same dynamic XP1-based list as standard modes (no special OOO list).
*   **Reference Lines**: DeepSkyBlue dashed lines from each control point (XP1-3/YP1-3 and endpoint 100/100) to both axes.
*   **Status Box**: Only shows 起轉點(%) and 停轉點(%). Close loop → Open(%) and Open loop → Close(%) are permanently hidden (OOO is pure Open Loop, no Close/Open transitions).
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode.
*   **Order Validation Warning**: An orange warning banner (`OooWarning_Container`, Canvas.Left=540, Canvas.Top=534.8, 400×80) appears in the bottom-right when XP/YP values violate the required ordering: **XP3 > XP2 > XP1** and **YP3 > YP2 > YP1**. The warning shows specific violations (e.g., "XP2(28.1) ≤ XP1(31.3)") and is driven by the `OooSpeedCurveWarning` ViewModel property. Uses `NotNullToVisibilityConverter` for auto-show/hide. Warning text is localized via `SpeedCurve_OooOrderRule` resource key. Applies to both M8322CA and M8314AA OOO controls.

---

## 4. UI Architecture (Draggable Canvas)

### 4.1 M8322CA Parent Container
*   **File**: `Views/M8322caUserControl.xaml`
*   **Role**: Orchestrator. Switches content based on `Field0500` (Speed Curve Mode).
*   **Header**: Contains global settings that persist across views, wrapped in `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">` for responsive scaling:
    *   **Speed Curve Mode** (`Field0500`)
    *   **SO Type** (`Field0400`)
    *   **閉環轉速** (Close Loop RPM, `M8322RpmSettingCloseLoop`)
    *   **FG Ratio** (`Field0B02`) — visible in BackDoor/Engineering Mode only
    *   **Cursor** — toggle + status text

### 4.2 M8314AA Parent Container
*   **File**: `Views/M8314aaUserControl.xaml`
*   **Role**: Orchestrator. Switches content based on `Field0400` (Speed Curve Mode).
*   **Header**: Contains global settings, wrapped in `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">`:
    *   **Speed Curve Mode** (`Field0400`)
    *   **SO Type** (`Field0300`)
    *   **開環轉速** (Open Loop RPM, `RpmSettingOpenLoop`)
    *   **FG Ratio** (`Field0900`) — visible in BackDoor/Engineering Mode only
*   **Note**: M8314AA header shows **Open Loop RPM**; M8322CA shows **Close Loop RPM**.

### 4.3 Profile Views

#### M8322CA — `Views/M8322ca/`

| View | Mode | Description |
| :--- | :--- | :--- |
| `SpeedCurveCooControl.xaml` | **COO** (Close-Open-Open) | Standard 3-point curve. Removed RP2 controls. |
| `SpeedCurveCcoControl.xaml` | **CCO** (Close-Close-Open) | Adds `RP2` setting for Close-Close transition. |
| `SpeedCurveCopControl.xaml` | **COP** (Close-Open-Protection) | Adds `RPM Limit` line and settings. |
| `SpeedCurveOooControl.xaml` | **OOO** (Open-Open-Open) | Uses unique `XP3`/`YP3` logic. Includes specific `XP1 Shutdown/Min` switch. |

#### M8314AA — `Views/M8314aa/`

| View | Mode | Description |
| :--- | :--- | :--- |
| `SpeedCurveCooControl.xaml` | **COO** (Close-Open-Open) | Standard 3-point curve with M8314AA formulas. |
| `SpeedCurveCcoControl.xaml` | **CCO** (Close-Close-Open) | Adds `RP2` for Close-Close transition. |
| `SpeedCurveOooControl.xaml` | **OOO** (Open-Open-Open) | Uses `XP3`/`YP3` with M8314AA formulas. |
| `SpeedCurveCccControl.xaml` | **CCC** (Close-Close-Close) | M8314AA-only. Full closed-loop step function. |

### 4.4 Interaction Logic (Draggable vs Clickable)
*   **Container**: `ListBox` with `ItemsPanel` set to `Canvas`.
*   **Dragging**: Enabled in code-behind when `IsUserMode == false`.
*   **Conflict Resolution**: A helper method `IsInteractive(source)` prevents drag initiation when clicking on interactive controls like `ComboBox`, `TextBox`, `Button`, or `CheckBox`.

### 4.5 Canvas Layout Pattern

The Draggable Canvas combines `ListBox` state management (selection, styling) with `Canvas` absolute positioning.

#### Core Architecture

*   **View (XAML)**: Uses `ListBox` with `ItemsPanel` replaced by `Canvas`. Items are statically defined as `ListBoxItem` with hardcoded `Canvas.Left`, `Canvas.Top`, `Width`, `Height`.
*   **Interaction**: Code-behind handles mouse drag events, directly manipulating `Canvas` attached properties.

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

#### Static vs Dynamic Mode

| 特性 | 靜態模式 (Static — 目前採用的) | 動態模式 (Dynamic) |
| :--- | :--- | :--- |
| **定義位置** | XAML (`ListBoxItem`) | ViewModel (`ObservableCollection`) |
| **適用場景** | 介面面板固定，只需精確調整位置 | 項目數量不固定 (例如從資料庫讀取) |
| **維護性** | 直觀，直接在 XAML 看到 UI 結構 | 邏輯複雜，但擴充性高 |
| **拖曳實作** | 使用 `Canvas.SetLeft` | 綁定 ViewModel 的 `X/Y` 屬性 |

#### Development Workflow

1.  **初步估算 (Initial Guess)**: 在 XAML 中填入大概的 `Canvas.Left/Top` 與 `Width/Height`。
2.  **執行時調整 (Runtime Adjustment)**: 啟動應用程式，利用拖曳功能直接在畫面上拖放到理想位置。
3.  **獲取座標 (Get Coordinates)**: 在 `MouseUp` 事件中 `Debug.WriteLine` 輸出 `Canvas.GetLeft/Top` 數值。
4.  **回寫 XAML (Update XAML)**: 將座標數值填回 XAML 檔案，完成定版。

#### FAQ

**Q: 為什麼圖表 (Plot) 是隱形的或只看到 Header？**
A: 通常是 `ListBoxItem` 的內容對齊預設為 `Left/Top`。需確保 `ItemContainerStyle` 中包含 `HorizontalContentAlignment="Stretch"` 與 `VerticalContentAlignment="Stretch"`。

**Q: 拖曳後重啟程式，位置會還原嗎？**
A: 是的。拖曳僅供執行時調整以找尋最佳座標。調整後需手動將座標寫回 XAML。

---

## 5. XAML Layout Rules

### 5.1 高度與尺寸規範
*   **統一高度**: 所有暫存器欄位物件 (Field) 與自定義顯示物件的容器初始高度均為 **40px**。
*   **例外項目**:
    *   **繪圖區 (WpfPlot)**: 尺寸由 XAML 獨立定義 (通常為 680x450)。
    *   **狀態彙整區 (Status Box)**: 高度設定為 **80px** (雙行佈局)。
*   **參考寬度**: 側邊欄位通常設定為 **220px**。
*   所有內部的 `TextBlock` 與 `TextBox` 必須設定 **`VerticalAlignment="Center"`**。

### 5.2 CanvasFieldTemplate (欄位物件範本)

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

> **為什麼要設 Width/Height?** `SimpleFieldNodeTemplate` 內含長度不一的文字，若不固定寬高，`Viewbox` 會根據文字長度產生不同的縮放比例，導致視覺上的高度不一。

### 5.3 RegisterTextBoxStyle

所有文字框應套用 **`RegisterTextBoxStyle`** 以消除 Padding 導致的微小高度偏差。

### 5.4 Implementation Patterns

**直接欄位綁定**：
```xml
<ListBoxItem x:Name="YP2_Container"
             Canvas.Left="10" Canvas.Top="25" Width="220" Height="40"
             Content="{Binding Field0800}"
             ContentTemplate="{StaticResource CanvasFieldTemplate}"/>
```

**複合控制項 (如 RPM 顯示)**：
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

**狀態彙整區 (Status Box)**：
```xml
<ListBoxItem x:Name="border_Container" Canvas.Left="10" Canvas.Top="550" Width="520" Height="80">
    <Viewbox Stretch="Fill">
        <StackPanel Orientation="Horizontal" Width="520" Height="80">
            <!-- 雙行佈局內容 -->
        </StackPanel>
    </Viewbox>
</ListBoxItem>
```

**圖形示意物件 (Image Scaling)**：
```xml
<ListBoxItem x:Name="L_Floating_Img" Canvas.Left="20" Canvas.Top="60" Width="420" Height="180">
    <Viewbox Stretch="Fill">
        <Image Source="..." Width="420" Height="180" Stretch="Uniform"/>
    </Viewbox>
</ListBoxItem>
```

---

## 6. Drag & Resize Interaction

### 6.1 Edit Mode
當 ViewModel 的 `IsEditMode` 為 True 時，`DraggableItemStyle` 觸發：
1.  顯示 **Orange 框線**與**背景色**。
2.  顯示右下角的 **ResizeThumb**。
3.  允許在畫布上拖拽 `ListBoxItem` 調整 `Canvas.Left/Top`。

### 6.2 Drag Logic (Code-Behind)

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

### 6.3 Scale Compensation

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

### 6.4 Layout Export

視圖應實作 `ExportLayout()` 方法，遍歷 `CanvasListBox.Items`，讀取每個項目的 `Canvas.Left`, `Canvas.Top`, `Width`, `Height`，產生對應的 XAML 標籤字串供開發者貼回 XAML 檔案。

---

## 7. Dropdown Specifications

All speed curve dropdowns share a common data flow pattern:

```
Register bits
    │
    ▼
FieldModel (via RegisterItemViewModel)
    │
    ▼
ItemList / ComboBoxList (dynamically calculated options)
    │
    ▼
ComboBox (SelectedIndex = register value)
```

### 7.1 Common Patterns

#### FieldModel Structure

Each dropdown is accessed via a `RegisterItemViewModel` property (e.g., `Field0502`), containing a `FieldModel` (`Field0502.Field`) with:
- `Name` — display label (e.g., "XP1(%)")
- `NumericValue` — currently selected register value
- `ItemList` — dropdown items shown in the ComboBox (for simple dropdowns)
- `ComboBoxList` — list of `ComboBoxDataModel` (for FG Ratio / RPM dropdowns)
- `FormattedValue` — the display value at the current index

#### Value Preservation Pattern

After rebuilding `ItemList`, `Field.Refresh()` is called to force WPF binding update:

```csharp
field.ItemList = newList;
field.Refresh();   // triggers PropertyChanged for all display properties
```

### 7.2 Speed Curve Dropdowns

All of the following dropdowns are rebuilt together inside `UpdateSpeedCurveLists()`, which is guarded by a `_isUpdatingSpeedCurveLists` re-entry flag to prevent recursion.

#### Xp1Var — XP1(%)

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0502` | `Field0303` |
| Register | REG 0x05, bits [7:2] | REG 0x03, bits [7:3] |
| Bit width | 6 bits | 5 bits |
| Items | 32 | 32 |

```csharp
// Both chips: 32 items, same formula
Field.ItemList = Enumerable.Range(0, 32)
    .Select(i => (object?)FormattableString.Invariant($"{i * 1.564:F3}"))
    .ToList();
```

**Example (32 items):** `0.000, 1.564, 3.128, 4.692, ... , 48.484`

#### Xp2Var — XP2(%)

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0600` | `Field0402` |
| Register | REG 0x06, bits [3:0] | REG 0x04, bits [5:2] |
| Bit width | 4 bits (16 options) | 4 bits (16 options) |
| ItemList type | Dynamic, mode-dependent | Dynamic, mode-dependent |

```csharp
if (isOOO)
    ItemList[i] = format(75 - (15 - i) * 3.128, 3 decimals)   // Base 75
else
    ItemList[i] = format(i * 3.128 + 53.08, 3 decimals)       // Base 53.08
```

**Example (default, 16 items):** `53.080, 56.208, 59.336, ... , 100.000`
**Example (OOO, 16 items):** `28.080, 31.208, 34.336, ... , 75.000`

#### Yp1Var — YP1(%)

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0700` | `Field0500` |
| Register | REG 0x07, bits [5:0] | REG 0x05, bits [4:0] |
| Bit width | 6 bits (64 options) | **5 bits (32 options)** |
| Step | **0.782** | **1.564** |

```csharp
// M8322CA: 64 items
ItemList[i] = format(i * 0.782, 3 decimals)

// M8314AA: 32 items
ItemList[i] = format(i * 1.564, 3 decimals)
```

**Example (M8322CA, 64 items):** `0.000, 0.782, 1.564, 2.346, ... , 49.266`
**Example (M8314AA, 32 items):** `0.000, 1.564, 3.128, 4.692, ... , 48.484`

#### Yp2Var — YP2(%) / RP3(%)

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0800` | `Field0600` |
| Register | REG 0x08, bits [5:0] | REG 0x06, bits [4:0] |
| Bit width | 6 bits (64 options) | **5 bits (32 options)** |
| Step | **0.782** | **1.564** |
| Offset | **50.734** | **51.516** |

```csharp
// M8322CA (standard):
ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)        // 64 items
// M8322CA (OOO):
ItemList[i] = format(75 - (63 - i) * 0.782, 3 decimals)     // Descending from 75

// M8314AA (standard):
ItemList[i] = format(i * 1.564 + 51.516, 3 decimals)        // 32 items
// M8314AA (OOO):
ItemList[i] = format(75 - (31 - i) * 1.564, 3 decimals)     // Descending from 75
// M8314AA (CCC): Same formula as standard, but field renamed to "RP3(%)"
```

**Example (M8322CA default, 64 items):** `50.734, 51.516, 52.298, ... , 100.000`
**Example (M8314AA default, 32 items):** `51.516, 53.080, 54.644, ... , 100.000`

#### Rp1Var — RP1(%) / XP3(%)

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0900` | `Field0700` |
| Register | REG 0x09, bits [5:0] | REG 0x07, bits [5:0] |
| Bit width | 6 bits (64 options) | 6 bits (64 options) |
| Name changes | "RP1(%)" or "XP3(%)" | "RP1(%)" or "XP3(%)" |

```csharp
if (isOOO)
    Field.Name = "XP3(%)";
    ItemList[i] = format(100 - (63 - i) * 0.782, 3 decimals)
else
    Field.Name = "RP1(%)";
    ItemList[i] = format(i * 0.782, 3 decimals)
```

**Example (default, 64 items):** `0.000, 0.782, 1.564, ... , 49.266`
**Example (OOO, 64 items):** `50.734, 51.516, 52.298, ... , 100.000`

#### Rp2Var — RP2(%) / YP3(%)

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0A00` | `Field0800` |
| Register | REG 0x0A, bits [5:0] | REG 0x08, bits [5:0] |
| Bit width | 6 bits (64 options) | 6 bits (**63 options**) |
| Name changes | "RP2(%)" or "YP3(%)" | "RP2(%)" or "YP3(%)" |

```csharp
// Both chips: same formula
ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)

// Name change
if (isOOO) Field.Name = "YP3(%)";
else        Field.Name = "RP2(%)";
```

> **M8314AA**: RP2 uses 63 items (0-62) instead of 64 (0-63).

**Example (M8322CA, 64 items):** `50.734, 51.516, 52.298, ... , 100.000`
**Example (M8314AA, 63 items):** `50.734, 51.516, 52.298, ... , 99.218`

#### Xp1ModeVar — XP1 Shutdown Mode(%)

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0806` | `Field0806` |
| Register | REG 0x08, bits [7:6] | REG 0x08, bits [7:6] |
| Bit width | 2 bits (4 options) | 2 bits (4 options) |

**Standard modes (COO/CCO/COP/CCC):**

```csharp
double xp1Val = XP1_Field.NumericValue * 1.564;
Field0806.Field.ItemList = new List<object?>
{
    $"{xp1Val:F3}",                                        // Option 0: XP1 as-is
    $"{Math.Max(0, Math.Round(xp1Val - 3.125, 3)):F3}",   // Option 1: XP1 - 3.125
    $"{Math.Max(0, Math.Round(xp1Val - 6.25, 3)):F3}",    // Option 2: XP1 - 6.25
    $"{Math.Max(0, Math.Round(xp1Val - 9.375, 3)):F3}",   // Option 3: XP1 - 9.375
};
```

Each option subtracts a progressively larger offset from the current XP1 value: **0, 3.125, 6.25, 9.375**. Values are clamped to a minimum of 0.

**OOO mode — M8322CA only** uses a fixed custom descending list:

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 7.82 |
| 1 | 4.695 |
| 2 | 1.57 |
| 3 | 0 |

> **M8314AA**: OOO mode uses the **same dynamic XP1-based list** as standard modes (no special fixed list).

### 7.3 RPM Setting Dropdowns

> **FG Ratio 完整參考**（SO Type 對照表、Online 轉速公式、各模式 Ratio 來源、Save File 規則）：參見 [M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md)

RPM dropdowns use `List<ComboBoxDataModel>` with `SelectedValue`/`SelectedValuePath` binding instead of `ItemList`.

#### FG Ratio

| Property | M8322CA | M8314AA |
|---|---|---|
| ViewModel field | `Field0B02` | `Field0900` |
| Register | REG 0x0B, bits [7:2] | REG 0x09, bits [5:0] |
| Bit width | 6 bits (64 entries) | 6 bits (64 entries) |

Both chips always use `soValue = 4` (fixed).

```csharp
decimal soValue = 4;
var rawTable = new List<ComboBoxDataModel>();
for (uint i = 0; i < 64; i++)
{
    if (i == 0x00 || i == 0x20)
        rawTable.Add(new ComboBoxDataModel(i, null));              // null entries (filtered out)
    else if (i < 0x20)
        rawTable.Add(new ComboBoxDataModel(i,
            Math.Round(30690m * i * 4 / 31m / soValue, 1)));       // ascending formula
    else
        rawTable.Add(new ComboBoxDataModel(i,
            Math.Round(30690m * 4 / (i - 0x20) / soValue, 1)));   // inverse formula
}

var sortedTable = rawTable
    .Where(x => x.Value != null)
    .OrderBy(x => Convert.ToDecimal(x.Value))
    .ToList();
```

Key points:
- Register values `0x00` and `0x20` produce null entries and are excluded
- For `i < 0x20`: RPM grows linearly (ascending)
- For `i >= 0x20` (excluding `0x20`): RPM is inversely proportional
- Final list has **62 entries** (64 - 2 nulls), sorted by RPM value ascending

#### Close Loop RPM (閉環轉速) — M8322CA

| Property | Detail |
|---|---|
| ViewModel property | `RpmSettingCloseLoop` |
| Selection property | `RpmSettingCloseLoopSelectedIndex` (type: `uint?`, defined in `M8322ViewModelBase`) |
| Data source | `sortedTable` (from `UpdateFgRatioList()`) |
| Visibility | Hidden when mode is OOO (index 2) |

#### Open Loop RPM (開環轉速) — M8314AA

| Property | Detail |
|---|---|
| ViewModel property | `RpmSettingOpenLoop` |
| Selection property | `RpmSettingOpenLoopSelectedIndex` (type: `uint?`) |
| Data source | `sortedTable` (from `UpdateFgRatioList()`) |

FG Ratio Register Write-back: When the user selects an RPM value, the selected index writes to the FG Ratio register.

#### RPM Setting Auto-Assignment by Mode

When the speed profile changes, `AutoAssignRpmSelections(mode)` validates and auto-assigns selections. Both dropdowns are **always** defaulted to the max RPM (last item in sorted list) when unselected (`null` or `0`), regardless of mode.

| Mode | M8322CA | M8314AA |
|:---|:---|:---|
| COO | CloseLoop defaults to max; OpenLoop synced to CloseLoop | CloseLoop defaults to max; OpenLoop synced to CloseLoop |
| CCO | Both default to max (independent) | Both default to max (independent) |
| COP | CloseLoop defaults to max; OpenLoop synced to CloseLoop | — |
| CCC | — | CloseLoop defaults to max; OpenLoop synced to CloseLoop |
| OOO | Both default to max (independent) | Both default to max (independent) |

### 7.4 Update Triggers

#### M8322CA — Managed by `OnFieldPropertyChanged()` in `M8322caViewModel`:

| Trigger Field(s) | Action | Guard Flag |
|---|---|---|
| `Field0500` (mode) or `Field0502` (XP1) | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0900` (RP1) or `Field0A00` (RP2) or `Field0B02` (FG Ratio) | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0502`/`Field0600`/`Field0700`/`Field0800`/`Field0900`/`Field0A00`/`Field0604`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0400` (SO Type, REG 0x04) | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

#### M8314AA — Managed by `OnSpeedCurveFieldPropertyChanged()` in `M8314aaViewModel`:

| Trigger Field(s) | Action | Guard Flag |
|---|---|---|
| `Field0400` (mode) or `Field0303` (XP1) | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0700` (RP1) or `Field0800` (RP2) or `Field0900` (FG Ratio) | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0303`/`Field0402`/`Field0500`/`Field0600`/`Field0700`/`Field0800`/`Field0406`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0300` (SO Type, REG 0x03) | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

All throttled methods use `Dispatcher.BeginInvoke` at `DispatcherPriority.DataBind` to merge multiple changes in the same cycle.

---

## 8. Startup Behavior Visualization

起轉行為由 XP1 Min Mode 控制（M8322CA: `Field0604` 0x06[4]；M8314AA: `Field0406` 0x04[6]）。

### 8.1 Shutdown 模式（Min Mode = 0）

輸出 Duty 從 0% 開始，達到閾值後跳變。

#### Case 1: XP1 Shutdown Mode (%) ≠ 0

```
          Output Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 │-------•
          │       │
          │       │ ← 垂直跳變
     0% ──┼───────•────────────────── Input Duty (%)
          0    XP1Mode
```

- **起轉點** = XP1 Shutdown Mode (%) + 1.2
- **停轉點** = XP1 Shutdown Mode (%)

#### Case 2: XP1 Shutdown Mode (%) = 0, XP1 ≠ 0 (COO/COP only)

```
          Output Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 │-------•
          │
     0% ──•────────────────────────── Input Duty (%)
          0
```

- **起轉點** = 0
- 從原點直接線性上升至 (XP1, RP1)

#### Case 3: XP1 Shutdown Mode (%) = 0, XP1 = 0 (COO/COP only)

- **起轉點** = 0
- **Close loop → Open loop** = 0

### 8.2 Min 模式（Min Mode = 1）

輸出 Duty 從最低轉速（RP1 或 YP1）開始，保持水平至 XP1。

```
          Output Duty (%)
          │
          │                    ╱ (XP2, YP2)
          │                  ╱
          │        (XP1,YP1)╱
  RP1/YP1 •════════•
          │
          │
     0% ──┼────────────────────────── Input Duty (%)
          0       XP1
```

- **起轉點** = 0（馬達從 0% 輸入即以最低轉速運轉）

---

## 9. Troubleshooting & Resolved Issues

### 9.1 UI Scaling / Auto-Fit Fix (2026-01-13)

*   **問題：** 在 `GenericChipFamilyView` 中，M8322ca 的子頁面出現內部捲軸，內容無法隨視窗大小自動縮放。
*   **解決方案：** 在所有 M8322ca 子控制項中將 `ListBox` 的 `Padding` 設為 0，並禁用捲軸：`ScrollViewer.HorizontalScrollBarVisibility="Disabled"` 與 `VerticalScrollBarVisibility="Disabled"`。
*   **結果：** 外層 `Viewbox` 正確接管縮放，UI 完美適應容器空間。

### 9.2 Field Resizing — CanvasFieldTemplate Viewbox Removal

*   **問題：** XP1, XP2, XP3, YP1, YP2, YP3 等欄位在 UI 上比其他物件大很多。
*   **根本原因：** `CanvasFieldTemplate` 內部的 `<Viewbox Stretch="Fill">` 強制拉伸至 220x40 容器。
*   **解決方案：** 移除 `CanvasFieldTemplate` 中的 `Viewbox`，讓欄位控制項恢復自然尺寸。

### 9.3 Layout Structure Optimization — Grid Removal

*   **動作：** 移除所有速度曲線 XAML 中的 `<Grid x:Name="MainGrid" ...>` 包裹層。
*   **優化：** 將尺寸 (`Width=1000`, `Height=700`) 與背景色直接移至 `CanvasListBox`，減少視覺樹深度。
*   **後端同步：** 更新 `.xaml.cs` 中的 `ExportLayout()` 方法，改為引用 `CanvasListBox`。

### 9.4 RPM Limit ItemList Missing — JSON Options Fix

*   **問題：** `RPM Limit` (REG0B[0]) 與 `RPM Limit Latch` (REG01[4]) 在 COP 模式顯示為 CheckBox 而非 ComboBox。
*   **根本原因 (2026-01-14)：** M8322CA 的 JSON 中 REG0B[0] 欄位缺少 `options` 屬性。
*   **修復：** 在 `chips/MXXXX.json` 中補齊 `options` 定義，移除 ViewModel 和 XAML 中的臨時修補代碼。

### 9.5 Layout Alignment — Unified Coordinates

統一四大模式的座標以確保切換時視覺一致。詳見 [Appendix B](#appendix-b-unified-coordinate-reference)。

### 9.6 COO/OOO/Interaction Fixes (2026-01-09)

*   **COO Mode**: 隱藏 RP2，將 YP1 重命名為 'Min. Duty(%)'，啟用右側 RPM Y 軸。
*   **OOO Mode**: 修正 XP2 反轉公式 (Base 75%)，實作 XP1 Shutdown 自訂列表 `{7.82, 4.695, 1.57, 0}`，變更線型為 Dashed。
*   **ComboBox Bug**: 解決 Engineering Mode 下 ComboBox 無法點擊問題（拖曳層攔截事件），新增 `IsInteractive` 判定。
*   **RPM Sync**: 修正 Close Loop Speed ComboBox 未觸發 RPM 顯示更新的問題。

### 9.7 Close Loop Point Bug Fix (2026-02-17)

*   **問題：** 在 Shutdown 模式中，當 `xp1ModeVal == 0` 時，曲線缺少從 `(0,0)` 到 `(xp1ModeVal, rp1/yp1)` 的垂直跳變點。
*   **根本原因：** `(xp1ModeVal, rp1/yp1)` 點被放置在 `if (xp1ModeVal > 0)` 條件塊內部，導致 `xp1ModeVal == 0` 時該點被跳過。
*   **修復：** 將該點移到 `if` 塊外部，確保在所有 Shutdown 情境下都包含此點。
*   **影響範圍：** M8322CA 和 M8314AA 的 COO、CCO、COP/CCC、OOO 四個模式的 code-behind 繪圖邏輯。

### 9.8 Header Bar Overflow — Viewbox Wrapping (2026-02-17)

*   **問題：** Speed Curve tab 的 header bar（Speed Curve、SO Type、開環轉速、FG Ratio、Cursor）在視窗寬度較窄時會溢出並被裁剪，尤其在 BackDoor/Engineering Mode 下 FG Ratio 可見時。
*   **解決方案：** 將 header `StackPanel` 包裹在 `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">` 中，使 header 內容隨可用寬度等比縮放。
*   **影響範圍：** `M8322caUserControl.xaml` 和 `M8314aaUserControl.xaml` 的 Speed Curve tab header。
*   **行為：** 視窗變窄時 header 等比縮小，變寬時等比放大，`HorizontalAlignment="Left"` 確保左對齊。

### 9.9 RPM Dropdown Empty on Initial Load (2026-02-17)

*   **問題：** M8314AA 和 M8322CA 的速度曲線 RPM 下拉選單（開環轉速/閉環轉速）在初始載入時顯示為空白，使用者必須手動選擇。
*   **根本原因（M8314AA）：** `InitializeDynamicBindingsAsync()` 中的初始化順序錯誤 — `UpdateSpeedCurveLists()` 在 `UpdateFgRatioList()` **之前**被呼叫，導致 `AutoAssignRpmSelections()` 執行時 RPM 列表尚未建立。
*   **根本原因（M8322CA）：** `AutoAssignRpmSelections()` 只針對當前模式設定對應的下拉選單，未預先設定另一個下拉選單的預設值。
*   **修復：**
    1.  M8314AA：交換初始化順序，先呼叫 `UpdateFgRatioList()` 再呼叫 `UpdateSpeedCurveLists()`
    2.  M8314AA + M8322CA：簡化 `AutoAssignRpmSelections()`，在模式判斷前先統一為兩個下拉選單設定預設值（最大 RPM）
*   **影響範圍：** `ViewModels/M8314aaViewModel.cs`、`ViewModels/M8322caViewModel.cs`

### 9.10 COP Overhaul — Split Curve (2026-02-17)

*   **問題：** COP 模式原為單一實線曲線，無參考線，RPM Limit 使用 `HorizontalLine`。
*   **修復：** 完全重寫 COP 繪圖邏輯，對齊 COO/CCO 架構：
    *   Close Loop（綠色實線）+ Open Loop（綠色虛線）分離繪製
    *   RPM Limit 改用 Scatter 繪製
    *   新增 DeepSkyBlue dashed 參考線（XP1/YP1, XP2/YP2, 100/100 + RP1 全寬）
    *   新增綠色實線 Overlay 段防止參考線遮蓋曲線
    *   Status Box 加入 `RunStopPointPanel`、`Open2ClosePointPanel` 可見性切換
    *   Min. Duty(%) 改為唯讀 TextBox，YP1(%) 獨立顯示
    *   底部橫排佈局對齊 COO/CCO
*   **XAML 變更：** 所有控制項重新定位，座標已更新至 Appendix B。

### 9.11 OOO Speed Curve Point Order Validation (2026-02-17)

*   **需求：** OOO 模式的 XP/YP 值必須遵循遞增順序：XP3 > XP2 > XP1，YP3 > YP2 > YP1。若違反此規則，應通知使用者。
*   **實作：**
    1.  在 `M8322caViewModel` 和 `M8314aaViewModel` 新增 `OooSpeedCurveWarning` 屬性（`[ObservableProperty]`）
    2.  在兩個 `SpeedCurveOooControl.xaml.cs` 的 `DrawSpeedCurve()` 中，計算 XP/YP 後驗證順序
    3.  違規時設定警告訊息（含具體違規值），合規時清除
    4.  非 OOO 模式切換時在 `UpdateSpeedCurveLists()` 清除警告
*   **UI 元素：** 橘色 TextBlock（`#FFF3E0` 背景、`#E65100` 文字），Canvas 右下角 (540, 534.8)，400×80
*   **多語系支援：** `SpeedCurve_OooOrderRule` 資源鍵（en-US / zh-TW / zh-CN）
*   **影響範圍：** M8322CA 和 M8314AA 的 OOO 速度曲線控制項

### 9.12 M8314AA CCC/COO/CCO Order Validation (2026-02-23)

*   **需求：** M8314AA 的 CCC、COO、CCO 模式各自有 XP/RP/YP 順序驗證，與 OOO 類似的橘色警告機制。
*   **CCC**: 驗證 XP2 ≥ XP1, RP3 ≥ RP2 ≥ RP1（`CccSpeedCurveWarning`）
*   **COO**: 驗證 YP2 ≥ YP1 ≥ RP1 及 XP 順序（`CooSpeedCurveWarning`）
*   **CCO**: 驗證 YP2 ≥ RP2 ≥ YP1 ≥ RP1 及 XP 順序（`CcoSpeedCurveWarning`）
*   **影響範圍：** `M8314aaViewModel.cs` 及對應的 `Views/M8314aa/SpeedCurve*Control.xaml.cs`

---

## Appendix A: Performance Optimization History

### A.1 Problem Statement

**症狀**: 切換速度曲線配置 (COO/CCO/COP/OOO) 時，應用程式長時間無回應 (2-5秒)

**根本原因**: `M8322caUserControl.xaml` 使用 DataTrigger 動態創建 UserControl，每次切換時會同步創建新實例並初始化 ScottPlot（最重的同步操作）

### A.2 Three-Phase Optimization Timeline

#### Phase 1: Async Rendering (Initial)

- 將 `SpeedCurvePlot.Refresh()` 改為 `Dispatcher.BeginInvoke` + `DispatcherPriority.Background`
- 引入 `_isInitialized` 旗標與 `_isDrawing` 互斥鎖
- 將首次繪圖延遲到 `DispatcherPriority.Loaded`
- **結果**: 停頓感降低但仍有改善空間

#### Phase 2: Async DataContextChanged (Correction)

- `OnDataContextChanged` 中的 `DrawSpeedCurve()` 仍為同步執行
- 改為 `Dispatcher.BeginInvoke(..., DispatcherPriority.Loaded)` 延遲執行
- 影響所有速度曲線控制項（M8322CA 和 M8314AA）
- **結果**: 仍有長時間無回應，因控制項創建本身是同步的

#### Phase 3: Pre-create + Visibility Switching (Final Solution)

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

> Both `M8322caUserControl.xaml` and `M8314aaUserControl.xaml` use this same pre-create + Visibility pattern.

### A.3 Performance Metrics

| 指標 | 修改前 (動態創建) | 修改後 (Visibility 切換) | 改善幅度 |
|-----|-----------------|----------------------|---------|
| 首次載入時間 | ~1.5 秒 | ~3.5 秒 | -2 秒 (初始化 4 個控制項) |
| 首次切換延遲 | 2-5 秒 (無回應) | < 100 ms | **95%+** |
| 後續切換延遲 | 1-3 秒 (每次創建) | < 100 ms | **90%+** |
| 切換時 CPU | 80-100% | < 5% | **95%** |
| 記憶體使用 | 基準 | +4-6 MB | 增加 (可接受) |

### A.4 Async Rendering Principles

```csharp
// 原則 1: Refresh() 使用 Background 優先級
Dispatcher.BeginInvoke(() => SpeedCurvePlot.Refresh(), DispatcherPriority.Background);

// 原則 2: OnDataContextChanged 使用 Loaded 優先級延遲
Dispatcher.BeginInvoke(() => DrawSpeedCurve(), DispatcherPriority.Loaded);

// 原則 3: 防護機制避免重複繪圖
if (!_isInitialized || _isDrawing) return;
```

### A.5 Modified Files

**M8322CA:**
1. **Converters/VisibilityConverters.cs** — 新增 `NumericEqualityToVisibilityConverter`
2. **Resources/Converters.xaml** — 註冊 Converter
3. **Views/M8322caUserControl.xaml** — 核心架構變更
4. **Views/M8322ca/SpeedCurveCooControl.xaml.cs** — OnDataContextChanged 優化
5. **Views/M8322ca/SpeedCurveCcoControl.xaml.cs** — OnDataContextChanged 優化
6. **Views/M8322ca/SpeedCurveCopControl.xaml.cs** — OnDataContextChanged 優化
7. **Views/M8322ca/SpeedCurveOooControl.xaml.cs** — OnDataContextChanged 優化

**M8314AA:**
8. **Views/M8314aaUserControl.xaml** — Same pre-create + Visibility pattern
9. **Views/M8314aa/SpeedCurveCooControl.xaml.cs** — OnDataContextChanged 優化
10. **Views/M8314aa/SpeedCurveCcoControl.xaml.cs** — OnDataContextChanged 優化
11. **Views/M8314aa/SpeedCurveCccControl.xaml.cs** — OnDataContextChanged 優化
12. **Views/M8314aa/SpeedCurveOooControl.xaml.cs** — OnDataContextChanged 優化

---

## Appendix B: Unified Coordinate Reference

統一各模式佈局座標以確保模式切換時的視覺一致性。

### M8322CA — COO / CCO / COP / OOO

COO、CCO、COP 模式均採用底部四欄橫排佈局（XP1 Shutdown/Min → XP1 Shutdown mode → XP1 → XP2）。

| 元件 | COO | CCO | COP | OOO |
| :--- | :--- | :--- | :--- | :--- |
| **圖表 (Plot)** | `250, 15` (680x450) | `250, 15` (680x450) | `250, 15` (680x450) | `250, 15` (680x450) |
| **高位 (YP2/YP3)** | `10, 25` | `10, 25` | `12.8, 14.1` | `10, 25` |
| **RP2 Field** | — | `10, 57` | `8.6, 56.3` | — |
| **RP2 RPM** | — | `10, 89` | `10, 91.5` | — |
| **RPM Limit (B00)** | — | — | `11.4, 126.8` | — |
| **RPM Limit Latch (B0104)** | — | — | `11.4, 163.2` | — |
| **閉環轉速** | `11.4, 191.5` | `12.4, 215.8` | `10, 215` | — |
| **Min. Duty(%)** | `10, 300` | `13.6, 300.3` | `10, 300` | — |
| **YP1 (%)** | `10, 340` | `12.4, 337.8` | `10, 340` | `10, 380` |
| **RP1 Field** | `10, 380` | `14.7, 377.3` | `10, 380` | — |
| **RP1 RPM** | `10, 420` | `13.6, 411.5` | `10, 420` | — |
| **XP1 Shutdown/Min** | `10, 479.6` | `14.7, 466.3` | `8.6, 474.7` | `17.1, 440.8` |
| **XP1 Shutdown mode(%)** | `242, 481.3` | `257.8, 469` | `249.2, 472.9` | `15.7, 482.6` |
| **XP1 (%)** | `474.9, 483.2` | `481.2, 467.8` | `477.8, 469.9` | `250, 482` |
| **XP2 (%)** | `705.7, 482` | `707.9, 466.7` | `709.9, 471.1` | `485, 482` |
| **XP3 (%)** | — | — | — | `720, 482` |
| **順序警告 (Order Warning)** | — | — | — | `540, 534.8` (400x80) |
| **狀態欄 (Status Box)** | `10, 550` (520x80) | `10, 515` (520x80) | `8.6, 527` (520x80) | `12.8, 534.8` (520x80) |

> **Canvas Size**: COO `1000x700`, CCO `1000x610`, COP `1000x700`, OOO `960x620`
>
> **XP1 Shutdown mode(%) 行為**: 在 Minimum 模式下使用 `IsEnabled = false`（停用/灰顯），不再隱藏（`Visibility.Collapsed`）。適用於所有模式。

### M8314AA — CCC Layout

CCC mode uses a simplified layout with no XP1 Shutdown/Min controls. The fixed SD Duty = 6.3% start segment is hardcoded.

| 元件 | CCC |
| :--- | :--- |
| **圖表 (Plot)** | Similar to COO layout (680x450) |
| **RP3(%) (Field0600)** | Left sidebar |
| **RP2(%) (Field0800)** | Left sidebar |
| **RP1(%) (Field0700)** | Left sidebar |
| **XP1(%) (Field0303)** | Bottom row |
| **XP2(%) (Field0402)** | Bottom row |
| **順序警告 (CCC Order Warning)** | Bottom-right (similar to OOO warning) |
| **狀態欄 (Status Box)** | Bottom-left |

> M8314AA COO/CCO/OOO layouts follow the same general pattern as M8322CA but with M8314AA-specific field bindings (Field0303 for XP1, Field0402 for XP2, etc.).

---

*Consolidated: 2026-02-16 | Updated: 2026-02-23 (added Online Test Ratio behavior table from FG Ratio Reference)*
*See also: [M8322CA_SPEED_CURVE_BACKEND.md](M8322CA_SPEED_CURVE_BACKEND.md) for register logic, formulas, and plotting algorithms*
*See also: [M83XX_FG_Ratio_Reference.md](M83XX_FG_Ratio_Reference.md) for FG Ratio tables, SO Type mapping, and Online RPM formulas*
