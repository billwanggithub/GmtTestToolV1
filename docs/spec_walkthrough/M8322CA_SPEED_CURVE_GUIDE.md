# M8322CA Speed Curve — Frontend / GUI Guide

本文件為 M8322CA 速度曲線模組的**前端 UI 開發者指南**，涵蓋 UI 架構、XAML 佈局規則、Canvas 拖曳系統、下拉選單規格、座標參考與效能優化。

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

---

## Table of Contents

1. [Overview](#1-overview)
2. [Four-Mode Overview & Comparison](#2-four-mode-overview--comparison)
3. [UI Architecture (Draggable Canvas)](#3-ui-architecture-draggable-canvas)
4. [XAML Layout Rules](#4-xaml-layout-rules)
5. [Drag & Resize Interaction](#5-drag--resize-interaction)
6. [Dropdown Specifications](#6-dropdown-specifications)
7. [Startup Behavior Visualization](#7-startup-behavior-visualization)
8. [Troubleshooting & Resolved Issues](#8-troubleshooting--resolved-issues)
9. [Appendix A: Performance Optimization History](#appendix-a-performance-optimization-history)
10. [Appendix B: Four-Mode Unified Coordinate Reference](#appendix-b-four-mode-unified-coordinate-reference)

---

## 1. Overview

This document serves as the definitive frontend reference for the **M8322CA Speed Curve** module. It covers the UI implementation using the "Draggable Canvas" pattern, dropdown specifications, and performance optimization.

### Core Goals
1.  **Exact UI Fidelity**: Replicate reference design layouts for 4 speed profiles (COO, CCO, COP, OOO).
2.  **Runtime Flexibility**: Allow UI elements to be repositioned via drag-and-drop.
3.  **Complex Logic**: Handle intricate dependencies between registers (e.g., OOO mode remapping RP1 to XP3).
4.  **Real-time Visualization**: Plot the speed curve dynamically using ScottPlot 5.

---

## 2. Four-Mode Overview & Comparison

Speed Curve Mode 由暫存器 `0x05[0:1]`（`Field0500`）控制：

| 模式值 | 名稱 | 全稱 | 曲線特徵 | 繪圖線型 |
|:---:|:---:|:---|:---|:---:|
| 0 | **COO** | Close-Open-Open | 3 點曲線（XP1, XP2），RP1 為 Min Duty | 實線 |
| 1 | **CCO** | Close-Close-Open | 含 RP2 中間轉換點，XP2 處垂直跳變 | 實線 |
| 2 | **OOO** | Open-Open-Open | 4 點曲線，RP1→XP3 / RP2→YP3 重新映射 | **虛線** |
| 3 | **COP** | Close-Open-Protection | 同 COO 架構 + 橘色 RPM Limit 線 (Protect Level) | 實線+虛線+橘線 |

### Mode Differences Quick Comparison

| 特性 | COO | CCO | OOO | COP |
|:---|:---:|:---:|:---:|:---:|
| 曲線控制點數 | 2 (XP1, XP2) | 2 (XP1, XP2) | 3 (XP1, XP2, XP3) | 2 (XP1, XP2) |
| RP1 用途 | Min Duty | Start Level | → XP3（重映射） | Min Duty |
| RP2 用途 | RPM 計算 | 中間 Level | → YP3（重映射） | RPM Limit 線 |
| YP1 標籤 | Min. Duty(%) | YP1(%) | YP1(%) | Min. Duty(%) |
| 右側 Y 軸（RPM） | 有 | 有 | 無 | 有 |
| XP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 |
| YP2 公式 | 標準 | 標準 | **反轉（Base 75）** | 標準 |
| XP1 Shutdown 列表 | 標準 | 標準 | **自訂遞減** | 標準 |

### Common Logic
*   **Plotting**: All curves theoretically start at `(0,0)`.
*   **Axes**:
    *   **X-Axis**: Input Duty Cycle (%).
    *   **Y-Axis (Left)**: Output Duty Cycle (%).
    *   **Y-Axis (Right)**: Output RPM (%) — Enabled for COO/CCO/COP only.

### Mode Specifics (UI Perspective)

#### A. COO (Close-Open-Open)
*   **Curve Structure**:
    *   **Close Loop (Solid green)**: Shutdown → `(0,0) → (xp1ModeVal,0) → (xp1ModeVal,RP1) → (XP1,RP1)` | Minimum → `(0,RP1) → (XP1,RP1)`
    *   **Open Loop (Dashed green)**: `(XP1,YP1) → (XP2,YP2) → (100,100)`
*   **Min. Duty(%)**: Calculated as `YP1(%) * 0.5`, displayed as a read-only TextBox (not a ComboBox). YP1(%) is shown separately using `CanvasFieldTemplate`.
*   **Reference Lines**: DeepSkyBlue dashed lines (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100 (horizontal from Y-axis to point, vertical from X-axis to point). RP1 horizontal reference line spans full chart width (0→100) connecting left and right Y-axes.
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode (`Field0604 == 1`). The control remains visible but non-interactive.
*   **Bottom Row Layout**: XP1 Shutdown/Min → XP1 Shutdown mode(%) → XP1(%) → XP2(%) horizontally.

#### B. CCO (Close-Close-Open)
*   **Curve**: `Start -> (XP1, RP1) -> (XP2, RP2) -> Jump -> (XP2, YP2) -> (100, 100)`
*   **Key Difference**: Vertical jump at XP2 (RP2 → YP2), representing close-to-open loop transition.
*   **Registers Used**: Adds `RP2` for intermediate close-loop control.
*   **Same bottom row horizontal layout as COO. XP1 Shutdown mode(%) disabled in Min mode.**

#### C. COP (Close-Open-Protection)
*   **Curve Structure**:
    *   **Close Loop (Solid green)**: Shutdown → `(0,0) → (xp1ModeVal,0) → (xp1ModeVal,RP1) → (XP1,RP1)` | Minimum → `(0,RP1) → (XP1,RP1)` — same as COO
    *   **Open Loop (Dashed green)**: `(XP1,YP1) → (XP2,YP2) → (100,100)` — same as COO
*   **RPM Limit**: Orange Scatter line at `Y = RP2` spanning full width `{0,100}/{rp2,rp2}` (changed from `Plot.Add.HorizontalLine` to Scatter for consistency).
*   **Min. Duty(%)**: Calculated as `YP1(%) * 0.5`, displayed as a read-only TextBox (not a ComboBox). YP1(%) is shown separately using `CanvasFieldTemplate` — same pattern as COO.
*   **Reference Lines**: DeepSkyBlue dashed lines (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100 (horizontal from Y-axis to point, vertical from X-axis to point). RP1 horizontal reference line spans full chart width (0→100) — same as COO.
*   **Status Box**: Has named panels (`RunStopPointPanel`, `Open2ClosePointPanel`) with code-behind visibility toggling — same logic as COO.
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode (`Field0604 == 1`).
*   **Bottom Row Layout**: XP1 Shutdown/Min → XP1 Shutdown mode(%) → XP1(%) → XP2(%) horizontally — same as COO/CCO.

#### Solid Overlay Lines (COO, CCO, COP)

All Close-loop modes draw green solid overlay segments **after** reference lines to prevent dashed DeepSkyBlue reference lines from visually covering the main curve. Common overlay segments:

1. **Vertical jump**: `(xp1ModeVal, 0)` → `(xp1ModeVal, rp1)` — non-Min mode only
2. **Horizontal segment**: `(xp1ModeVal, rp1)` → `(xp1, rp1)` — non-Min mode only
3. **Open↔Close transition vertical**: `(xp1, rp1)` → `(xp1, yp1)` — when `|rp1 - yp1| > 0.01`

CCO additionally draws:
4. **Diagonal overlay**: `(xp1, rp1)` → `(xp2, rp2)`
5. **Transition at xp2**: `(xp2, rp2)` → `(xp2, yp2)` — when `|rp2 - yp2| > 0.01`

> See [Backend Guide § 4.6](M8322CA_SPEED_CURVE_BACKEND.md#46-solid-overlay-technique) for full implementation details.

#### D. OOO (Open-Open-Open)
*   **Curve**: `Start -> (XP1, YP1) -> (XP2, YP2) -> (XP3, YP3) -> (100, 100)`
*   **Register Remapping**: RP1 → XP3, RP2 → YP3
*   **XP1 Shutdown List**: Uses custom descending list `{7.82, 4.695, 1.57, 0}`.
*   **Reference Lines**: DeepSkyBlue dashed lines from each control point (XP1-3/YP1-3 and endpoint 100/100) to both axes.
*   **Status Box**: Only shows 起轉點(%) and 停轉點(%). Close loop → Open(%) and Open loop → Close(%) are permanently hidden (OOO is pure Open Loop, no Close/Open transitions).
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode.
*   **Order Validation Warning**: An orange warning banner (`OooWarning_Container`, Canvas.Left=540, Canvas.Top=534.8, 400×80) appears in the bottom-right when XP/YP values violate the required ordering: **XP3 > XP2 > XP1** and **YP3 > YP2 > YP1**. The warning shows specific violations (e.g., "XP2(28.1) ≤ XP1(31.3)") and is driven by the `OooSpeedCurveWarning` ViewModel property. Uses `NotNullToVisibilityConverter` for auto-show/hide. Warning text is localized via `SpeedCurve_OooOrderRule` resource key. Also applies to M8314AA OOO control.

---

## 3. UI Architecture (Draggable Canvas)

### 3.1 Parent Container
*   **File**: `Views/M8322caUserControl.xaml`
*   **Role**: Orchestrator. Switches content based on `Field0500` (Speed Curve Mode).
*   **Header**: Contains global settings that persist across views, wrapped in `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">` for responsive scaling:
    *   **Speed Curve Mode** (`Field0500`)
    *   **SO Type** (`Field0400`)
    *   **開環轉速** (`M8322RpmSettingOpenLoop`)
    *   **FG Ratio** (`Field0B02`) — visible in BackDoor/Engineering Mode only
    *   **Cursor** — toggle + status text

### 3.2 Profile Views
Located in `Views/M8322ca/`. Each view corresponds to a specific Speed Curve Mode.

| View | Mode | Description |
| :--- | :--- | :--- |
| `SpeedCurveCooControl.xaml` | **COO** (Close-Open-Open) | Standard 3-point curve. Removed RP2 controls. |
| `SpeedCurveCcoControl.xaml` | **CCO** (Close-Close-Open) | Adds `RP2` setting for Close-Close transition. |
| `SpeedCurveCopControl.xaml` | **COP** (Close-Open-Protection) | Adds `RPM Limit` line and settings. |
| `SpeedCurveOooControl.xaml` | **OOO** (Open-Open-Open) | Uses unique `XP3`/`YP3` logic. Includes specific `XP1 Shutdown/Min` switch. |

### 3.3 Interaction Logic (Draggable vs Clickable)
*   **Container**: `ListBox` with `ItemsPanel` set to `Canvas`.
*   **Dragging**: Enabled in code-behind when `IsUserMode == false`.
*   **Conflict Resolution**: A helper method `IsInteractive(source)` prevents drag initiation when clicking on interactive controls like `ComboBox`, `TextBox`, `Button`, or `CheckBox`.

### 3.4 Canvas Layout Pattern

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

## 4. XAML Layout Rules

### 4.1 高度與尺寸規範
*   **統一高度**: 所有暫存器欄位物件 (Field) 與自定義顯示物件的容器初始高度均為 **40px**。
*   **例外項目**:
    *   **繪圖區 (WpfPlot)**: 尺寸由 XAML 獨立定義 (通常為 680x450)。
    *   **狀態彙整區 (Status Box)**: 高度設定為 **80px** (雙行佈局)。
*   **參考寬度**: 側邊欄位通常設定為 **220px**。
*   所有內部的 `TextBlock` 與 `TextBox` 必須設定 **`VerticalAlignment="Center"`**。

### 4.2 CanvasFieldTemplate (欄位物件範本)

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

### 4.3 RegisterTextBoxStyle

所有文字框應套用 **`RegisterTextBoxStyle`** 以消除 Padding 導致的微小高度偏差。

### 4.4 Implementation Patterns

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

## 5. Drag & Resize Interaction

### 5.1 Edit Mode
當 ViewModel 的 `IsEditMode` 為 True 時，`DraggableItemStyle` 觸發：
1.  顯示 **Orange 框線**與**背景色**。
2.  顯示右下角的 **ResizeThumb**。
3.  允許在畫布上拖拽 `ListBoxItem` 調整 `Canvas.Left/Top`。

### 5.2 Drag Logic (Code-Behind)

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

### 5.3 Scale Compensation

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

### 5.4 Layout Export

視圖應實作 `ExportLayout()` 方法，遍歷 `CanvasListBox.Items`，讀取每個項目的 `Canvas.Left`, `Canvas.Top`, `Width`, `Height`，產生對應的 XAML 標籤字串供開發者貼回 XAML 檔案。

---

## 6. Dropdown Specifications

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

### 6.1 Common Patterns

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

### 6.2 Speed Curve Dropdowns

All of the following dropdowns are rebuilt together inside `UpdateSpeedCurveLists()`, which is guarded by a `_isUpdatingSpeedCurveLists` re-entry flag to prevent recursion.

#### Xp1Var — XP1(%)

| Property | Detail |
|---|---|
| ViewModel field | `Field0502` |
| Register | REG 0x05, bits [7:2] |
| Bit width | 6 bits (64 options) |
| ItemList type | Dynamic |

```csharp
// Initialized only if ItemList is null/empty
Field0502.Field.ItemList = Enumerable.Range(0, 32)
    .Select(i => (object?)FormattableString.Invariant($"{i * 1.564:F3}"))
    .ToList();
```

> Note: Despite 6 bits in the register, the current implementation generates 32 items (5-bit range).

**Example (32 items):** `0.000, 1.564, 3.128, 4.692, ... , 48.484`

#### Xp2Var — XP2(%)

| Property | Detail |
|---|---|
| ViewModel field | `Field0600` |
| Register | REG 0x06, bits [3:0] |
| Bit width | 4 bits (16 options) |
| ItemList type | Dynamic, mode-dependent |

```csharp
if (isOOO)  // mode == 2 && chip contains "m8322c"
    ItemList[i] = format(75 - (15 - i) * 3.128, 3 decimals)   // Base 75
else
    ItemList[i] = format(i * 3.128 + 53.08, 3 decimals)       // Base 53.08
```

**Example (default, 16 items):** `53.080, 56.208, 59.336, ... , 100.000`
**Example (OOO + M8322C, 16 items):** `28.080, 31.208, 34.336, ... , 75.000`

#### Yp1Var — YP1(%)

| Property | Detail |
|---|---|
| ViewModel field | `Field0700` |
| Register | REG 0x07, bits [5:0] |
| Bit width | 6 bits (64 options) |
| ItemList type | Dynamic |

```csharp
ItemList[i] = format(i * 0.782, 3 decimals)   // 64 items
```

**Example (64 items):** `0.000, 0.782, 1.564, 2.346, ... , 49.266`

#### Yp2Var — YP2(%)

| Property | Detail |
|---|---|
| ViewModel field | `Field0800` |
| Register | REG 0x08, bits [5:0] |
| Bit width | 6 bits (64 options) |
| ItemList type | Dynamic, mode-dependent |

```csharp
if (isOOO)  // mode == 2 && chip contains "m8322c"
    ItemList[i] = format(75 - (63 - i) * 0.782, 3 decimals)   // Descending from 75
else
    ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)      // Ascending from 50.734
```

**Example (default, 64 items):** `50.734, 51.516, 52.298, ... , 100.000`
**Example (OOO + M8322C, 64 items):** `25.734, 26.516, 27.298, ... , 75.000`

#### Rp1Var — RP1(%) / XP3(%)

| Property | Detail |
|---|---|
| ViewModel field | `Field0900` |
| Register | REG 0x09, bits [5:0] |
| Bit width | 6 bits (64 options) |
| ItemList type | Dynamic, mode-dependent |
| Name changes | "RP1(%)" or "XP3(%)" depending on mode |

```csharp
if (isOOO)  // mode == 2 && chip contains "m8322c"
    Field0900.Field.Name = "XP3(%)";
    ItemList[i] = format(100 - (63 - i) * 0.782, 3 decimals)
else
    Field0900.Field.Name = "RP1(%)";
    ItemList[i] = format(i * 0.782, 3 decimals)
```

**Example (default, 64 items):** `0.000, 0.782, 1.564, ... , 49.266`
**Example (OOO + M8322C, 64 items):** `50.734, 51.516, 52.298, ... , 100.000`

#### Rp2Var — RP2(%) / YP3(%)

| Property | Detail |
|---|---|
| ViewModel field | `Field0A00` |
| Register | REG 0x0A, bits [5:0] |
| Bit width | 6 bits (64 options) |
| ItemList type | Dynamic |
| Name changes | "RP2(%)" or "YP3(%)" depending on mode |

```csharp
// Formula same for all modes
ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)   // 64 items

// Name change only
if (isOOO) Field0A00.Field.Name = "YP3(%)";
else        Field0A00.Field.Name = "RP2(%)";
```

**Example (64 items):** `50.734, 51.516, 52.298, ... , 100.000`

#### Xp1ModeVar — XP1 Shutdown Mode(%)

| Property | Detail |
|---|---|
| ViewModel field | `Field0806` |
| Register | REG 0x08, bits [7:6] |
| Bit width | 2 bits (4 options) |
| ItemList type | Dynamic, depends on XP1 value |

**Standard modes (COO/CCO/COP):**

```csharp
double xp1Val = Field0502.Field.NumericValue * 1.564;
Field0806.Field.ItemList = new List<object?>
{
    $"{xp1Val:F3}",                                        // Option 0: XP1 as-is
    $"{Math.Max(0, Math.Round(xp1Val - 3.125, 3)):F3}",   // Option 1: XP1 - 3.125
    $"{Math.Max(0, Math.Round(xp1Val - 6.25, 3)):F3}",    // Option 2: XP1 - 6.25
    $"{Math.Max(0, Math.Round(xp1Val - 9.375, 3)):F3}",   // Option 3: XP1 - 9.375
};
```

Each option subtracts a progressively larger offset from the current XP1 value: **0, 3.125, 6.25, 9.375**. Values are clamped to a minimum of 0.

**OOO mode** uses a fixed custom descending list:

| 暫存器值 | 百分比 (%) |
|:---:|:---:|
| 0 | 7.82 |
| 1 | 4.695 |
| 2 | 1.57 |
| 3 | 0 |

### 6.3 RPM Setting Dropdowns

RPM dropdowns use `List<ComboBoxDataModel>` with `SelectedValue`/`SelectedValuePath` binding instead of `ItemList`.

#### FG Ratio — Field0B02

| Property | Detail |
|---|---|
| ViewModel field | `Field0B02` |
| Register | REG 0x0B, bits [7:2] |
| Bit width | 6 bits (64 entries) |
| List type | ComboBoxList (computed from FG Ratio table) |

M8322CA always uses `soValue = 4` (only M8322BA uses dynamic SO Type lookup).

```csharp
decimal soValue = 4;   // M8322CA: fixed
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

// Filtered and sorted for display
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

#### Close Loop RPM (閉環轉速)

| Property | Detail |
|---|---|
| ViewModel property | `RpmSettingCloseLoop` |
| Selection property | `RpmSettingCloseLoopSelectedIndex` (type: `uint?`, defined in `M8322ViewModelBase`) |
| Data source | `sortedTable` (from `UpdateFgRatioList()`) |
| Visibility | Hidden when mode is OOO (index 2) |

FG Ratio Register Write-back: When the user selects a Close Loop RPM value, `Field0B02.Field.NumericValue = selectedIdx.Value` (only when mode is not OOO).

#### Open Loop RPM (開環轉速)

| Property | Detail |
|---|---|
| ViewModel property | `RpmSettingOpenLoop` |
| Selection property | `RpmSettingOpenLoopSelectedIndex` (type: `uint?`, defined in `M8322ViewModelBase`) |
| Data source | `sortedTable` (from `UpdateFgRatioList()`) |
| Visibility | Currently commented out in XAML |

FG Ratio Register Write-back: When the user selects an Open Loop RPM value, `Field0B02.Field.NumericValue = selectedIdx.Value` (only when mode is OOO).

#### RPM Setting Auto-Assignment by Mode

When the speed profile changes, `AutoAssignRpmSelections(mode)` validates and auto-assigns selections. Both dropdowns are **always** defaulted to the max RPM (last item in sorted list) when unselected (`null` or `0`), regardless of mode. Mode-specific logic then applies afterward:

| Mode | Close Loop | Open Loop |
|:---|:---|:---|
| COO / COP | Defaults to highest RPM | Synced to Close Loop value |
| CCO | Defaults to highest RPM | Defaults to highest RPM (independent) |
| OOO | Defaults to highest RPM | Defaults to highest RPM (independent) |

```csharp
// 確保兩個下拉選單都有預設值（最大 RPM）
if (RpmSettingCloseLoopSelectedIndex == null || RpmSettingCloseLoopSelectedIndex == 0)
    RpmSettingCloseLoopSelectedIndex = lastIndex;
if (RpmSettingOpenLoopSelectedIndex == null || RpmSettingOpenLoopSelectedIndex == 0)
    RpmSettingOpenLoopSelectedIndex = lastIndex;

// 模式特定邏輯：COO/COP 模式下開環跟隨閉環
switch (mode)
{
    case 0: // COO
    case 3: // COP
        RpmSettingOpenLoopSelectedIndex = RpmSettingCloseLoopSelectedIndex;
        break;
}
```

### 6.4 Update Triggers

Managed by `OnFieldPropertyChanged()` in `M8322caViewModel`:

| Trigger Field(s) | Action | Guard Flag |
|---|---|---|
| `Field0500` (mode) or `Field0502` (XP1) | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0900` (RP1) or `Field0A00` (RP2) or `Field0B02` (FG Ratio) | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0502`/`Field0600`/`Field0700`/`Field0800`/`Field0900`/`Field0A00`/`Field0604`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0400` (SO Type, REG 0x04) | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

All throttled methods use `Dispatcher.BeginInvoke` at `DispatcherPriority.DataBind` to merge multiple changes in the same cycle.

---

## 7. Startup Behavior Visualization

起轉行為由 `Field0604`（XP1 Min Mode，0x06[4]）控制。

### 7.1 Shutdown 模式（Field0604 = 0）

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

### 7.2 Min 模式（Field0604 = 1）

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

## 8. Troubleshooting & Resolved Issues

### 8.1 UI Scaling / Auto-Fit Fix (2026-01-13)

*   **問題：** 在 `GenericChipFamilyView` 中，M8322ca 的子頁面出現內部捲軸，內容無法隨視窗大小自動縮放。
*   **解決方案：** 在所有 M8322ca 子控制項中將 `ListBox` 的 `Padding` 設為 0，並禁用捲軸：`ScrollViewer.HorizontalScrollBarVisibility="Disabled"` 與 `VerticalScrollBarVisibility="Disabled"`。
*   **結果：** 外層 `Viewbox` 正確接管縮放，UI 完美適應容器空間。

### 8.2 Field Resizing — CanvasFieldTemplate Viewbox Removal

*   **問題：** XP1, XP2, XP3, YP1, YP2, YP3 等欄位在 UI 上比其他物件大很多。
*   **根本原因：** `CanvasFieldTemplate` 內部的 `<Viewbox Stretch="Fill">` 強制拉伸至 220x40 容器。
*   **解決方案：** 移除 `CanvasFieldTemplate` 中的 `Viewbox`，讓欄位控制項恢復自然尺寸。

### 8.3 Layout Structure Optimization — Grid Removal

*   **動作：** 移除所有速度曲線 XAML 中的 `<Grid x:Name="MainGrid" ...>` 包裹層。
*   **優化：** 將尺寸 (`Width=1000`, `Height=700`) 與背景色直接移至 `CanvasListBox`，減少視覺樹深度。
*   **後端同步：** 更新 `.xaml.cs` 中的 `ExportLayout()` 方法，改為引用 `CanvasListBox`。

### 8.4 RPM Limit ItemList Missing — JSON Options Fix

*   **問題：** `RPM Limit` (REG0B[0]) 與 `RPM Limit Latch` (REG01[4]) 在 COP 模式顯示為 CheckBox 而非 ComboBox。
*   **根本原因 (2026-01-14)：** M8322CA 的 JSON 中 REG0B[0] 欄位缺少 `options` 屬性。
*   **修復：** 在 `chips/MXXXX.json` 中補齊 `options` 定義，移除 ViewModel 和 XAML 中的臨時修補代碼。

### 8.5 Layout Alignment — Unified Coordinates

統一四大模式的座標以確保切換時視覺一致。詳見 [Appendix B](#appendix-b-four-mode-unified-coordinate-reference)。

### 8.6 COO/OOO/Interaction Fixes (2026-01-09)

*   **COO Mode**: 隱藏 RP2，將 YP1 重命名為 'Min. Duty(%)'，啟用右側 RPM Y 軸。
*   **OOO Mode**: 修正 XP2 反轉公式 (Base 75%)，實作 XP1 Shutdown 自訂列表 `{7.82, 4.695, 1.57, 0}`，變更線型為 Dashed。
*   **ComboBox Bug**: 解決 Engineering Mode 下 ComboBox 無法點擊問題（拖曳層攔截事件），新增 `IsInteractive` 判定。
*   **RPM Sync**: 修正 Close Loop Speed ComboBox 未觸發 RPM 顯示更新的問題。

### 8.7 Close Loop Point Bug Fix (2026-02-17)

*   **問題：** 在 Shutdown 模式中，當 `xp1ModeVal == 0` 時，曲線缺少從 `(0,0)` 到 `(xp1ModeVal, rp1/yp1)` 的垂直跳變點。
*   **根本原因：** `(xp1ModeVal, rp1/yp1)` 點被放置在 `if (xp1ModeVal > 0)` 條件塊內部，導致 `xp1ModeVal == 0` 時該點被跳過。
*   **修復：** 將該點移到 `if` 塊外部，確保在所有 Shutdown 情境下都包含此點。
*   **影響範圍：** COO、CCO、COP、OOO 四個模式的 code-behind 繪圖邏輯。

### 8.8 Header Bar Overflow — Viewbox Wrapping (2026-02-17)

*   **問題：** Speed Curve tab 的 header bar（Speed Curve、SO Type、開環轉速、FG Ratio、Cursor）在視窗寬度較窄時會溢出並被裁剪，尤其在 BackDoor/Engineering Mode 下 FG Ratio 可見時。
*   **解決方案：** 將 header `StackPanel` 包裹在 `<Viewbox Stretch="Uniform" HorizontalAlignment="Left">` 中，使 header 內容隨可用寬度等比縮放。
*   **影響範圍：** `M8322caUserControl.xaml` 和 `M8314aaUserControl.xaml` 的 Speed Curve tab header。
*   **行為：** 視窗變窄時 header 等比縮小，變寬時等比放大，`HorizontalAlignment="Left"` 確保左對齊。

### 8.9 RPM Dropdown Empty on Initial Load (2026-02-17)

*   **問題：** M8314AA 和 M8322CA 的速度曲線 RPM 下拉選單（開環轉速/閉環轉速）在初始載入時顯示為空白，使用者必須手動選擇。
*   **根本原因（M8314AA）：** `InitializeDynamicBindingsAsync()` 中的初始化順序錯誤 — `UpdateSpeedCurveLists()` 在 `UpdateFgRatioList()` **之前**被呼叫，導致 `AutoAssignRpmSelections()` 執行時 RPM 列表尚未建立。
*   **根本原因（M8322CA）：** `AutoAssignRpmSelections()` 只針對當前模式設定對應的下拉選單，未預先設定另一個下拉選單的預設值。
*   **修復：**
    1.  M8314AA：交換初始化順序，先呼叫 `UpdateFgRatioList()` 再呼叫 `UpdateSpeedCurveLists()`
    2.  M8314AA + M8322CA：簡化 `AutoAssignRpmSelections()`，在模式判斷前先統一為兩個下拉選單設定預設值（最大 RPM）
*   **影響範圍：** `ViewModels/M8314aaViewModel.cs`、`ViewModels/M8322caViewModel.cs`

### 8.10 COP Overhaul — Split Curve (2026-02-17)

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
- 影響所有四個速度曲線控制項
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

### A.3 Performance Metrics

| 指標 | 修改前 (動態創建) | 修改後 (Visibility 切換) | 改善幅度 |
|-----|-----------------|----------------------|---------|
| 首次載入時間 | ~1.5 秒 | ~3.5 秒 | -2 秒 (初始化 4 個控制項) |
| 首次切換延遲 | 2-5 秒 (無回應) | < 100 ms | **95%+** |
| 後續切換延遲 | 1-3 秒 (每次創建) | < 100 ms | **90%+** |
| 切換時 CPU | 80-100% | < 5% | **95%** |
| 記憶體使用 | 基準 | +4-6 MB | 增加 (可接受) |

### A.4 Bottleneck Analysis

```
修改前的時間消耗 (單次切換):
├─ 銷毀舊控制項: ~50ms
├─ 創建新 UserControl: ~200ms
├─ InitializeComponent (XAML 解析): ~300ms
├─ ScottPlot 初始化: ~800-1500ms  ⚠️ 最重的操作
├─ OnLoaded 事件處理: ~100ms
├─ DataContextChanged + 繪圖: ~500ms
└─ 總計: ~2-3.5 秒 (UI 阻塞)

修改後的時間消耗 (單次切換):
├─ Visibility 屬性變更: ~5ms
├─ WPF 佈局更新: ~20ms
├─ DataContextChanged 觸發: ~10ms (已預先創建，無初始化)
├─ 非同步繪圖刷新: ~50ms (背景執行)
└─ 總計: < 100ms (UI 完全不阻塞)
```

### A.5 Async Rendering Principles

```csharp
// 原則 1: Refresh() 使用 Background 優先級
Dispatcher.BeginInvoke(() => SpeedCurvePlot.Refresh(), DispatcherPriority.Background);

// 原則 2: OnDataContextChanged 使用 Loaded 優先級延遲
Dispatcher.BeginInvoke(() => DrawSpeedCurve(), DispatcherPriority.Loaded);

// 原則 3: 防護機制避免重複繪圖
if (!_isInitialized || _isDrawing) return;
```

### A.6 Decision Guidelines

| 場景 | 建議方案 | 理由 |
|-----|---------|------|
| 輕量級控制項 | 動態創建 | 創建成本低，記憶體優先 |
| 重量級控制項 (如 ScottPlot) | 預先創建 | 初始化成本高，體驗優先 |
| 頻繁切換 (> 10次/分鐘) | 預先創建 | 避免重複初始化開銷 |
| 不常切換 (< 1次/分鐘) | 動態創建 | 節省記憶體 |

### A.7 Modified Files

1. **Converters/VisibilityConverters.cs** — 新增 `NumericEqualityToVisibilityConverter`
2. **Resources/Converters.xaml** — 註冊 Converter
3. **Views/M8322caUserControl.xaml** — 核心架構變更
4. **Views/M8322ca/SpeedCurveCooControl.xaml.cs** — OnDataContextChanged 優化
5. **Views/M8322ca/SpeedCurveCcoControl.xaml.cs** — OnDataContextChanged 優化
6. **Views/M8322ca/SpeedCurveCopControl.xaml.cs** — OnDataContextChanged 優化
7. **Views/M8322ca/SpeedCurveOooControl.xaml.cs** — OnDataContextChanged 優化

### A.8 Lessons Learned

1. **WPF 動態創建的隱藏成本**：DataTrigger 創建控制項看似優雅，但包含重量級控制項（如 ScottPlot）時會導致嚴重性能問題。
2. **分階段優化的重要性**：本次修復經歷三個階段，每階段都發現了更深層的問題。逐步深入才能找到真正的根本原因。
3. **效能測量的必要性**：僅靠「感覺」無法準確定位問題。需要通過 CPU 使用率、執行時間等具體指標來驗證優化效果。
4. **Visibility vs Dynamic Creation**：對於需要頻繁切換的 UI 元素，預先創建並使用 Visibility 切換通常比動態創建更高效。
5. **非同步執行的層次性**：即使繪圖操作是非同步的，如果控制項創建本身是同步的，仍然會阻塞 UI。需要從源頭解決問題。

---

## Appendix B: Four-Mode Unified Coordinate Reference

統一四大模式佈局座標以確保模式切換時的視覺一致性：

### COO / CCO / COP 共用底部橫排佈局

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
> **XP1 Shutdown mode(%) 行為**: 在 Minimum 模式下使用 `IsEnabled = false`（停用/灰顯），不再隱藏（`Visibility.Collapsed`）。適用於所有四種模式。

---

### 8.11 OOO Speed Curve Point Order Validation (2026-02-17)

*   **需求：** OOO 模式的 XP/YP 值必須遵循遞增順序：XP3 > XP2 > XP1，YP3 > YP2 > YP1。若違反此規則，應通知使用者。
*   **實作：**
    1.  在 `M8322caViewModel` 和 `M8314aaViewModel` 新增 `OooSpeedCurveWarning` 屬性（`[ObservableProperty]`）
    2.  在兩個 `SpeedCurveOooControl.xaml.cs` 的 `DrawSpeedCurve()` 中，計算 XP/YP 後驗證順序
    3.  違規時設定警告訊息（含具體違規值），合規時清除
    4.  非 OOO 模式切換時在 `UpdateSpeedCurveLists()` 清除警告
*   **UI 元素：** 橘色 TextBlock（`#FFF3E0` 背景、`#E65100` 文字），Canvas 右下角 (540, 534.8)，400×80
*   **多語系支援：** `SpeedCurve_OooOrderRule` 資源鍵（en-US / zh-TW / zh-CN）
*   **影響範圍：** M8322CA 和 M8314AA 的 OOO 速度曲線控制項

---

*Consolidated: 2026-02-16 | Updated: 2026-02-17 (header Viewbox wrapping, RPM dropdown default fix, OOO order validation)*
*See also: [M8322CA_SPEED_CURVE_BACKEND.md](M8322CA_SPEED_CURVE_BACKEND.md) for register logic, formulas, and plotting algorithms*
