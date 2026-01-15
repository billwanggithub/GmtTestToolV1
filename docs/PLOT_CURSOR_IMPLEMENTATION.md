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

### WPF Tooltip Overlay (New)
To provide a more modern and readable UI, we replaced the internal ScottPlot text with a **WPF Canvas-based Tooltip**.

**`Views/PlotViewUserControl.xaml`**
```xml
<Canvas IsHitTestVisible="False">
    <Border x:Name="CursorTooltip" 
            Visibility="{Binding IsCursorTooltipVisible, Converter={StaticResource BoolToVisibilityConverter}}"
            Canvas.Left="{Binding CursorTooltipX}" 
            Canvas.Top="{Binding CursorTooltipY}">
        <TextBlock Text="{Binding CursorTooltipText}" />
    </Border>
</Canvas>
```

### Unified Update Logic (`UpdateCursorDetails`)
We use a unified method to ensure that all UI elements (Tooltip, Status Bar, Measurement Deltas) are synchronized in real-time, whether the mouse is just hovering or actively dragging a cursor.

```csharp
private void UpdateCursorDetails(DataPoint dp)
{
    // 1. Position WPF Tooltip at crosshair intersection
    Pixel pixel = _plot.GetPixel(new Coordinates(dp.X, dp.Y));
    CursorTooltipX = pixel.X + 10;
    CursorTooltipY = pixel.Y + 10;
    CursorTooltipText = ...;

    // 2. Update Status Bar
    CursorStatusText = $"Cursor: {dp.X}, {dp.Y}";

    // 3. Update Measurement C0/C1 Deltas
    if (crosslines[0].point != null && crosslines[1].point != null) {
        // Recalculate Delta X/Y...
    }
}
```

### Event Handling State Machine

The interaction is handled in three phases:

#### Phase 1: Mouse Down (`OnChartMouseDown`)
1.  **Double-Click Check**: If detected, trigger `_plot.Axes.AutoScale()`.
2.  **Hit Testing**: Check if the mouse is hovering over a vertical line using magnetic snap (200px range).
3.  **State Transition**: If a line is hit, set `PlottableBeingDragged = line` and capture the mouse. Otherwise, start Panning or Zooming.

#### Phase 2: Mouse Move (`OnChartMouseMove`)
1.  **Tracking Cursor (Hover)**: 
    - Find the nearest data point in the **Selected Signal** using a distance check.
    - Update `cursorMarker.Location`.
    - Call `UpdateCursorDetails()` to sync Tooltip and Status Bar.
2.  **Dragging**: 
    - If dragging a crossline, snap its X-position to the mouse X.
    - Find the corresponding Y-value on the signal curve.
    - Update the **Delta Annotation** and call `UpdateCursorDetails()` for real-time feedback.
3.  **Panning**: Adjust axis limits if in pan mode.

#### Phase 3: Mouse Up / Leave
1.  **Mouse Up**: Release any dragged objects (`PlottableBeingDragged = null`) and capture.
2.  **Mouse Leave**: Hide the WPF Tooltip (`IsCursorTooltipVisible = false`) when the mouse exits the plot area.

## 5. Summary of Key UX Improvements

1.  **Snap-to-Data**: The crosslines don't just float; they visually snap to the actual signal data points (Y-value), ensuring measurements are valid.
2.  **High-Visibility Tooltip**: The WPF Tooltip provides better contrast and rendering compared to ScottPlot text plottables.
3.  **Real-time Synchronization**: Tooltip and Status Bar are updated during dragging, providing instant feedback on measurements.
4.  **Large Hit Area**: Magnetic snap for cursors was increased to 200px to make them much easier to grab.
5.  **Auto-Calculation**: Deltas are updated in real-time as you drag, no manual calculation needed.

```