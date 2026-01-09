# M8322CA Speed Curve & Dynamic Binding Documentation

**Version:** v1.0
**Date:** 2026-01-09
**Consolidated from:** 
* `M8322CA_SPEED_CURVE_IMPLEMENTATION_PLAN.md`
* `M8322caViewModel_Dynamic_Binding_Implementation_Plan.md`
* `M8322CA_TEST_PANEL_PLAN.md`
* `M8322CA_UI_CONVERSION_SUMMARY.md`
* `M8322C_BitModel_VariableModel_Reference.md`
* `M8322_Dynamic_Binding_Analysis.md`

---

## 📑 Table of Contents

1. [Overview](#1-overview)
2. [UI Architecture (Draggable Canvas)](#2-ui-architecture-draggable-canvas)
3. [Speed Curve Profiles & Logic](#3-speed-curve-profiles--logic)
4. [Mathematical Formulas](#4-mathematical-formulas)
5. [Dynamic Binding Mechanism](#5-dynamic-binding-mechanism)
6. [Register & Field Reference](#6-register--field-reference)
7. [Implementation Details](#7-implementation-details)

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
*   **File**: `Views/M8322caTestUserControl.xaml`
*   **Role**: Orchestrator. Switches content based on `Field0500` (Speed Curve Mode).
*   **Header**: Contains global settings (`Speed Curve Mode`, `SO Type`) that persist across views.

### 2.2 Profile Views
Located in `Views/M8322ca/`. Each view corresponds to a specific Speed Curve Mode.

| View | Mode | Description |
| :--- | :--- | :--- |
| `SpeedCurveCooControl.xaml` | **COO** (Close-Open-Open) | Standard 3-point curve. |
| `SpeedCurveCcoControl.xaml` | **CCO** (Close-Close-Open) | Adds `RP2` setting for Close-Close transition. |
| `SpeedCurveCopControl.xaml` | **COP** (Close-Open-Protection) | Adds `RPM Limit` line and settings. |
| `SpeedCurveOooControl.xaml` | **OOO** (Open-Open-Open) | Uses unique `XP3`/`YP3` logic (remapped registers). |

### 2.3 Technical Pattern
*   **Container**: `ListBox` with `ItemsPanel` set to `Canvas`.
*   **Items**: UI elements (TextBoxes, Plots) are `ListBoxItem`s with absolute `Canvas.Left/Top`.
*   **Dragging**: Enabled in code-behind when `IsUserMode == false`.

---

## 3. Speed Curve Profiles & Logic

### 3.1 Common Logic
*   **Plotting**: All curves start at `(0,0)`.
*   **X-Axis**: Represents Duty Cycle (%).
*   **Y-Axis**: Represents RPM (%).

### 3.2 Mode Specifics

#### A. COO (Close-Open-Open)
*   **Curve**: `(0,0) -> (XP1, RP1) -> (XP2, YP2) -> (100, 100)`
*   **Registers Used**: `XP1`, `XP2`, `YP2`, `RP1` (effective YP1).
*   **Note**: `YP1` register is often hidden/unused in UI, effectively using `RP1`.

#### B. CCO (Close-Close-Open)
*   **Curve**: `(0,0) -> (XP1, RP1) -> (XP2, YP2) -> (100, 100)`
*   **Registers Used**: Adds `RP2` for intermediate close-loop control.

#### C. COP (Close-Open-Protection)
*   **Curve**: Similar to COO but adds a horizontal **Limit Line**.
*   **Limit Line Y**: Derived from `RP2` (remapped as Limit Level).
*   **Visual**: Orange line at `LimitLevel`.

#### D. OOO (Open-Open-Open)
*   **Curve**: `(0,0) -> (XP1, YP1) -> (XP2, YP2) -> (XP3, YP3) -> (100, 100)`
*   **Register Remapping**:
    *   **RP1** register becomes **XP3**.
    *   **RP2** register becomes **YP3**.
    *   Formulas for `XP3`, `YP2`, `XP2` are inverted/changed.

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
| **XP2** | `Field0600` | `75 - (val * 3.128)` | Formula Changed |
| **YP2** | `Field0800` | `75 - (63 - val) * 0.782` | Formula Changed |

---

## 5. Dynamic Binding Mechanism

The `M8322caViewModel` handles complex dependencies where one register change affects multiple UI properties or lists.

### 5.1 Bidirectional Bit-Mapping
Used for synthetic properties composed of multiple bits scattered across registers.

*   **Guard Flags**: `_isUpdatingKp`, etc., prevent infinite loops.
*   **Pattern**:
    ```csharp
    // UI -> Bits
    partial void OnSyntheticPropChanged(int? val) {
       _isUpdating = true;
       Bit1.NumericValue = ...;
       Bit2.NumericValue = ...;
       _isUpdating = false;
    }
    
    // Bits -> UI (in OnFieldPropertyChanged)
    if (sender == Bit1 || sender == Bit2) {
       _isUpdating = true;
       SyntheticProp = Calc(Bit1, Bit2);
       _isUpdating = false;
    }
    ```

### 5.2 Dynamic List Updates
Used when the available options in a ComboBox depend on another register.

*   **AlignSpeed List**: Depends on `AlignCycle`.
*   **OutputDutyChangeTime**: Depends on `OptionSsDouble`.
*   **Pattern**: Use **Null-Restore** to force ComboBox refresh.
    ```csharp
    var oldVal = Field.NumericValue;
    Field.ItemList = NewList;
    Field.NumericValue = null; // Force reset
    Field.NumericValue = oldVal; // Restore
    ```

---

## 6. Register & Field Reference

### 6.1 Critical M8322C Fields

| Field Name | Register | Bit | ViewModel Prop | Description |
| :--- | :--- | :--- | :--- | :--- |
| **FanCurveMode** | 0x05 | [0:1] | `Field0500` | COO/CCO/OOO/COP Selector |
| **XP1** | 0x05 | [2:6] | `Field0502` | Input Point 1 |
| **XP2** | 0x06 | [0:3] | `Field0600` | Input Point 2 |
| **YP1** | 0x07 | [0:5] | `Field0700` | Output Point 1 |
| **YP2** | 0x08 | [0:5] | `Field0800` | Output Point 2 |
| **RP1** | 0x09 | [0:5] | `Field0900` | Max Speed / **XP3** (OOO) |
| **RP2** | 0x0A | [0:5] | `Field0A00` | Max Speed / **YP3** (OOO) |
| **SO Type** | 0x04 | [0:2] | `Field0400` | Speed Output Type |
| **OptionSsDouble**| 0x02 | [6] | `Field0206` | Soft Start Time Double |

---

## 7. Implementation Details

### 7.1 Plotting Logic
*   **Trigger**: `RequestPlotUpdate` action in ViewModel.
*   **Subscribers**: Profile Views (`.xaml.cs`) subscribe to this action.
*   **Logic**:
    1.  Clear Plot.
    2.  Calculate X/Y arrays based on current Register Values and Formulas (Mode-aware).
    3.  `Plot.Add.Scatter(xs, ys)`.
    4.  `Plot.Refresh()`.

### 7.2 M8322C vs BA/BB Differences
*   **REG02**: Completely redefined in M8322C (7 new control bits).
*   **OOO Mode**: Formulas are inverted in M8322C.
*   **PWM Freq Options**: Different order and values.
*   **IPD Test Mode**: M8322C has a specific backdoor bit (0x82[4]).

### 7.3 Validation
*   **Unit Tests**: Verify bidirectional binding logic (UI <-> Bits).
*   **Integration Tests**: Verify layout switching and plotting correctness.
*   **Manual Verification**: Drag UI elements to match reference images in Engineering Mode.
