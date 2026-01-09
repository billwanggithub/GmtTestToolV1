# M8322CA Speed Curve & Dynamic Binding Documentation

**Version:** v1.1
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
5. [Dynamic Binding & Logging](#5-dynamic-binding--logging)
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
*   **Conflict Resolution**: A helper method `IsInteractive(source)` prevents drag initiation when clicking on interactive controls like `ComboBox`, `TextBox`, `Button`, or `CheckBox`. This ensures users can still interact with inputs while in Engineering Mode.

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
*   **Curve**: `Start -> (XP1, YP1) -> (XP2, YP2) -> (100, 100)`
*   **Registers Used**: `XP1`, `XP2`, `YP2`, `RP1` (displayed as Min. Duty).
*   **Visual**: Standard curve with vertical jump at XP1 if configured.

#### B. CCO (Close-Close-Open)
*   **Curve**: `Start -> (XP1, RP1) -> (XP2, RP2) -> Jump -> (XP2, YP2) -> (100, 100)`
*   **Registers Used**: Adds `RP2` for intermediate close-loop control.

#### C. COP (Close-Open-Protection)
*   **Curve**: Similar to COO but adds a horizontal **Limit Line**.
*   **Limit Line**: Drawn in Orange at `LimitLevel` derived from RP2.

#### D. OOO (Open-Open-Open)
*   **Curve**: `Start -> (XP1, YP1) -> (XP2, YP2) -> (XP3, YP3) -> (100, 100)`
*   **Register Remapping**:
    *   **RP1** register -> **XP3**.
    *   **RP2** register -> **YP3**.
*   **XP1 Shutdown List**: Uses a custom descending list `{7.82, 4.695, 1.57, 0}` in this mode.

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
Displayed in green read-only boxes.
*   **Formula**: `(RegisterValue * Coeff) * CloseLoopRPM / 100`
*   **Precision**: Rounded to 1 decimal place (`F1`).

---

## 5. Dynamic Binding & Logging

### 5.1 Logging
The system logs key events with the prefix `[M8322CA]`:
*   **Mode Change**: "Speed Curve Mode Changed: COO (0)"
*   **Parameter Change**: "Curve Parameter Changed: XP1 = 15.2%"
*   **Plot Refresh**: "Triggering Plot Refresh..."
*   **RPM Calc**: "RPM Settings Calculated: RP1=1500, RP2=3000"

### 5.2 Dynamic List Updates
*   **OOO Mode**: Dynamically updates `XP1 Shutdown Mode` list to custom values.
*   **FG Ratio**: Syncs with Open/Close Loop settings.
*   **Null-Restore Pattern**: Used to force ComboBox refreshes when underlying ItemLists change.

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
*   **Logic**:
    1.  Clear Plot.
    2.  Calculate X/Y arrays based on current Register Values and Formulas (Mode-aware).
    3.  **Start Segment**: Logic handles `isMinMode` to draw either a flat line at YP1 or a step from 0.
    4.  **Segments**: Draws line segments connecting calculated points.
    5.  `Plot.Refresh()`.

### 7.2 Validation Status
*   **COO**: Layout verified against reference. RP2 hidden. Min Duty added.
*   **OOO**: Custom list verified. Start logic verified. Dashed line style applied.
*   **Interaction**: ComboBox selection working in Engineering Mode.