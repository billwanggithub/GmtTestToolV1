# Rectangle Zoom (選框放大) Known Issue

**Date:** 2026-01-18
**Status:** Pending Fix

## Description
The "Rectangle Zoom" (Box Zoom) feature implemented in `PlotViewModel.cs` has remaining issues that need to be addressed. The basic logic for drawing the rectangle and setting the axis limits was added, but the user reported "some problem" during testing.

## Current Implementation
- **Mode:** `PlotInteractionMode.ZoomingRect`
- **Trigger:** Right-click drag in **Non-Cursor Mode**.
- **Logic:**
  - `HandleInteractionStart`: Detects right-click + non-cursor mode.
  - `HandleZoomingRect`: Updates `_zoomRect` dimensions visually.
  - `ApplyZoomRect`: Calculates new limits and calls `_plot.Axes.SetLimits`.
  - **Auto-Scale:** Disables `IsAutoYAxisEnabled` upon zoom.

## Potential Areas to Investigate
1.  **Coordinate Conversion:** Ensure `GetCoordinates` is returning correct values relative to the correct axes (Left vs Right). Currently, it might be using default axes which could be problematic if the user is mentally mapping to a secondary axis.
2.  **Zoom Logic Conflict:** Interaction with `ApplyAxisLimits` loop. If `ApplyAxisLimits` runs immediately after valid limits are set but before `IsAutoYAxisEnabled` is effectively cleared in the render loop, it might reset the zoom.
3.  **Visual Glitches:** The rectangle might persist or flicker.
4.  **Axis Sync:** `LeftYAxisMin/Max` properties might not be perfectly complying with the visual zoom if `_plot.Axes.SetLimits` behaves differently than expected (e.g. constraints).
5.  **Reverse Dragging:** Dragging from bottom-right to top-left might produce negative width/height in calculations if `Math.Min/Max` logic isn't robust (current code looks okay with Min/Max, but worth checking corner cases).

## Next Steps
- Debug `ApplyZoomRect` to see if calculated limits match screen expectations.
- Verify behavior when multiple signals using different Y-axes are present.
- Check if `ReleaseMouseCapture` is firing reliably.
