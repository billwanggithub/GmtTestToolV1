# Plot Module using ScottPlot

## Description

This module provides a high-performance, oscilloscope-like plotting interface using **ScottPlot 5**. It is designed to visualize live data streams, similar to instruments like Tektronix or LeCroy oscilloscopes, integrated within the GmtTestTool MVVM architecture.

## Features

- **Live Data Support**: Efficiently handles streaming data, appending new points to the end.
- **High Performance**: Optimized for large datasets using ScottPlot's `SignalXY` or specialized data loggers.
- **Variable X-Interval**: Supports non-uniform sampling rates (X, Y pairs).
- **Multiple Signals**: Supports multiple `SignalXY` plots simultaneously.
- **Oscilloscope Cursors**:
    - Two draggable markers (Cursor A, Cursor B).
    - **Targeted Snapping**: Cursors automatically snap to the nearest data point of a user-selected signal.
    - **Real-time Tooltips**:
        - Shows precise X, Y values at the cursor center.
        - **Dynamic Visibility**: Tooltips are only visible while dragging the cursor to keep the view clean.
        - **Visual Style**: Transparent background with a border color matching the cursor (Cyan/Magenta).
    - Automatic calculation of Delta X (ΔX) and Delta Y (ΔY) between markers.
- **Zoom & Navigation**:
    - **Zoom Box**: Left-click drag to select an area to zoom into (with visual blue rectangle feedback).
    - **Reset Zoom**: One-click command to auto-scale axes and restore view.
- **Visual Controls**:
    - Toggle Markers (On/Off).
    - Toggle Legend (On/Off).
    - Toggle Grid (On/Off) with improved visibility.
    - Toggle Outline (On/Off) with color customization.
    - Toggle Crosshairs on markers.
    - **Interactive Context Menu**:
        - **Standard Features**: Save Image, Copy to Clipboard, **Export CSV**, and Open in New Window.
        - **Data Management**: Clear All Data command.
        - **Localization**: Full Traditional Chinese (zh-TW) and English support for all menu items.
        - **Navigation Help**: Integrated guide for Pan, Zoom, Zoom Box, and Wheel interactions.
        - **Fit All**: Quick command to restore auto-scale view.
    - Auto-scale Y-axis toggle.
    - **Reset Zoom** button.
    - **Appearance Settings**:
        - Grid Color, Outline Color & Background Color customization (Hex input or **Color Picker**).
        - Independent Cursor Size and Data Point Size sliders.
        - Plot Line Width slider.
    - **Data & Axis Settings**:
        - Customizable X and Y Axis Labels.
        - **FIFO Max Points**: Automatic trimming of old data when limit is reached.
    - **Manual Y-Axis Control**: Input fields for Max and Min values when auto-scale is disabled.
    - **Real-time File Logging**: Automatically save incoming live data stream to a file (filename defined at creation).
    - Live Refresh toggle (Pause/Resume).
- **Performance Management**:
    - "Max Display Points" setting to manage memory and render speed.
    - Real-time counter of currently displayed points.

## API / ViewModel Interface

The `PlotViewModel` will expose the following capabilities:

- `AddSignal(string name, bool useRightAxis, string? logFilePath = null)`: Create a new plot trace with optional file logging.
- `DeleteSignal(string name)`: Remove a specific trace.
- `UpdateSignalData(string signalName, IEnumerable<Coordinates>? data)`: Batch update a signal's data. If `data` is null, clears the signal.
- `AddDataPoint(string signalName, double x, double y)`: Append live data (handles FIFO trimming).
- `ClearAllData()`: Reset all buffers.
- `ResetZoom()`: Fit all data into view.
- `ConfigureAxis(string label, string title)`: Customize chart appearance.
- `ExportPlotImage(string filePath)`: Save the current view as PNG/JPG.
- `ExportDataCsv(string filePath)`: Dump current buffers to CSV.

## Implementation Status: Completed

### 1. Dependencies
- **ScottPlot.WPF** (v5.1.57) - Added to `GmtTestTool.csproj`.

### 2. Architecture (MVVM)

#### Models
- **`PlotSignal.cs`**:
    - Stores signal configuration and the `Scatter` plottable reference.
    - Handles optional `LogFilePath` for real-time streaming to disk.

#### ViewModels
- **`PlotViewModel.cs`**:
    - Core logic managing `ScottPlot.Plot`.
    - Implements high-performance data insertion via `Scatter` (unifying lines and points for better FIFO control).
    - Manages draggable cursors (using a combination of `Crosshair` and `Marker` plottables).
    - **Tooltip Logic**: Uses `ScottPlot.Plottables.Text` with dynamic visibility tied to `IsDraggingCursor` states.
    - Implements **FIFO logic** for `MaxDisplayPoints`.
    - Provides commands for CSV/Image export, Reset Zoom, and UI toggles.
- **`PlotTestViewModel.cs`**:
    - Provides simulated live data (Sine, Cosine, Noise) for verification.

#### Views
- **`PlotViewUserControl.xaml`**:
    - Dark-themed UI with side-panel controls and Appearance expanders.
    - **Custom Context Menu**: Localized WPF `ContextMenu` (Zh/En).
    - Interaction logic in code-behind for mouse-based cursor dragging, **Tooltip visibility synchronization**, and Manual Zoom Box handling.
- **`PlotTestWindow.xaml`**:
    - Standalone test bench window.

### 3. Integration
- **`MainViewModel.cs`**: Added `OpenPlotTestCommand` to manage the test window lifecycle.
- **`MainWindow.xaml`**: Added "Plot 測試" entry under the "工具箱" menu.

## File Structure
```text
GmtTestToolV1/
├── Models/
│   └── PlotSignal.cs
├── ViewModels/
│   ├── PlotViewModel.cs
│   └── PlotTestViewModel.cs
└── Views/
    ├── PlotViewUserControl.xaml
    ├── PlotTestWindow.xaml
    └── MainWindow.xaml (Updated)
```
