# GEMINI.md

This file provides context and guidance for Gemini when working on the **GmtTestTool** project.

## Project Overview

**GmtTestTool** is a WPF application designed for visualizing, editing, and interacting with microcontroller registers. It acts as a universal register tool that loads definitions from JSON files (supporting multiple chips/devices) and communicates with hardware via USB (HID/CDC) or Serial Port.

## Build and Run

```bash
# Restore packages
dotnet restore

# Build the project
dotnet build

# Run the application
dotnet run
```

## Dependencies

-   **Target Framework**: .NET 9.0 Windows
-   **Core Libraries**:
    -   `CommunityToolkit.Mvvm` (8.4.0): MVVM architecture (Source Generators).
    -   `Microsoft.Extensions.DependencyInjection` (10.0.1): DI container.
    -   `Newtonsoft.Json` (13.0.4): JSON parsing/serialization.
    -   `Serilog` (4.3.0): Structured logging (File + Debug sinks).
    -   `System.IO.Ports` (9.0.0): Serial communication.
    -   `HidSharp` (2.1.0): USB HID communication.

## Architecture & Design Patterns

### 1. MVVM & Dependency Injection (DI)

-   **DI Setup**: `App.xaml.cs` initializes `ServiceCollection`. `ServiceCollectionExtensions.AddApplicationServices()` registers all services and ViewModels.
-   **Binding**: `MainWindow` receives `MainViewModel` via constructor injection.
-   **View Creation**: Child windows (e.g., `ConsoleWindow`, `ChipsEditorWindow`) are resolved via `IServiceProvider` (Transient) to ensure clean state and proper DI. **Never set `Owner` on child windows** to avoid z-order issues; use explicit cleanup instead.
-   **Source Generators**: Extensive use of `[ObservableProperty]` and `[RelayCommand]` to reduce boilerplate.

### 2. Data Flow & JSON Structure

-   **Source**: `MXXXX.json` (or similar) defines devices, chips, peripherals, registers, and fields.
-   **Parser**: `JsonParser` reads definitions into `ChipInfo` and `PeripheralModel`.
-   **Visualization**: `RegisterViewViewModel` maps models to `RegisterItemViewModel` (TreeView nodes).
-   **Editing**: `ChipsEditorViewModel` allows GUI-based editing of the JSON structure (CRUD operations on devices/chips/registers).

### 3. Hardware Communication Stack

The system uses a layered architecture to support multiple protocols and transports:

1.  **Application Layer**: `RegisterItemViewModel` calls `ReadRegister/WriteRegister`.
2.  **Interface Layer**: `IHardwareInterface` defines the contract.
3.  **Protocol Layer**:
    -   `UartProtocolService`: Formats commands (e.g., `ADDR:VALUE`).
    -   `I2cProtocolService`: Handles I2C-specific commands (`I2C_READ:...`).
4.  **Transport Layer** (`ITransportLayer`):
    -   `UsbHidTransport`: Uses `HidSharp`. **Event-driven (Async/Await)** with `SemaphoreSlim` and `HidReportParser`. **NO POLLING**.
    -   `UsbCdcTransport`: Uses `SerialPort` (Virtual COM).

### 4. Event-Driven HID Architecture (Critical)

-   **Zero CPU Polling**: The HID implementation waits for USB interrupts asynchronously.
-   **Flow**: `HidStream.BeginRead` -> Callback -> `HidReportParser` parses -> Enqueues data -> Releases Semaphore -> `WaitForXxxAsync` returns.
-   **Queues**: Separate queues for Commands (`0xA1`), I2C Data (`0xB0`), and UART Data (`0xA3`).

## Key Features & ViewModels

### Main Interface
-   **`MainViewModel`**: Orchestrates the app, manages chip selection (`AvailableChips`), and handles window navigation.
-   **`RegisterViewViewModel`**: Manages the main register tree, search/filtering, and hardware interaction logic.
-   **`RegisterItemViewModel`**: Represents a node in the tree (Peripheral/Register/Field). Handles bit manipulation and sync logic.

### Tools & Editors
-   **`ChipsEditorViewModel`** (`ChipsEditorWindow`): A full JSON editor. Allows users to create/edit chip definitions from scratch without writing raw JSON. Supports reordering and deep editing of register fields.
-   **`RegisterTestViewModel`** (`RegisterTestWindow`): A "Test Bench" feature. Users can add specific registers to a list for batch or focused testing.
-   **`I2cTestViewModel`** (`I2cTestWindow`): A low-level tool for sending raw I2C commands and configuring I2C parameters (Clock, Address, Timeouts). Syncs parameters with `RegisterViewViewModel` via `I2cConfigService`.

### Utilities
-   **`ConsoleViewModel`**: Displays application logs via `Serilog` integration.
-   **`RegisterAccessDemoViewModel`**: A developer demo showing how to programmatically find and manipulate registers using `RegisterLookupHelper`.

## File Structure Highlights

-   **`MXXXX.json`**: Primary register definition file.
-   **`usbconfig.json`**: VID/PID and auto-connect settings.
-   **`i2cconfig.json`**: I2C protocol parameters (auto-saved).
-   **`Services/`**: Core logic (Hardware, Logging, Power).
-   **`ViewModels/`**: All UI logic.
-   **`Views/Dialogs/`**: Edit dialogs for the Chips Editor.
-   **`Helpers/`**: `RegisterLookupHelper`, `CrcHelper`.

## Conventions

-   **Async/Await**: Use for all I/O bound operations (Hardware, File).
-   **Naming**: PascalCase for public properties, camelCase with `_` for private fields.
-   **Error Handling**: Log errors via `ILogger` (Serilog). Display user-friendly messages via `StatusMessage` properties in ViewModels.
-   **Testing**: Use `MockHardwareService` for UI testing without hardware.
-   **Backdoor Filtering**: In `RegisterViewViewModel`, backdoor peripherals are identified by checking if `Peripheral.Tag` is "backdoor" (case-insensitive). These are hidden when `OperationMode` is `UserMode`. Always use `Tag` instead of `Name/DisplayName` for this logic.

## Critical Workflows

### 1. Register Value Update (UI <-> Hardware)
-   **Write**: User checks box -> `Field.Value` changes -> `Register.UpdateValueFromField` -> `WriteRegisterCommand` -> Protocol Service -> Transport -> Hardware.
-   **Read**: User clicks Read -> Command sent -> Response parsed -> `Register.Value` updated -> `UpdateFieldsFromValue` -> UI updates.

### 2. USB Auto-Connect
-   `UsbDeviceManager` runs a background monitor (500ms interval).
-   Detects VID/PID defined in `usbconfig.json`.
-   Auto-connects if `EnableAutoConnect` is true.
-   Handles hot-plugging (reconnects on insertion).

### 3. I2C Config Sync
-   `I2cConfigService` acts as the source of truth.
-   When `RegisterView` or `I2cTestView` changes a setting -> updates Service -> Service fires `ConfigChanged` -> Other views update.
-   Prevents circular updates using sender checks.