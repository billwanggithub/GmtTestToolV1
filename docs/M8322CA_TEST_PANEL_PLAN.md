# M8322CA Speed Curve Panel Implementation Plan

## 1. Objective
Implement distinct, precise UI layouts for the 4 Speed Curve profiles (COO, CCO, OOO, COP) in the `M8322ca` module. The implementation will follow the **Draggable Canvas Layout** pattern to allow runtime positioning adjustments to match reference screenshots exactly.

## 2. Architecture

### 2.1 Main Container
*   **File**: `Views/M8322caTestUserControl.xaml`
*   **Responsibility**: 
    *   Host the common Header (Profile Selector, SO Type).
    *   Host the dynamic content area using a `ContentControl`.
    *   Switch between the 4 profile views based on `Field0500` (Speed Curve Register) value.

### 2.2 Profile Views (New)
*   **Directory**: `Views/M8322ca/`
*   **Controls**:
    1.  `SpeedCurveCooControl.xaml`: "Close-Open-Open" layout.
    2.  `SpeedCurveCcoControl.xaml`: "Close-Close-Open" layout.
    3.  `SpeedCurveCopControl.xaml`: "Close-Open-Protection" layout.
    4.  `SpeedCurveOooControl.xaml`: "Open-Open-Open" layout.
*   **Base Pattern**: 
    *   Root `Grid` or `DockPanel`.
    *   `ListBox` with `ItemsPanelTemplate` set to `Canvas`.
    *   `ListBoxItem`s with hardcoded `Canvas.Left`, `Canvas.Top`, `Width`, `Height`.
    *   Code-behind implements drag-and-drop logic for `ListBoxItem`s.

## 3. Implementation Details

### 3.1 Field Mappings (Based on Reference Images)

#### Common Elements
*   **Chart**: Large central plot.
*   **Status Box**: Bottom-left group ("起轉點", "停轉點", etc.).
*   **XP1 Mode**: Bottom-left "Shutdown/Min" selector + Value.

#### Profile Specifics
| Profile | Left Column (Top to Bottom) | Bottom Row (Left to Right) | Key Differences |
| :--- | :--- | :--- | :--- |
| **COO** | YP2, (Green RP2 placeholder?), CloseLoopSpeed, MinDuty, RP1, RP1(Green) | XP1, XP2 | Simpler left column. |
| **CCO** | YP2, RP2, RP2(Green), CloseLoopSpeed, MinDuty, RP1, RP1(Green) | XP1, XP2 | Adds RP2 setting. |
| **COP** | YP2, RP2, RP2(Green), **RpmLimit**, **Latch**, CloseLoopSpeed, MinDuty, RP1, RP1(Green) | XP1, XP2 | Adds Limit/Latch fields. |
| **OOO** | YP3, YP2, YP1 | XP1, XP2, XP3 | Completely different set. Uses XP3/YP3. |

### 3.2 Draggable Canvas Logic
*   **Events**: `PreviewMouseLeftButtonDown`, `PreviewMouseMove`, `PreviewMouseLeftButtonUp` on the `ListBox`.
*   **Logic**: 
    *   Detect click on `ListBoxItem`.
    *   Capture `Canvas.Left/Top`.
    *   Update coordinates on MouseMove.
    *   (Optional) Output coordinates to Debug console on MouseUp for saving.

### 3.3 Styles & Resources
*   **TextBox**: `UpdateSourceTrigger=LostFocus`.
*   **Labels**: Use existing `CompactLabelStyle` / `DisplayValueStyle`.
*   **Field Template**: Reuse `SimpleFieldNodeTemplate` (from `RegisterTemplates.xaml`) wrapped in `CanvasFieldTemplate`.

## 4. Step-by-Step Execution

1.  **Preparation**:
    *   Create directory `Views/M8322ca`.
    *   Define shared `DataTemplates` in `M8322caTestUserControl.xaml` resources or a local dictionary.

2.  **Implementation (Iterative)**:
    *   **Step 1: COO Control**: Create `SpeedCurveCooControl.xaml`. Implement drag logic. Layout YP2, RP1, XP1, XP2, Plot.
    *   **Step 2: CCO Control**: Duplicate COO, add RP2 fields.
    *   **Step 3: COP Control**: Duplicate CCO, add Limit/Latch fields.
    *   **Step 4: OOO Control**: Create `SpeedCurveOooControl`. Layout YP3, YP2, YP1, XP1, XP2, XP3.

3.  **Integration**:
    *   Update `M8322caTestUserControl.xaml` to bind `Field0500` to the View Switcher.
    *   Verify switching works.

4.  **Refinement**:
    *   Adjust initial `Canvas.Left/Top` coordinates to roughly match the provided PNGs.
