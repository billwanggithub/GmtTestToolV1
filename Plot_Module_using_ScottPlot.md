# Plot Module using ScottPlot

## Description

This module provides a high-performance, oscilloscope-like plotting interface using **ScottPlot 5**. It is designed to visualize live data streams, similar to instruments like Tektronix or LeCroy oscilloscopes, integrated within the GmtTestTool MVVM architecture.

## Features

- **Live Data Support**: Efficiently handles streaming data, appending new points to the end.
- **Interactive WPF Legend**: 
    - **Draggable Overlay**: A custom WPF ListBox overlay that can be freely dragged within the plot area (or beyond, depending on configuration).
    - **Visibility Toggling**: Built-in CheckBoxes for each signal to show/hide traces instantly.
    - **Signal Selection**: Click on a legend item to select the "Active" signal.
- **Active Signal Highlighting**:
    - Selecting a signal (via Legend, Context Menu, or API) automatically increases its **Line Width** and synchronizes its color with the corresponding **Y-Axis (Left/Right)** for better visual correlation.
- **High-Performance Data Pipeline**:
    - **Throttled Rendering**: 30 FPS fixed-rate UI updates using `DispatcherTimer` to prevent UI freezing.
    - **Batch Processing**: Uses `ConcurrentQueue` to buffer incoming data points and process them in batches during render ticks.
    - **Efficient FIFO**: Batch data trimming (removes chunks of data) to minimize O(N) performance overhead.
- **Async API Service**: Fully asynchronous `IPlotService` for controlling the plot from any part of the application without UI-thread blocking.
- **Decoupled Architecture**: Uses `WeakReferenceMessenger` (CommunityToolkit.Mvvm) to broadcast data points and commands.
- **Centralized Resource Management**: All signal names, simulation parameters, and **cursor/axis precision styles** are managed via `PlotConstants.cs` and `PlotMessages.cs`.
- **Cursor & Measurement System**:
    - **Tracking Cursor**: Real-time marker and label that snaps to the nearest data point of the selected signal.
    - **Crossline Cursors (C0, C1)**: Two independent, draggable vertical reference lines for precise measurements.
    - **Live Toolbar Integration**: Cursor coordinates and $\Delta$ measurements are displayed directly in the top Toolbar, keeping the plot area clean.
    - **Configurable Precision**: Independent decimal place settings for Axis labels and Cursor/Measurement readouts.
- **Visual & Interaction Controls**:
    - **Scoped Event Handling**: Mouse actions are managed at the **`WpfPlot` control level** (not UserControl) to avoid event tunneling/bubbling conflicts with the toolbar and menus.
    - **Smart Legend Sync**: The built-in ScottPlot legend is hidden for a cleaner UI but is **automatically temporarily enabled** during image export to ensure the saved file contains signal info.
    - **Refactored Toolbar (Top)**: Organized into columns:
        1.  **Menu**: File (with Clear All Data), View, Signals, Settings.
        2.  **Quick Access**: Direct Checkboxes for **Cursor** toggle and **Live** refresh.
        3.  **Measurement Status**: High-visibility readouts for cursor position and deltas.
        4.  **Active Signal**: Displays the currently selected trace name and color.
    - **Status Bar (Bottom)**: Dedicated area for static telemetry, such as per-signal and total **Point Count**.
    - Customizable Grid/Outline/Background colors and Plot Styles.
    - **Unified Auto-scaling**: Single toggle or **double-click** to control all Y-axes simultaneously with precise data-bound calculations.

## API / Service Interface (`IPlotService`)

The module is controlled via the `IPlotService` singleton:

- `Task AddSignalAsync(string name, bool useRightAxis, string? logFilePath = null)`: Register a new trace.
- `Task DeleteSignalAsync(string name)`: Remove a trace.
- `Task AddDataPointAsync(string signalName, double x, double y)`: Thread-safe buffered data insertion.
- `Task UpdateSignalDataAsync(string signalName, IEnumerable<Coordinates> data)`: Batch update.
- `Task ClearAllDataAsync()`: Reset all signal buffers.
- `Task ResetZoomAsync()`: Auto-scale view.
- `Task SetAutoAxisAsync(bool autoY)`: Configure unified Y-axis auto-scaling behavior.
- `Task ExportImageAsync(string path)` / `Task ExportCsvAsync(string path)`: Async data export.

## Architecture

### 1. Service & Messaging Layer
- **`IPlotService` / `PlotService`**: UI-agnostic layer that dispatches `PlotMessage` commands.
- **`ConcurrentQueue`**: High-speed buffer that receives data points from any thread without hitting the Dispatcher.

### 2. Resource Management
- **`PlotConstants.cs`**: Static constants for shared signal names, colors, interactive thresholds, and **default precision settings** (e.g., Y-axis defaults to 1 decimal place).
- **`PlotMessages.cs`**: Centralized string templates for coordinate display and delta measurements.

### 3. ViewModel Layer
- **`PlotViewModel`**: The core renderer (Singleton). Implements `IRecipient<PlotMessage>` and handles the throttled render loop (30 FPS), interactive mouse logic, and **Axis Tick Formatting** via `UpdateAxisTickFormat`.
- **`CrosslineModel`**: Encapsulates visual components (VerticalLine, HorizontalLine, Text) for a single measurement cursor.

## Integration Example

Any module can drive the plot by injecting `IPlotService`:

```csharp
public async Task OnHardwareDataReceived(double value) {
    // Zero UI impact: data goes into a thread-safe queue immediately
    await _plotService.AddDataPointAsync(PlotConstants.SignalSine, DateTime.Now.ToOADate(), value);
}
```

## Implementation Status: Completed & Optimized

### 1. Dependencies
- **ScottPlot.WPF** (v5.1.57)
- **CommunityToolkit.Mvvm** (v8.4.0)

### 2. File Structure
```text
GmtTestToolV1/
├── Models/
│   ├── PlotSignal.cs           (Signal Data Model)
│   ├── CrosslineModel.cs       (Cursor UI Model)
│   ├── PlotMessages.cs         (Internal Messaging & Format Strings)
│   └── PlotConstants.cs        (Centralized Signal, UI, Color & Precision Constants)
├── Services/
│   ├── Interfaces/
│   │   └── IPlotService.cs     (Public Async API Contract)
│   └── Data/
│       └── PlotService.cs      (High-Performance API Impl)
├── ViewModels/
│   ├── PlotViewModel.cs        (Renderer & Interaction Logic)
│   └── PlotTestViewModel.cs    (API-Driven Test Simulation)
└── Views/
    ├── PlotViewUserControl.xaml
    └── PlotTestWindow.xaml
```