# Plot Module using ScottPlot

## Description

This module provides a high-performance, oscilloscope-like plotting interface using **ScottPlot 5**. It is designed to visualize live data streams, similar to instruments like Tektronix or LeCroy oscilloscopes, integrated within the GmtTestTool MVVM architecture.

## Features

- **Live Data Support**: Efficiently handles streaming data, appending new points to the end.
- **High-Performance Data Pipeline**:
    - **Throttled Rendering**: 30 FPS fixed-rate UI updates using `DispatcherTimer` to prevent UI freezing.
    - **Batch Processing**: Uses `ConcurrentQueue` to buffer incoming data points and process them in batches during render ticks.
    - **Efficient FIFO**: Batch data trimming (removes chunks of data) to minimize O(N) performance overhead.
- **Async API Service**: Fully asynchronous `IPlotService` for controlling the plot from any part of the application without UI-thread blocking.
- **Decoupled Architecture**: Uses `WeakReferenceMessenger` (CommunityToolkit.Mvvm) to broadcast data points and commands.
- **Centralized Resource Management**: All signal names and simulation parameters are managed via `PlotConstants.cs`.
- **Oscilloscope Cursors**:
    - **Manual Selection Mode**: Interaction strictly follows the toolbar selection (Move A or Move B), providing predictable control during detailed waveform analysis and preventing accidental cursor switching.
    - **X-Axis Prioritized Snapping**: Cursors are locked to the horizontal mouse position (Time) and snap to the nearest data point on the X-axis. This prevents cursors from "jumping" to visually similar Y-values in different time segments.
    - **Pixel-Space Hit Testing**: Hit detection is calculated in screen pixels rather than coordinate units, ensuring a consistent and intuitive "grab" feel regardless of axis scaling or data range.
    - **Automatic Signal Re-snapping**: Cursors automatically relocate and snap to the corresponding data points of a new signal immediately upon switching the active trace.
- **Visual & Interaction Controls**:
    - **Root-Level Event Handling**: Mouse actions are managed at the `UserControl` level with boundary checks, ensuring no interference with the menu bar or toolbar buttons.
    - **Dynamic Hand Cursor**: Visual feedback (Hand cursor) only activates when hovering over the manually selected active cursor.
    - **Per-signal point count display** in the UI.
    - Customizable Grid/Outline/Background colors and Plot Styles.
    - Independent Auto-scaling for X and Y axes (X-axis is always auto-fit for live streams).

## API / Service Interface (`IPlotService`)

The module is controlled via the `IPlotService` singleton:

- `Task AddSignalAsync(string name, bool useRightAxis, string? logFilePath = null)`: Register a new trace.
- `Task DeleteSignalAsync(string name)`: Remove a trace.
- `Task AddDataPointAsync(string signalName, double x, double y)`: Thread-safe buffered data insertion.
- `Task UpdateSignalDataAsync(string signalName, IEnumerable<Coordinates> data)`: Batch update.
- `Task ClearAllDataAsync()`: Reset all signal buffers.
- `Task ResetZoomAsync()`: Auto-scale view.
- `Task SetAutoAxisAsync(bool left, bool right)`: Configure auto-scaling behavior.
- `Task ExportImageAsync(string path)` / `Task ExportCsvAsync(string path)`: Async data export.

## Architecture

### 1. Service & Messaging Layer
- **`IPlotService` / `PlotService`**: UI-agnostic layer that dispatches `PlotMessage` commands.
- **`ConcurrentQueue`**: High-speed buffer that receives data points from any thread without hitting the Dispatcher.

### 2. Resource Management
- **`PlotConstants.cs`**: Static class containing all shared signal names (Sine, Cosine, etc.) and simulation default values (Amplitude, Interval).

### 3. ViewModel Layer
- **`PlotViewModel`**: The core renderer (Singleton). Implements `IRecipient<PlotMessage>` and handles the throttled render loop (30 FPS).
- **`PlotTestViewModel`**: API-driven test bench. Completely decoupled from the renderer; it drives the simulation entirely via `IPlotService`.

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
│   ├── PlotMessages.cs         (Internal Messaging Payloads)
│   └── PlotConstants.cs        (Centralized Signal & Sim Constants)
├── Services/
│   ├── Interfaces/
│   │   └── IPlotService.cs     (Public Async API Contract)
│   └── Data/
│       └── PlotService.cs      (High-Performance API Impl)
├── ViewModels/
│   ├── PlotViewModel.cs        (Throttled Renderer - Singleton)
│   └── PlotTestViewModel.cs    (API-Driven Test Simulation)
└── Views/
    ├── PlotViewUserControl.xaml
    └── PlotTestWindow.xaml
```
