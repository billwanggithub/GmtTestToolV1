# M8322CA Speed Curve UI Conversion Summary

**Date:** 2026-01-09
**Module:** M8322CA / Speed Curve Tuning

## 1. Objective
To implement distinct, high-fidelity UI layouts for the four M8322CA Speed Curve profiles (COO, CCO, OOO, COP) that match reference design documents exactly. The implementation utilizes a "Draggable Canvas" pattern to allow developers to fine-tune element positions at runtime without recompiling.

## 2. Architectural Changes

### 2.1 Parent Container Refactoring
*   **File:** `Views/M8322caTestUserControl.xaml`
*   **Change:** Replaced the static "Speed Curve" tab content with a dynamic `ContentControl`.
*   **Logic:** The view now switches its content template automatically based on the `Field0500` (Speed Curve Mode) register value:
    *   0 -> `SpeedCurveCooControl`
    *   1 -> `SpeedCurveCcoControl`
    *   2 -> `SpeedCurveOooControl`
    *   3 -> `SpeedCurveCopControl`

### 2.2 New Profile Controls
Created four dedicated UserControls in `Views/M8322ca/`, each implementing the specific layout logic for its mode:

1.  **SpeedCurveCooControl (Close-Open-Open)**
    *   **Layout:** Standard Y-Axis controls (YP2, RP1) on the left.
    *   **Plot:** Green line, standard 3-point curve.
    
2.  **SpeedCurveCcoControl (Close-Close-Open)**
    *   **Layout:** Adds `RP2` setting to the left column.
    *   **Plot:** Standard curve (conceptually Close-Close transition).

3.  **SpeedCurveCopControl (Close-Open-Protection)**
    *   **Layout:** Adds `RPM Limit` and `Latch` settings.
    *   **Plot:** Draws an additional **Orange Horizontal Line** to represent the RPM Protection Limit.

4.  **SpeedCurveOooControl (Open-Open-Open)**
    *   **Layout:** Significantly different X/Y axis controls (XP3, YP3).
    *   **Logic:** Remaps `RP1` register to `XP3` and `RP2` register to `YP3` in both UI and Plotting logic.
    *   **Plot:** Blue line, 4-point curve (0,0 -> XP1,YP1 -> XP2,YP2 -> XP3,YP3).

## 3. Technical Implementation

### 3.1 Draggable Canvas Pattern
To satisfy the requirement for "exact" positioning matching reference images, we implemented a Drag-and-Drop system:
*   **Container:** `ListBox` with `ItemsPanel` set to `Canvas`.
*   **Items:** UI elements (TextBoxes, ComboBoxes, Plots) are wrapped in `ListBoxItem` containers.
*   **Positioning:** Coordinates (`Canvas.Left`, `Canvas.Top`) are hardcoded in XAML but can be overridden by dragging.
*   **Interaction:** 
    *   **Engineering Mode Only:** Dragging is enabled only when `IsUserMode` is false.
    *   **Code-Behind:** Handles `PreviewMouseLeftButtonDown` and `MouseMove` to update Canvas coordinates in real-time.

### 3.2 ScottPlot 5 Integration
*   Plots are rendered using `ScottPlot.WPF`.
*   **Live Updates:** The `M8322caViewModel` exposes a `RequestPlotUpdate` action.
*   **Triggering:** When any relevant register field (XP1, XP2, YP1, etc.) changes, the ViewModel triggers the update event.
*   **Rendering:** Each UserControl subscribes to this event and redraws the scatter plot using the mathematical formulas specific to its mode.

## 4. How to Adjust Layouts
1.  Run the application.
2.  Ensure you are **NOT** in User Mode (or switch to Engineering Mode if implemented).
3.  Navigate to the **M8322CA Test Panel** -> **Speed Curve** tab.
4.  Select the desired mode (e.g., COO).
5.  **Click and Drag** any UI element (Textboxes, Labels, Plot) to the desired position.
6.  (Optional) To persist changes, note the final coordinates (or implement a saving mechanism) and update the XAML `Canvas.Left/Top` properties.

## 5. Recent Fixes (2026-01-09 Afternoon Update)

### 5.1 COO Mode Layout Fixes
*   **Removed RP2**: Hidden RP2 field and value box in COO mode as per requirement.
*   **Added Min. Duty**: Renamed 'YP1' to 'Min. Duty(%)' in UI for COO/COP modes.
*   **Right Y-Axis**: Enabled secondary Y-axis for RPM display in COO/CCO/COP modes.

### 5.2 OOO Mode Logic Fixes
*   **Custom Lists**: Implemented the correct inverted formula for 'XP2' (Base 75%) and the custom descending list for 'XP1 Shutdown Mode' ({7.82, 4.695, 1.57, 0}).
*   **Start Logic**: Fixed plotting to show a 'Step' behavior in Shutdown Mode (0 -> Start -> YP1) and 'Flat' behavior in Min Mode.
*   **Visuals**: Changed line style to **Dashed** for OOO mode.

### 5.3 Interaction Fixes
*   **ComboBox Bug**: Resolved an issue where ComboBoxes were unclickable in Engineering Mode due to the drag layer capturing events. Added 'IsInteractive' hit-testing.
*   **Logging**: Added comprehensive logging for parameter changes and plot refreshes.
*   **RPM Sync**: Fixed an issue where changing the Close Loop Speed ComboBox did not trigger an RPM display update.

