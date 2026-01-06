# Cursor and Measurement System Implementation Guide

This document illustrates the architecture and implementation details of the interactive cursor and measurement system in the GmtTestTool plot module.

## 1. Overview

The cursor system transforms the static plot into an interactive measurement tool. It provides two key features:
1.  **Tracking Cursor**: Automatically snaps to the nearest data point on the selected signal.
2.  **Measurement Cursors (C0, C1)**: Draggable vertical lines that calculate and display $\Delta X$ and $\Delta Y$ differences.

The implementation follows the **MVVM pattern**, keeping the UI logic in the ViewModel while forwarding raw mouse events from the View.

## 2. Architecture

### Data Models
We utilize a dedicated model to encapsulate the visual elements of a single measurement cursor.

**`Models/CrosslineModel.cs`**
```csharp
public class CrosslineModel
{
    public VerticalLine vLine;      // The draggable part
    public HorizontalLine hLine;    // Follows the data point Y-value
    public Text xText;              // Label at the top (e.g., "C0")
    public Annotation xAnnotation;  // Detailed info block
    public DataPoint? point;        // The actual data coordinates
}
```

### Centralized Resources
Hardcoded strings and colors are strictly prohibited.

**`Models/PlotConstants.cs`**
```csharp
public static class PlotConstants
{
    public const int CursorDoubleClickThresholdMs = 500;
    public static readonly Color CursorMarkerColor = Colors.Red;
    public static readonly Color CursorCrossLineColor = Colors.DarkCyan;
}
```

**`Models/PlotMessages.cs`**
```csharp
public static class CursorFormatStrings
{
    // Format: X, Y
    public const string CoordinatesFormat = "{0:N4}, {1:N1}"; 
    // Format: C0: ..., C1: ..., Delta: ...
    public const string AnnotationFormat = "C0: {2:N4}, {3:N1}\nC1: {4:N4}, {5:N1}\n\u0394X: {6:N4}\n\u0394Y: {7:N1}";
}
```

## 3. View Implementation (`PlotViewUserControl.xaml`)

A critical UX decision was made to bind mouse events **directly to the `WpfPlot` control** instead of the root `UserControl`. This prevents the cursor logic (which often captures the mouse) from interfering with toolbar buttons.

```xml
<scott:WpfPlot Name="WpfPlot1" 
               Grid.Row="1"
               PreviewMouseDown="WpfPlot1_MouseDown"
               MouseMove="WpfPlot1_MouseMove"
               MouseUp="WpfPlot1_MouseUp"
               MouseWheel="WpfPlot1_MouseWheel">
</scott:WpfPlot>
```

In the code-behind (`.xaml.cs`), we simply forward these events to the ViewModel:

```csharp
private void WpfPlot1_MouseMove(object sender, MouseEventArgs e)
{
    if (_viewModel == null) return;
    // Pass the control reference to allow coordinate translation
    _viewModel.OnChartMouseMove(sender, e, WpfPlot1); 
}
```

## 4. ViewModel Logic (`PlotViewModel.cs`)

The core logic resides here. It handles initialization, state management, and the mouse event state machine.

### Initialization (`InitCursor`)
Called once during setup. It creates the ScottPlot Plottables (Markers, Lines, Text) and hides them by default.

```csharp
private void InitCursor()
{
    // 1. Create Tracking Marker
    cursorMarker = _plot.Add.Marker(0, 0, MarkerShape.OpenCircle);
    
    // 2. Create Crosslines (C0 and C1)
    for (int i = 0; i < 2; i++) {
        crosslines[i] = new CrosslineModel();
        // ... configure colors and line styles ...
        crosslines[i].vLine.IsDraggable = true; // Key property
    }
}
```

### Event Handling State Machine

The interaction is handled in three phases:

#### Phase 1: Mouse Down (`OnChartMouseDown`)
1.  **Double-Click Check**: If detected, trigger `_plot.Axes.AutoScale()`.
2.  **Hit Testing**: Check if the mouse is hovering over a vertical line using `_plot.GetCoordinateRect` and `IsUnderMouse`.
3.  **State Transition**: If a line is hit, set `PlottableBeingDragged = line` and capture the mouse. Otherwise, start Panning or Zooming.

#### Phase 2: Mouse Move (`OnChartMouseMove`)
1.  **Tracking Cursor**: 
    - Find the nearest data point in the **Selected Signal** using a distance check.
    - Update `cursorMarker.Location` and `cursorText`.
2.  **Dragging**: 
    - If dragging a crossline, snap its X-position to the mouse X.
    - Find the corresponding Y-value on the signal curve.
    - Update the **Delta Annotation** with $(\Delta X, \Delta Y)$.
3.  **Panning**: Adjust axis limits if in pan mode.

#### Phase 3: Mouse Up (`OnChartMouseUp`)
1.  Release any dragged objects (`PlottableBeingDragged = null`).
2.  Release mouse capture to restore normal UI interaction.

### Coordinate Mapping

We convert between **Screen Pixels** and **Plot Coordinates**:

```csharp
// From Screen to Plot
Pixel mousePixel = new Pixel(e.GetPosition(control).X, e.GetPosition(control).Y);
Coordinates mouseLocation = _plot.GetCoordinates(mousePixel);

// From Plot to Screen (for hit testing)
CoordinateRect rect = _plot.GetCoordinateRect(mousePixel, radius: 10);
```

## 5. Summary of Key UX Improvements

1.  **Snap-to-Data**: The crosslines don't just float; they visually snap to the actual signal data points (Y-value), ensuring measurements are valid.
2.  **Scoped Events**: Moving events to `WpfPlot` solved the "hard-to-click toolbar" bug.
3.  **Large Hit Area**: The toolbar buttons were enhanced with padding and hover effects.
4.  **Auto-Calculation**: Deltas are updated in real-time as you drag, no manual calculation needed.

```