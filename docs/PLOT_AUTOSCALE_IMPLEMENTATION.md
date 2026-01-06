# Auto-scaling and Axis Management Guide

This document explains the implementation and optimization of the auto-scaling and axis limit management system in the GmtTestTool plot module.

## 1. Overview

The auto-scaling system ensures that data is always visible and appropriately framed within the plot area. It supports:
1.  **Unified Auto-scaling**: Synchronized Y-axis adjustment for multiple signals.
2.  **Dual Y-Axes**: Independent scaling for Left (Primary) and Right (Secondary) axes.
3.  **Interactive Auto-scale**: Instant fit-to-view via double-click.
4.  **Optimized Margin Logic**: Adding visual buffers to prevent data from touching the plot boundaries.

## 2. Architecture & Data Flow

### ViewModel Properties
Auto-scaling is driven by observable properties in `PlotViewModel.cs`:

```csharp
[ObservableProperty]
private bool _isAutoYAxisEnabled = true;

[ObservableProperty]
private double _leftYAxisMax = 1.2;

[ObservableProperty]
private double _leftYAxisMin = -1.2;
// ... same for Right axis
```

### The Render Loop Integration
Auto-scaling is executed within the **30 FPS Render Tick** to ensure that axis limits update alongside new incoming data points.

```csharp
private void OnRenderTick(object? sender, EventArgs e)
{
    // ... process data ...
    if (_needsRefresh || hasNewData)
    {
        ApplyAxisLimits(); // The core scaling logic
        _refreshAction?.Invoke();
    }
}
```

## 3. Implementation Details

### Core Logic: `ApplyAxisLimits()`
This method identifies visible signals and calculates the appropriate boundaries.

1.  **X-Axis**: Always scales to the full range of visible data across all signals.
2.  **Y-Axes**: Iterates through signals assigned to either the Left or Right axis and calls `AutoFitY`.

```csharp
private void ApplyAxisLimits()
{
    var visibleSignals = Signals.Where(s => s.IsVisible && s.DisplayData.Count > 0).ToList();

    if (IsAutoYAxisEnabled)
    {
        // Fit Left Axis
        var leftSignals = visibleSignals.Where(s => !s.UseRightAxis).ToList();
        AutoFitY(_plot.Axes.Left, leftSignals);

        // Fit Right Axis
        var rightSignals = visibleSignals.Where(s => s.UseRightAxis).ToList();
        AutoFitY(_plot.Axes.Right, rightSignals);
    }
}
```

### Margin Calculation: `AutoFitY()`
To provide a professional "oscilloscope" feel, we don't just set the limits to the min/max of the data. We add a **5% margin**.

```csharp
private void AutoFitY(ScottPlot.IYAxis axis, List<PlotSignal> signals)
{
    // 1. Calculate absolute Min/Max
    double min = signals.SelectMany(s => s.DisplayData).Min(p => p.Y);
    double max = signals.SelectMany(s => s.DisplayData).Max(p => p.Y);

    // 2. Handle flat lines (prevent division by zero or invalid ranges)
    if (Math.Abs(max - min) < 1e-9) { max += 1.0; min -= 1.0; }

    // 3. Add 5% padding
    double range = max - min;
    double margin = range * 0.05;

    // 4. Apply to the specific axis
    _plot.Axes.SetLimitsY(min - margin, max + margin, axis);
}
```

## 4. Interaction & Triggers

### Double-Click Trigger
As learned from the `test_scottplot5` reference, we implemented a 500ms threshold check in `OnChartMouseDown`.

```csharp
if ((now - lastClickTime).TotalMilliseconds <= PlotConstants.CursorDoubleClickThresholdMs)
{
    _plot.Axes.AutoScale(); // ScottPlot internal quick-fit
    IsAutoYAxisEnabled = true; // Sync our internal state
    RequestRefresh();
}
```

### Manual Overrides
When `IsAutoYAxisEnabled` is `false`, the UI allows users to input specific values. These values are applied via `UpdateAxisLimits()`, which calls the same `ApplyAxisLimits()` logic but skips the calculation step in favor of the manual properties.

## 5. Performance Optimizations

1.  **DisplayData vs. RawData**: Auto-scaling is performed on `DisplayData` (decimated points). This is significantly faster than scanning `RawData` which may contain millions of points.
2.  **Throttling**: Calculation happens only once per frame (every 33ms), regardless of how many data points arrived in the buffer.
3.  **Lazy Refresh**: Scaling flags (`_needsAutoScale`) are used to ensure we don't re-calculate limits if neither the data nor the axis settings have changed.
