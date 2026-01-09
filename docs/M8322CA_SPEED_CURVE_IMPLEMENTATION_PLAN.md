# M8322CA Speed Curve Implementation Plan

## 1. Overview
This document outlines the complete implementation strategy for the M8322CA Speed Curve module. It covers the UI architecture using the "Draggable Canvas" pattern, the mathematical logic for register-to-curve calculations, and the plotting mechanism using ScottPlot 5.

## 2. UI Layout Architecture

### 2.1 Parent Container
*   **File**: `Views/M8322caTestUserControl.xaml`
*   **Role**: Orchestrator.
*   **Top Bar**: Hosts global settings that persist across profiles:
    *   **Speed Curve Mode** (`Field0500`: COO, CCO, OOO, COP).
    *   **SO Type** (`Field0400`).
*   **Content Area**: A `ContentControl` that dynamically switches its `ContentTemplate` or `Child` based on the `Speed Curve Mode`.

### 2.2 Child Profile Views (Draggable Canvas)
Each profile has a dedicated UserControl in `Views/M8322ca/` to match the specific reference layouts exactly.
*   **Common Pattern**: `ListBox` with `Canvas` panel + Hardcoded `Canvas.Left/Top`.

#### A. COO (Close-Open-Open)
*   **Layout Strategy**:
    *   **Left Column**: YP2 -> (Gap) -> CloseLoopSpeed -> MinDuty -> RP1 -> RP1(Green).
    *   **Bottom Row**: XP1 -> XP2.
    *   **Center**: Plot.
*   **Registers**: `Field0800`(YP2), `Field0900`(RP1), `Field0502`(XP1), `Field0600`(XP2).

#### B. CCO (Close-Close-Open)
*   **Layout Strategy**:
    *   **Left Column**: YP2 -> RP2 -> RP2(Green) -> CloseLoopSpeed -> MinDuty -> RP1 -> RP1(Green).
    *   **Bottom Row**: XP1 -> XP2.
*   **Registers**: Adds `Field0A00`(RP2).

#### C. COP (Close-Open-Protection)
*   **Layout Strategy**:
    *   **Left Column**: YP2 -> RP2 -> RP2(Green) -> **RPM Limit** -> **Latch** -> CloseLoopSpeed -> MinDuty -> RP1 -> RP1(Green).
    *   **Bottom Row**: XP1 -> XP2.
*   **Registers**: Adds `Field0B00`(RPM Limit), `Field0104`(Latch).

#### D. OOO (Open-Open-Open)
*   **Layout Strategy**:
    *   **Left Column**: **YP3** -> YP2 -> YP1.
    *   **Bottom Row**: XP1 -> XP2 -> **XP3**.
*   **Mapping Changes**:
    *   `Field0900` (normally RP1) becomes **XP3**.
    *   `Field0A00` (normally RP2) becomes **YP3**.
    *   `Field0800` (YP2) calculation formula changes (Base 75%).

## 3. Calculation Logic (ViewModel)

### 3.1 Register to Percentage Formulas
The `M8322caViewModel` handles the conversion from Register Values (0-63, 0-31 etc.) to Display Percentages.

| Parameter | Register | Formula (Standard) | Formula (OOO Mode) |
| :--- | :--- | :--- | :--- |
| **XP1** | `Field0502` | `val * 1.564` | Same |
| **XP2** | `Field0600` | `val * 3.128 + 53.08` | Same |
| **XP3** | `Field0900` | N/A (is RP1) | `100 - (63 - val) * 0.782` |
| **YP1** | `Field0700` | `val * 0.782` | Same |
| **YP2** | `Field0800` | `val * 0.782 + 50.734` | `75 - (63 - val) * 0.782` |
| **YP3** | `Field0A00` | N/A (is RP2) | `val * 0.782 + 50.734` |
| **RP1** | `Field0900` | `val * 0.782` | N/A (is XP3) |
| **RP2** | `Field0A00` | `val * 0.782 + 50.734` | N/A (is YP3) |

### 3.2 Synthetic Values
*   **Start/Stop Points**: Calculated based on `XP1` and `Field0806` (XP1 Shutdown Mode).
*   **RPM Settings**: Calculated strings (e.g., "100.0%") for green read-only boxes.

## 4. Plotting & Refresh Mechanism

### 4.1 Data Flow
1.  **User Action**: User changes a ComboBox value (e.g., XP1).
2.  **ViewModel Update**:
    *   `FieldModel.NumericValue` changes.
    *   `OnFieldPropertyChanged` triggers.
    *   `UpdateSpeedCurvePoints()` is called.
    *   **Action Trigger**: `RequestPlotUpdate?.Invoke()` is fired.
3.  **View Update**:
    *   Code-behind (`.xaml.cs`) subscribes to `RequestPlotUpdate`.
    *   Calls `DrawSpeedCurve()` method.

### 4.2 Curve Generation Logic (`DrawSpeedCurve`)
The View will generate `(X, Y)` coordinates based on current ViewModel values.

#### Standard Modes (COO, CCO, COP)
*   **Point 0**: (0, 0)
*   **Point 1 (Start)**: (StartDuty, 0)
*   **Point 2 (XP1)**: (XP1, YP1)
*   **Point 3 (XP2)**: (XP2, YP2)
*   **Point 4 (End)**: (100, 100) or (100, RP2_Limit) depending on mode.
*   *Note*: CCO adds intermediate points for the "Close-Close" transition if YP1/XP1 define the first segment.

#### OOO Mode
*   **Point 0**: (0, 0)
*   **Point 1**: (XP1, YP1)
*   **Point 2**: (XP2, YP2)
*   **Point 3**: (XP3, YP3)
*   **Point 4**: (100, 100)

### 4.3 ScottPlot Integration
*   **Library**: `ScottPlot 5`.
*   **Setup**:
    *   `WpfPlot.Plot.Axes.SetLimits(0, 105, 0, 105)`.
    *   `WpfPlot.Plot.Add.ScatterLine(xs, ys)`.
    *   **Markers**: Add draggable markers (optional) or static highlights at key points (XP1, XP2).
    *   **Styling**: Green dashed line for Open Loop, Solid line for Close Loop (if distinguishing is required).

## 5. File Checklist

| File | Status | Description |
| :--- | :--- | :--- |
| `Views/M8322caTestUserControl.xaml` | **Modify** | Add profile switcher. |
| `Views/M8322ca/SpeedCurveCooControl.xaml` | **Create** | COO Layout. |
| `Views/M8322ca/SpeedCurveCcoControl.xaml` | **Create** | CCO Layout. |
| `Views/M8322ca/SpeedCurveCopControl.xaml` | **Create** | COP Layout. |
| `Views/M8322ca/SpeedCurveOooControl.xaml` | **Create** | OOO Layout. |
| `ViewModels/M8322caViewModel.cs` | **Modify** | Ensure `RequestPlotUpdate` logic is robust. |
