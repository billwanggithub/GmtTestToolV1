# Plot Module using ScottPlot

## Description

This module provides a high-performance, oscilloscope-like plotting interface using **ScottPlot 5**. It is designed to visualize live data streams, similar to instruments like Tektronix or LeCroy oscilloscopes, integrated within the GmtTestTool MVVM architecture.

## Features

- **Live Data Support**: Efficiently handles streaming data, appending new points to the end.
- **Async API Service**: Fully asynchronous `IPlotService` for controlling the plot from any part of the application without UI-thread blocking.
- **Decoupled Architecture**: Uses `WeakReferenceMessenger` (CommunityToolkit.Mvvm) to broadcast data points and commands, ensuring loose coupling between data sources and UI.
- **High Performance**: Optimized for large datasets using ScottPlot's specialized scatter and logger mechanisms.
- **Variable X-Interval**: Supports non-uniform sampling rates (X, Y pairs).
- **Oscilloscope Cursors**:
    - Two draggable markers (Cursor A, Cursor B).
    - **Targeted Snapping**: Cursors automatically snap to the nearest data point of a user-selected signal.
    - **Real-time Tooltips**: Shows precise X, Y values center-aligned while dragging.
    - Automatic calculation of Delta X (ΔX) and Delta Y (ΔY) between markers.
- **Visual Controls**:
    - Toggle Markers, Legend, Grid, and Outline.
    - **Appearance Settings**: Grid/Outline/Background color customization (Hex or Color Picker).
    - Slider controls for Line Width, Cursor Size, and Marker Size.
- **Data Management**:
    - **FIFO Max Points**: Automatic trimming of old data when limit is reached.
    - **Manual Y-Axis Control**: Input fields for Max and Min values when auto-scale is disabled.
    - **Real-time File Logging**: Automatically save incoming live data stream to a CSV file.

## API / Service Interface (`IPlotService`)

The module is now controlled via the `IPlotService` singleton, providing a clean, thread-safe API for all modules:

- `Task AddSignalAsync(string name, bool useRightAxis, string? logFilePath = null)`: Register a new trace.
- `Task DeleteSignalAsync(string name)`: Remove a trace by name.
- `Task AddDataPointAsync(string signalName, double x, double y)`: Thread-safe data insertion.
- `Task UpdateSignalDataAsync(string signalName, IEnumerable<Coordinates> data)`: Batch update.
- `Task ClearAllDataAsync()`: Clear all buffers.
- `Task ResetZoomAsync()`: Auto-scale view.
- `Task SetAutoAxisAsync(bool left, bool right)`: Enable/disable auto-scaling per Y-axis.
- `Task SetYAxisLimitsAsync(double? lMin, double? lMax, double? rMin, double? rMax)`: Manual axis control.
- `Task ExportImageAsync(string path)`: Async PNG/JPG export.
- `Task ExportCsvAsync(string path)`: Async CSV data dump.

## Architecture

### 1. Service Layer
- **`IPlotService` (Interface)**: Defines the public contract.
- **`PlotService` (Implementation)**: Dispatches `PlotMessage` via `IMessenger`. This layer is UI-agnostic.

### 2. Messaging Layer
- **`PlotMessage`**: Envelops commands (Add, Clear, Export, etc.) and their payloads.
- **`WeakReferenceMessenger`**: Facilitates one-to-many communication, allowing multiple plot windows to react to a single data stream.

### 3. ViewModel Layer
- **`PlotViewModel`**: Implements `IRecipient<PlotMessage>`. Receives API commands and updates the ScottPlot UI via `Dispatcher.InvokeAsync`.
- **`PlotApiDemoViewModel`**: Demonstrates remote control of the plot via the service.

## Integration Example

Any ViewModel can now trigger plotting by injecting `IPlotService`:

```csharp
public class MyService {
    private readonly IPlotService _plotService;
    public MyService(IPlotService plotService) => _plotService = plotService;

    public async Task ProcessData(double val) {
        await _plotService.AddDataPointAsync("MySignal", DateTime.Now.ToOADate(), val);
    }
}
```

## Implementation Status: Completed

### 1. Dependencies
- **ScottPlot.WPF** (v5.1.57)
- **CommunityToolkit.Mvvm** (v8.4.0)

### 2. File Structure
```text
GmtTestToolV1/
├── Models/
│   ├── PlotSignal.cs           (Signal Model)
│   └── PlotMessages.cs         (Messaging Payloads)
├── Services/
│   ├── Interfaces/
│   │   └── IPlotService.cs     (Public API Contract)
│   └── Data/
│       └── PlotService.cs      (API Implementation)
├── ViewModels/
│   ├── PlotViewModel.cs        (UI Logic & Message Receiver)
│   ├── PlotTestViewModel.cs    (Legacy UI Simulation)
│   └── MainViewModel.cs        (Example API Integration)
└── Views/
    ├── PlotViewUserControl.xaml
    └── PlotTestWindow.xaml
```