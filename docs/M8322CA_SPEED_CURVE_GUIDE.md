# M8322CA Speed Curve Developer Guide

本文件為 M8322CA 速度曲線模組的完整開發者指南，涵蓋 UI 架構、XAML 佈局規則、速度曲線邏輯、數學公式、動態綁定、問題排查與效能優化。

**Consolidated from:**
- `M8322CA_SPEED_CURVE_DOCUMENTATION.md`
- `M8322_RPM_Calculation_Logic.md`
- `SpeedCurve_Performance_Optimization_Summary.md`
- `M8322CA_SpeedCurve_UI_Update_Report.md`
- `M8322CA_SPEED_CURVE_LAYOUT_GUIDE.md`
- `DRAGGABLE_CANVAS_LAYOUT_GUIDE.md`
- `M8322_Dynamic_Binding_Analysis.md`
- `M8322CA_UI_CONVERSION_SUMMARY.md`
- `M8322CA_UI_REFACTOR_REPORT_20260113.md`

---

## Table of Contents

1. [Overview](#1-overview)
2. [UI Architecture (Draggable Canvas)](#2-ui-architecture-draggable-canvas)
3. [Speed Curve Profiles & Logic](#3-speed-curve-profiles--logic)
4. [Mathematical Formulas](#4-mathematical-formulas)
5. [Dynamic Binding & Runtime Behavior](#5-dynamic-binding--runtime-behavior)
6. [Register & Field Reference](#6-register--field-reference)
7. [Implementation Details](#7-implementation-details)
8. [Troubleshooting & Resolved Issues](#8-troubleshooting--resolved-issues)
9. [Appendix A: Performance Optimization History](#appendix-a-performance-optimization-history)
10. [Appendix B: Four-Mode Unified Coordinate Reference](#appendix-b-four-mode-unified-coordinate-reference)

---

## 1. Overview

This document serves as the definitive reference for the **M8322CA Speed Curve** module. It covers the UI implementation using the "Draggable Canvas" pattern, the dynamic binding logic in the ViewModel, and the mathematical formulas used for plotting and register calculation.

### Core Goals
1.  **Exact UI Fidelity**: Replicate reference design layouts for 4 speed profiles (COO, CCO, COP, OOO).
2.  **Runtime Flexibility**: Allow UI elements to be repositioned via drag-and-drop.
3.  **Complex Logic**: Handle intricate dependencies between registers (e.g., OOO mode remapping RP1 to XP3).
4.  **Real-time Visualization**: Plot the speed curve dynamically using ScottPlot 5.

---

## 2. UI Architecture (Draggable Canvas)

To achieve pixel-perfect layouts that can be adjusted at runtime, we utilize a **Draggable Canvas** architecture.

### 2.1 Parent Container
*   **File**: `Views/M8322caUserControl.xaml`
*   **Role**: Orchestrator. Switches content based on `Field0500` (Speed Curve Mode).
*   **Header**: Contains global settings that persist across views:
    *   **Speed Curve Mode** (`Field0500`)
    *   **SO Type** (`Field0400`)
    *   **Open Loop RPM** (`M8322RpmSettingOpenLoop`)

### 2.2 Profile Views
Located in `Views/M8322ca/`. Each view corresponds to a specific Speed Curve Mode.

| View | Mode | Description |
| :--- | :--- | :--- |
| `SpeedCurveCcoControl.xaml` | **COO** (Close-Open-Open) | Standard 3-point curve. Removed RP2 controls. |
| `SpeedCurveCcoControl.xaml` | **CCO** (Close-Close-Open) | Adds `RP2` setting for Close-Close transition. |
| `SpeedCurveCopControl.xaml` | **COP** (Close-Open-Protection) | Adds `RPM Limit` line and settings. |
| `SpeedCurveOooControl.xaml` | **OOO** (Open-Open-Open) | Uses unique `XP3`/`YP3` logic. Includes specific `XP1 Shutdown/Min` switch. |

### 2.3 Interaction Logic (Draggable vs Clickable)
*   **Container**: `ListBox` with `ItemsPanel` set to `Canvas`.
*   **Dragging**: Enabled in code-behind when `IsUserMode == false`.
*   **Conflict Resolution**: A helper method `IsInteractive(source)` prevents drag initiation when clicking on interactive controls like `ComboBox`, `TextBox`, `Button`, or `CheckBox`.

### 2.4 Canvas Layout Pattern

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

| 特性 | 靜態模式 (Static - 目前採用的) | 動態模式 (Dynamic) |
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

### 2.5 XAML Layout Rules

#### 高度與尺寸規範
*   **統一高度**: 所有暫存器欄位物件 (Field) 與自定義顯示物件的容器初始高度均為 **40px**。
*   **例外項目**:
    *   **繪圖區 (WpfPlot)**: 尺寸由 XAML 獨立定義 (通常為 680x450)。
    *   **狀態彙整區 (Status Box)**: 高度設定為 **80px** (雙行佈局)。
*   **參考寬度**: 側邊欄位通常設定為 **220px**。
*   所有內部的 `TextBlock` 與 `TextBox` 必須設定 **`VerticalAlignment="Center"`**。

#### CanvasFieldTemplate (欄位物件範本)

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

#### RegisterTextBoxStyle

所有文字框應套用 **`RegisterTextBoxStyle`** 以消除 Padding 導致的微小高度偏差。

#### Implementation Patterns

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

### 2.6 Drag & Resize Interaction

#### Edit Mode
當 ViewModel 的 `IsEditMode` 為 True 時，`DraggableItemStyle` 觸發：
1.  顯示 **Orange 框線**與**背景色**。
2.  顯示右下角的 **ResizeThumb**。
3.  允許在畫布上拖拽 `ListBoxItem` 調整 `Canvas.Left/Top`。

#### Drag Logic (Code-Behind)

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

#### Scale Compensation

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

#### Layout Export

視圖應實作 `ExportLayout()` 方法，遍歷 `CanvasListBox.Items`，讀取每個項目的 `Canvas.Left`, `Canvas.Top`, `Width`, `Height`，產生對應的 XAML 標籤字串供開發者貼回 XAML 檔案。

---

## 3. Speed Curve Profiles & Logic

### 3.1 Common Logic
*   **Plotting**: All curves theoretically start at `(0,0)`.
*   **Axes**:
    *   **X-Axis**: Input Duty Cycle (%).
    *   **Y-Axis (Left)**: Output Duty Cycle (%).
    *   **Y-Axis (Right)**: Output RPM (%) - Enabled for COO/CCO/COP.

### 3.2 Start Point Behavior
*   **Shutdown Mode**: Output stays at 0 until the start threshold, then jumps. Visualized as `(0,0) -> (StartPoint, 0) -> (XP1, YP1)`.
*   **Min Mode**: Output stays at Minimum Duty (YP1/RP1) from 0. Visualized as `(0, YP1) -> (XP1, YP1)` (Flat line).

### 3.3 Mode Specifics

#### A. COO (Close-Open-Open)
*   **Curve Structure**:
    *   **Close Loop (Solid green)**: Shutdown → `(0,0) → (xp1ModeVal,0) → (xp1ModeVal,RP1) → (XP1,RP1)` | Minimum → `(0,RP1) → (XP1,RP1)`
    *   **Open Loop (Dashed green)**: `(XP1,YP1) → (XP2,YP2) → (100,100)`
*   **Legend**: Displayed at upper-center with "Close Loop" (solid) and "Open Loop" (dashed).
*   **Registers Used**: `XP1` (`Field0502`), `XP2` (`Field0600`), `YP1` (`Field0700`), `YP2` (`Field0800`), `RP1` (`Field0900`).
*   **Min. Duty(%)**: Calculated as `YP1(%) * 0.5`, displayed as a read-only TextBox (not a ComboBox). YP1(%) is shown separately using `CanvasFieldTemplate`.
*   **Reference Lines**: DeepSkyBlue dashed lines (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100 (horizontal from Y-axis to point, vertical from X-axis to point). RP1 horizontal reference line spans full chart width (0→100) connecting left and right Y-axes.
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode (`Field0604 == 1`). The control remains visible but non-interactive.
*   **Start/Stop/Close/Open Logic (COO)**:

    **(1) Shutdown**:

    | Condition | 起轉點(%) | 停轉點(%) | Close→Open(%) | Open→Close(%) |
    | :--- | :--- | :--- | :--- | :--- |
    | ① xp1Mode ≠ 0 | `xp1Mode + 1.2` | `xp1Mode` | `XP1 + 1.2` | `XP1` |
    | ② xp1Mode = 0, XP1 ≠ 0 | `0` | hidden | `XP1 + 1.2` | `XP1` |
    | ③ xp1Mode = 0, XP1 = 0 | `0` | hidden | `0` | hidden |

    **(2) Minimum**:

    | 起轉點(%) | 停轉點(%) | Close→Open(%) | Open→Close(%) |
    | :--- | :--- | :--- | :--- |
    | `0` | hidden | `XP1 + 1.2` | `XP1` |

#### B. CCO (Close-Close-Open)
*   **Curve**: `Start -> (XP1, RP1) -> (XP2, RP2) -> Jump -> (XP2, YP2) -> (100, 100)`
*   **Registers Used**: Adds `RP2` for intermediate close-loop control.

#### C. COP (Close-Open-Protection)
*   **Curve**: Similar to COO but adds a horizontal **Limit Line**.
*   **Limit Line**: Drawn in Orange at `LimitLevel` derived from RP2.

#### D. OOO (Open-Open-Open)
*   **Curve**: `Start -> (XP1, YP1) -> (XP2, YP2) -> (XP3, YP3) -> (100, 100)`
*   **Register Remapping**: RP1 → XP3, RP2 → YP3
*   **XP1 Shutdown List**: Uses custom descending list `{7.82, 4.695, 1.57, 0}`.
*   **Reference Lines**: DeepSkyBlue dashed lines from each control point (XP1-3/YP1-3 and endpoint 100/100) to both axes:
    *   Horizontal dashed line: `(0, YPi)` → `(XPi, YPi)` (from left Y-axis to point)
    *   Vertical dashed line: `(XPi, 0)` → `(XPi, YPi)` (from bottom X-axis to point)
*   **Status Box**: Only shows 起轉點(%) and 停轉點(%). Close loop → Open(%) and Open loop → Close(%) are permanently hidden (OOO is pure Open Loop, no Close/Open transitions).
*   **XP1 Shutdown mode(%)**: Disabled (greyed out) when in Minimum mode (`Field0604 == 1`). The control remains visible but non-interactive.
*   **Start/Stop Logic (OOO)**:

    | Mode | XP1 Shutdown mode(%) | 起轉點(%) | 停轉點(%) |
    | :--- | :--- | :--- | :--- |
    | **Shutdown** | > 0 | `xp1Mode + 1.2` | `xp1Mode` |
    | **Shutdown** | = 0 | `0` | hidden |
    | **Minimum** | N/A | `0` | hidden |

---

## 4. Mathematical Formulas

### 4.1 Standard Modes (COO, CCO, COP)

| Parameter | Register | Formula |
| :--- | :--- | :--- |
| **XP1** | `Field0502` | `val * 1.564` |
| **XP2** | `Field0600` | `val * 3.128 + 53.08` |
| **YP1** | `Field0700` | `val * 0.782` |
| **YP2** | `Field0800` | `val * 0.782 + 50.734` |
| **RP1** | `Field0900` | `val * 0.782` |
| **RP2** | `Field0A00` | `val * 0.782 + 50.734` |

### 4.2 OOO Mode Formulas

| Parameter | Register | OOO Formula | Note |
| :--- | :--- | :--- | :--- |
| **XP3** | `Field0900` | `100 - (63 - val) * 0.782` | Remapped from RP1 |
| **YP3** | `Field0A00` | `val * 0.782 + 50.734` | Remapped from RP2 |
| **XP2** | `Field0600` | `75 - (15 - val) * 3.128` | **Base 75** (Verified) |
| **YP2** | `Field0800` | `75 - (63 - val) * 0.782` | Formula Changed |

### 4.3 RPM Calculation

RPM 設定值顯示在 UI 的綠色唯讀欄位中，根據暫存器數值與閉環 RPM 設定換算。

#### Rpm1Setting

$$Rpm1Setting = (RP1_{raw} \times 0.782) \times \frac{CloseLoopSetting\%}{100}$$

#### Rpm2Setting

$$Rpm2Setting = (RP2_{raw} \times 0.782 + 50.734) \times \frac{CloseLoopSetting\%}{100}$$

> **注意：** 最終結果使用 `Math.Round(value, 1)` 四捨五入至小數點第一位。

#### 變數說明

| 變數名稱 | 來源 | 說明 |
| :--- | :--- | :--- |
| `RP1_raw` | `Field0900.Field.NumericValue` | RP1 暫存器的原始數值 (Integer) |
| `RP2_raw` | `Field0A00.Field.NumericValue` | RP2 暫存器的原始數值 (Integer) |
| `CloseLoopSetting%` | `closeLoopRpm` | 來自 `RpmSettingCloseLoop` 下拉選單（閉環轉速）所選擇的數值，由 `RpmSettingCloseLoopSelectedIndex` 索引 |

#### 關鍵常數
*   **0.782**: 暫存器數值轉換為 RPM 的比例係數
*   **50.734**: `Rpm2` 特有的偏移量 (Offset)

#### 程式碼參考

對應實作位於 `ViewModels\M8322caViewModel.cs` 中的 `UpdateRpmSettings` 方法：

```csharp
// Rpm1Setting 計算
decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
Rpm1Setting = Math.Round(val1, 1).ToString("F1", CultureInfo.InvariantCulture);

// Rpm2Setting 計算
decimal val2 = ((rp2 * 0.782m + 50.734m) * closeLoopRpm / 100m);
Rpm2Setting = Math.Round(val2, 1).ToString("F1", CultureInfo.InvariantCulture);
```

---

## 5. Dynamic Binding & Runtime Behavior

### 5.1 Dynamic ItemList Changes

**Analyzed File:** `ViewModels/M8322caViewModel.cs`

#### Quick Reference

| Target Item | Change Flow | Type |
| :--- | :--- | :--- |
| **Xp/Yp/Rp ItemLists & Names** | `FanCurveModeVar.Value` / `SelectedChip` => `Calculation Loop` => `ItemList` & `Name` | Dynamic List |
| **AlignSpeed.ItemList** | `AlignCycleVar.Value` => `cycle` => `TargetRpmSpeedList` => `AlignSpeed.ItemList` | Dynamic List |
| **IpdSpeedVar.ItemList** | `AlignSpeed.Value` => `baseValue` => `Divisors List` => `IpdSpeedVar.ItemList` | Dynamic List |
| **OutputDutyChangeTime.ItemList** | `OptionSsDouble.BinValue` => `Boolean` => `List Selection` => `ItemList` | Dynamic List |
| **Kp / Logic Bits** | `Kp` (UI) <=> `UpdateTimeOption` + `SteadyZoneOption` | **Bidirectional** |
| **PWM Frequency Bits** | `PwmFrequency` <=> `0x04[6]` & `0x01[7]` | **Bidirectional** |
| **Acceleration Stability Bits**| `AccelerationStability` <=> `0x0F[3]` & `0x05[7]` | **Bidirectional** |
| **Ipd Detection Current Bits** | `IpdDetectionCurrent` <=> `0x0D[3]` & `0x0C[0]` | **Bidirectional** |
| **Floating Phase Bits** | `FloatingPhase` <=> `0x02[5]` & `0x0B[1]` | **Bidirectional** |
| **Ipd CL Level Bits** | `IpdClLevelValue` <=> `0x0F[2]` & `0x0D[3]` | **Bidirectional** |
| **RPM Selection / FG Ratio** | `RpmSetting[Mode]SelectedIndex` => `FgRatio` | Register Sync |
| **Startup Mutual Exclusivity** | `UI Parameter` => `Logic` => `OneCycleStartup` / `FullDuty` | Mutual Excl. |

#### Speed Curve Coordinate Lists (Xp, Yp, Rp)
*   **Target**: `Xp1Setting`, `Xp2Setting`, `Yp1Setting`, `Yp2Setting`
*   **Trigger**: `UpdateSpeedCurvePoints()`
*   **Change Flow**: `Field0500.NumericValue` (Mode) => Calculation => UI String

```csharp
Xp1Setting = FormattableString.Invariant($"{xp1 * 1.564:F1}%");
Xp2Setting = FormattableString.Invariant($"{xp2 * 3.128 + 53.08:F1}%");
Yp1Setting = FormattableString.Invariant($"{yp1 * 0.782:F1}%");
Yp2Setting = FormattableString.Invariant($"{yp2 * 0.782 + 50.734:F1}%");
```

#### AlignSpeed (RPM List)
*   **Target**: `TargetRpmSpeedList` -> `Field0303.Field.ItemList`
*   **Trigger**: `UpdateAlignSpeedList()`

```csharp
uint cycle = (alignCycleVar.ItemList != null)
    ? Convert.ToUInt32(alignCycleVar.ItemList[(int)alignCycleVar.NumericValue])
    : 0;
TargetRpmSpeedList = new List<object?> {
    cycle * 6 * 4,  cycle * 6 * 8,  cycle * 6 * 12, cycle * 6 * 16,
    cycle * 6 * 20, cycle * 6 * 24, cycle * 6 * 28, cycle * 6 * 32,
};
```

### 5.2 Bidirectional Bit-Mapping

#### PWM Frequency Selection
*   **Target**: `PwmFrequency`, `Field0406`, `Field0107`

```csharp
// UI -> Bits
if (Field0406?.Field != null) Field0406.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
if (Field0107?.Field != null) Field0107.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;

// Bits -> UI
PwmFrequency = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
```

#### PID / Kp Settings
*   **Target**: `Kp`, `Field0407`, `Field0A07`

```csharp
// UI -> Bits
if (Field0407?.Field != null) Field0407.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
if (Field0A07?.Field != null) Field0A07.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;

// Bits -> UI
Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
```

### 5.3 Calculated UI Properties

#### RPM Settings
*   **Target**: `Rpm1Setting`, `Rpm2Setting`
*   **Dependencies**: `Field0900.NumericValue`, `Field0A00.NumericValue`, `closeLoopRpm`

```csharp
decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
Rpm1Setting = Math.Round(val1, 1).ToString("F1", CultureInfo.InvariantCulture);
```

#### Speed Curve Points (Start/Stop/Loop)
*   **Target**: `RunStartPoint`, `RunStopPoint`, `Close2OpenPoint`, `Open2ClosePoint`
*   **Dependencies**: `Xp1`, `Xp2`, `FanCurveMode`, `isMinMode`, `xp1Mode`

**起轉點/停轉點** (共用邏輯，適用所有模式):
```csharp
// Shutdown 模式
if (!isMinMode)
{
    if (xp1Mode > 0)
    {
        RunStartPoint = (decimal?)Math.Round(xp1Mode + 1.2, 3);
        RunStopPoint = (decimal?)Math.Round(xp1Mode, 3);
    }
    else
    {
        RunStartPoint = 0;
        RunStopPoint = null;
    }
}
// Minimum 模式：起轉點 = 0，停轉點隱藏 (使用預設值)
```

**Close/Open 切換點** (COO/COP):
```csharp
case 0: // COO
case 3: // COP
    if (!isMinMode && xp1Mode == 0 && xp1 == 0)
    {
        // Shutdown ③：xp1Mode=0, XP1=0
        Close2OpenPoint = 0;
        Open2ClosePoint = null; // hidden
    }
    else
    {
        // Shutdown ①②、Minimum
        Close2OpenPoint = (decimal?)(xp1 + 1.2);
        Open2ClosePoint = (decimal?)xp1;
    }
    break;
```

#### Min. Duty Setting
*   **Target**: `MinDutySetting`
*   **Formula**: `YP1(%) * 0.5 = Field0700.NumericValue * 0.782 * 0.5`
*   **Display**: Read-only TextBox, separate from YP1(%) field

### 5.4 WPF-HTML Web Synchronization

#### Field Watchers for Output Driver Fields

`SetupOutputDriverFieldWatchers()` subscribes to `Field.PropertyChanged` events to enable WPF → HTML sync:

```csharp
// Subscribed Fields: Field0205, Field0D06, Field0405, Field0403, Field0207, Field0201
field.Field.PropertyChanged += (s, e) =>
{
    if (e.PropertyName == nameof(FieldModel.NumericValue))
    {
        ThrottleBroadcastFullStateToWeb();
    }
};
```

#### Dynamic List Broadcasts

All runtime list update methods trigger web broadcast in `finally` block:

| Method | Trigger | Broadcast Location |
| :--- | :--- | :--- |
| `UpdateAlignSpeedList()` | Align Cycle change | Line ~1015 `finally` |
| `UpdateOutputDutyChangeTimeList()` | SS Double change | Line ~1039 `finally` |
| `UpdateIpdSpeedList()` | Align Speed change | Line ~1067 `finally` |
| `UpdateSpeedCurveLists()` | Config Mode change | Line ~1337 `finally` |
| `UpdateFgRatioList()` | SO Type change | Line ~1373 `finally` |

#### Composite Property Broadcasts

Composite properties (`PwmFrequency`, `FloatingPhase`) call `ThrottleBroadcastFullStateToWeb()` in their `partial void On*Changed()` handlers.

**HTML Mapping**:
- `PwmFrequency` (0-3) → HTML uses `selectedIndex` (not `value`)
- `FloatingPhase` (0-3) → HTML uses `selectedIndex` (not `value`)

**Reference**: See `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` Rule #5 and Rule #6.

### 5.5 Maintenance Notes

1.  **Infinite Loop Prevention**: Bidirectional properties MUST use guard flags (`_isUpdatingKp`, etc.).
2.  **Dispatcher Priority**: Plot updates should use `DataBind` or `Background` priority for UI responsiveness.
3.  **Renaming**: As of 2026-01-14, all `M8322` prefixes were removed from ViewModel properties for clarity.
4.  **Web Sync**: When adding new fields that need HTML sync, add them to `SetupOutputDriverFieldWatchers()` and include their `ItemList` in `BroadcastFullStateToWeb()`.
5.  **Null-Restore Pattern**: Used to force ComboBox refreshes when underlying ItemLists change.

### 5.6 Logging

The system logs key events with the prefix `[M8322CA]`:
*   **Mode Change**: "Speed Curve Mode Changed: COO (0)"
*   **Parameter Change**: "Curve Parameter Changed: XP1 = 15.2%"
*   **Plot Refresh**: "Triggering Plot Refresh..."
*   **RPM Calc**: "RPM Settings Calculated: RP1=1500, RP2=3000"

---

## 6. Register & Field Reference

### 6.1 Critical M8322C Fields

| Field Name | Register | Bit | ViewModel Prop | Description |
| :--- | :--- | :--- | :--- | :--- |
| **FanCurveMode** | 0x05 | [0:1] | `Field0500` | COO/CCO/OOO/COP Selector |
| **XP1** | 0x05 | [2:6] | `Field0502` | Input Point 1 |
| **XP2** | 0x06 | [0:3] | `Field0600` | Input Point 2 |
| **YP1** | 0x07 | [0:5] | `Field0700` | Output Point 1 (Min Duty in COO) |
| **YP2** | 0x08 | [0:5] | `Field0800` | Output Point 2 |
| **RP1** | 0x09 | [0:5] | `Field0900` | Max Speed / **XP3** (OOO) |
| **RP2** | 0x0A | [0:5] | `Field0A00` | Max Speed / **YP3** (OOO) |
| **SO Type** | 0x04 | [0:2] | `Field0400` | Speed Output Type |
| **XP1 Min Mode** | 0x06 | [4] | `Field0604` | 0=Shutdown, 1=Min Mode |
| **XP1 Mode Val** | 0x08 | [6:7] | `Field0806` | Shutdown Value |

---

## 7. Implementation Details

### 7.1 Plotting Logic
*   **Library**: ScottPlot 5.
*   **Trigger**: `RequestPlotUpdate` action in ViewModel.
*   **Common Logic**:
    1.  Clear Plot.
    2.  Calculate X/Y arrays based on current Register Values and Formulas (Mode-aware).
    3.  **Start Segment**: Logic handles `isMinMode` to draw either a flat line at YP1/RP1 or a step from 0.
    4.  **Segments**: Draws line segments connecting calculated points.
    5.  **UI State**: Disables `XP1_Shutdown_mode_Container` (`IsEnabled = false`, greyed out in Min mode), hides `RunStopPointPanel` (hidden when Min mode or Shutdown mode with xp1ModeVal=0).
    6.  `Plot.Refresh()` via `DispatcherPriority.Background`.

*   **COO Plotting**:
    1.  **Close Loop (Solid green, LineWidth=2)**: Shutdown → `(0,0)→(xp1ModeVal,0)→(xp1ModeVal,RP1)→(XP1,RP1)` | Minimum → `(0,RP1)→(XP1,RP1)`.
    2.  **Open Loop (Dashed green, LineWidth=2)**: `(XP1,YP1)→(XP2,YP2)→(100,100)`.
    3.  **Legend**: `ShowLegend(Alignment.UpperCenter)` with "Close Loop" and "Open Loop".
    4.  **Reference Lines**: DeepSkyBlue dashed (LineWidth=1.5) for XP1/YP1, XP2/YP2, 100/100 (horizontal + vertical). RP1 horizontal reference spans full width (0→100).
    5.  **Open2ClosePointPanel**: Hidden when Shutdown + xp1ModeVal=0 + XP1=0.

*   **OOO Plotting**:
    1.  **Reference Lines**: DeepSkyBlue dashed for XP1-3/YP1-3 and 100/100 (horizontal + vertical to axes, LineWidth=1.5, MarkerSize=0).
    2.  **Status Box**: Close/Open transition fields permanently hidden.

### 7.2 Validation Status
*   **COO**: Layout verified against reference. RP2 hidden. Split into Close Loop (solid) + Open Loop (dashed) with legend. Min. Duty(%) shown as calculated read-only field (YP1×0.5), YP1(%) shown separately via CanvasFieldTemplate. DeepSkyBlue dashed reference lines added. RP1 horizontal reference spans full chart width. XP1 Shutdown mode(%) disabled (greyed out) in Min mode. Start/Stop/Close/Open logic fully implemented per spec (Shutdown ①②③ + Minimum). Open→Close panel hidden when Shutdown+xp1Mode=0+XP1=0. RPM calculation uses ComboBox-selected 閉環轉速 (`RpmSettingCloseLoopSelectedIndex`), recalculates on selection change. Bottom row layout: XP1 Shutdown/Min → XP1 Shutdown mode(%) → XP1(%) → XP2(%) horizontally.
*   **CCO**: Same bottom row horizontal layout as COO. XP1 Shutdown mode(%) disabled in Min mode.
*   **OOO**: Custom list verified. Start logic verified. Dashed line style applied. Reference guide lines (DeepSkyBlue dashed) added for all control points + endpoint. Close/Open transition fields hidden. Start/Stop logic updated for Shutdown/Min modes. XP1 Shutdown mode(%) disabled (greyed out) in Min mode.
*   **Interaction**: ComboBox selection working in Engineering Mode.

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
*   **結果：** 系統遵循正確資料流程 (JSON → JsonParser → FieldModel → RegisterItemViewModel → UI)。

### 8.5 Layout Alignment — Unified Coordinates

統一四大模式的座標以確保切換時視覺一致。詳見 [Appendix B](#appendix-b-four-mode-unified-coordinate-reference)。

### 8.6 COO/OOO/Interaction Fixes (2026-01-09)

*   **COO Mode**: 隱藏 RP2，將 YP1 重命名為 'Min. Duty(%)'，啟用右側 RPM Y 軸。
*   **OOO Mode**: 修正 XP2 反轉公式 (Base 75%)，實作 XP1 Shutdown 自訂列表 `{7.82, 4.695, 1.57, 0}`，變更線型為 Dashed。
*   **ComboBox Bug**: 解決 Engineering Mode 下 ComboBox 無法點擊問題（拖曳層攔截事件），新增 `IsInteractive` 判定。
*   **RPM Sync**: 修正 Close Loop Speed ComboBox 未觸發 RPM 顯示更新的問題。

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

1. **Converters/VisibilityConverters.cs** - 新增 `NumericEqualityToVisibilityConverter`
2. **Resources/Converters.xaml** - 註冊 Converter
3. **Views/M8322caUserControl.xaml** - 核心架構變更
4. **Views/M8322ca/SpeedCurveCooControl.xaml.cs** - OnDataContextChanged 優化
5. **Views/M8322ca/SpeedCurveCcoControl.xaml.cs** - OnDataContextChanged 優化
6. **Views/M8322ca/SpeedCurveCopControl.xaml.cs** - OnDataContextChanged 優化
7. **Views/M8322ca/SpeedCurveOooControl.xaml.cs** - OnDataContextChanged 優化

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

COO 和 CCO 模式採用底部四欄橫排佈局（XP1 Shutdown/Min → XP1 Shutdown mode → XP1 → XP2），COP 保留原有左側堆疊佈局。

| 元件 | COO | CCO | COP | OOO |
| :--- | :--- | :--- | :--- | :--- |
| **圖表 (Plot)** | `250, 15` (680×450) | `250, 15` (680×450) | `250, 15` (680×450) | `250, 15` (680×450) |
| **高位 (YP2/YP3)** | `10, 25` | `10, 25` | `10, 25` | `10, 25` |
| **RP2 Field** | — | `10, 57` | `10, 180` | — |
| **RP2 RPM** | — | `10, 89` | `10, 220` | — |
| **閉環轉速** | `11.4, 191.5` | `12.4, 215.8` | `10, 255` | — |
| **Min. Duty(%)** | `10, 300` | `13.6, 300.3` | `10, 340` | — |
| **YP1 (%)** | `10, 340` | `12.4, 337.8` | — | `10, 380` |
| **RP1 Field** | `10, 380` | `14.7, 377.3` | `10, 380` | — |
| **RP1 RPM** | `10, 420` | `13.6, 411.5` | `10, 420` | — |
| **XP1 Shutdown/Min** | `10, 479.6` | `14.7, 466.3` | `10, 482` | `17.1, 440.8` |
| **XP1 Shutdown mode(%)** | `242, 481.3` | `257.8, 469` | `10, 525` | `15.7, 482.6` |
| **XP1 (%)** | `474.9, 483.2` | `481.2, 467.8` | `250, 482` | `250, 482` |
| **XP2 (%)** | `705.7, 482` | `707.9, 466.7` | `485, 482` | `485, 482` |
| **XP3 (%)** | — | — | — | `720, 482` |
| **狀態欄 (Status Box)** | `10, 550` (520×80) | `10, 515` (520×80) | `10, 550` (520×80) | `12.8, 534.8` (520×80) |

> **Canvas Size**: COO `1000×700`, CCO `1000×610`, COP `1000×700`, OOO `960×620`
>
> **XP1 Shutdown mode(%) 行為**: 在 Minimum 模式下使用 `IsEnabled = false`（停用/灰顯），不再隱藏（`Visibility.Collapsed`）。適用於所有四種模式。

---

*Consolidated: 2026-02-16 | Updated: 2026-02-16 (COO/CCO bottom row horizontal layout, XP1 Shutdown mode disabled instead of hidden, updated coordinate reference table)*
*Source files: M8322CA_SPEED_CURVE_DOCUMENTATION.md, M8322_RPM_Calculation_Logic.md, SpeedCurve_Performance_Optimization_Summary.md, M8322CA_SpeedCurve_UI_Update_Report.md, M8322CA_SPEED_CURVE_LAYOUT_GUIDE.md, DRAGGABLE_CANVAS_LAYOUT_GUIDE.md, M8322_Dynamic_Binding_Analysis.md, M8322CA_UI_CONVERSION_SUMMARY.md, M8322CA_UI_REFACTOR_REPORT_20260113.md*
