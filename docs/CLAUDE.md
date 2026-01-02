# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build and Run Commands

```bash
# Restore packages
dotnet restore

# Build the project
dotnet build

# Run the application
dotnet run
```

## Cleanup After Conversation

**IMPORTANT**: Always run the cleanup script at the end of each conversation to remove Windows reserved files (NUL, CON, PRN, etc.):

```bash
powershell -ExecutionPolicy Bypass -File "D:\github\Motor_Test_APP\GmtTestToolV1\DeleteReservedFiles.ps1"
```

This script scans and removes reserved filenames that may have been accidentally created during development.

## Dependencies

**Target Framework**
- **.NET 9.0 Windows** - Target framework

**NuGet Packages**
- **CommunityToolkit.Mvvm 8.4.0** - MVVM source generators (`[ObservableProperty]`, `[RelayCommand]`)
- **Microsoft.Extensions.DependencyInjection 10.0.1** - Dependency injection container
- **Microsoft.Extensions.DependencyInjection.Abstractions 10.0.1** - DI abstractions
- **Newtonsoft.Json 13.0.4** - JSON serialization for register data parsing
- **Microsoft.CodeAnalysis.CSharp.Scripting 4.12.0** - Roslyn Scripting for dynamic C# expression evaluation
- **Serilog 4.3.0** - Structured logging framework
- **Serilog.Sinks.Debug 3.0.0** - Debug output sink for Serilog
- **Serilog.Sinks.File 7.0.0** - File output sink for Serilog
- **System.IO.Ports 9.0.0** - Serial port communication with hardware
- **HidSharp 2.1.0** - USB HID device communication library

## Architecture Overview

This is a WPF application for visualizing and editing microcontroller registers using MVVM architecture with CommunityToolkit.Mvvm.

**Supported Devices**: Originally designed for STM32F411, now supports multiple MCU families (M8322, M8421, etc.) using JSON format for register definitions.

### Dependency Injection & Application Startup

**DI Container Configuration**
- Uses `Microsoft.Extensions.DependencyInjection` for service management
- Configuration in `App.xaml.cs::OnStartup()` method
- Service registration via `ServiceCollectionExtensions.AddApplicationServices()`

**Application Startup Flow**
```
App.OnStartup()
  ↓
ServiceCollection created
  ↓
AddApplicationServices() registers:
  ├─ ILogger → LoggerService (Singleton)
  ├─ MainViewModel (Singleton)
  ├─ ConsoleViewModel (Singleton)
  ├─ MainWindow (Transient)
  └─ ConsoleWindow (Transient)
  ↓
ServiceProvider.GetRequiredService<MainWindow>()
  ↓
MainWindow constructor receives MainViewModel via DI
  ↓
DataContext = viewModel (set in constructor)
  ↓
MainWindow.Show()
```

**Service Lifetimes**
- **Singleton**: `ILogger`, `MainViewModel`, `ConsoleViewModel` - Single instance shared across app
- **Transient**: `MainWindow`, `ConsoleWindow` - New instance each time requested

**Key Implementation**
- `ServiceCollectionExtensions.AddApplicationServices()` centralizes all DI registrations
- ViewModels are injected into Window constructors, eliminating manual instantiation
- See `WPF_DI_DataContext綁定機制.md` for detailed DI architecture documentation

### Core Architecture Patterns

**MVVM with Source Generators**
- All ViewModels inherit from `ObservableObject` and use `[ObservableProperty]` attribute for property generation
- Commands use `[RelayCommand]` attribute which auto-generates `{MethodName}Command` properties
- Example: `[RelayCommand] private void LoadSelectedChip()` generates `LoadSelectedChipCommand`

**Multi-Chip JSON Format Support**
- JSON structure: `{ devices: [ { name, chips: [ { name, peripherals: [...] } ] } ] }`
- Parser supports multiple chips per device (e.g., M8322AB, M8322CA, M8421AB, M8421CA)
- No `baseAddress` is used - `addressOffset` is treated as absolute address
- `PeripheralModel.BaseAddress` is always set to 0

**Data Flow**
```
MXXXX.json → JsonParser.GetAvailableChips() → ChipInfo[]
                                            ↓
MXXXX.json + chipName → JsonParser.ParseJsonFile() → PeripheralModel[]
                                                    ↓
                                             RegisterItemViewModel (TreeView)
```

**File Format**
- **JSON Format** (Primary): Complete device structure `{ devices[] }` or single chip format
  - Complete device: `{ devices: [ { name, chips: [...] } ] }` - supports multiple devices and chips
  - Single chip: `{ name, hardwareVersion, peripherals: [...] }` - focused single chip export
  - Uses Newtonsoft.Json with camelCase property names and indented formatting
- **Embedded Resources**: Chip definition files are embedded in the executable
  - `chips/GXXXX.json`, `chips/MXXXX.json`, `chips/AT24C02.json` (total ~630KB)
  - Reduces deployment files and prevents accidental deletion
  - Users can override by placing same-named files in `chips/` folder
  - See `EmbeddedResourceHelper.cs` for loading implementation

**Global Numeric Format**
- `NumericFormat` enum: Hex, Decimal, Binary, Octal
- `GlobalFormat` property in MainViewModel controls all register value displays
- `UpdateAllFieldsFormat()` recursively updates entire tree when format changes

### Logging System

**Serilog Integration**
- Uses Serilog 4.3.0 for structured logging
- Configured in `App.xaml.cs::OnStartup()` with two sinks:
  - `Debug` sink: Outputs to debug console
  - `File` sink: Writes to `logs/app.log` with daily rolling files

**Logger Services**
- `ILogger` interface: Abstract logging contract
- `LoggerService` class: Implements `ILogger`, wraps Serilog's global `Log` class
- `Logger` static class: Global access point (legacy, prefer DI)

**Console Window Integration**
- `ConsoleViewModel` manages log message display
- `ConsoleWindow` provides real-time log viewing
- `ConsoleMessage` model: Timestamp, log level, and message content
- MainViewModel can show/hide console via `ShowConsoleCommand`

**Usage Pattern**
```csharp
// Via DI (preferred)
private readonly ILogger _logger;
public MyClass(ILogger logger) => _logger = logger;

// Log messages
_logger.Information("Operation completed");
_logger.Error("Error occurred: {ErrorMessage}", ex.Message);
```

### Key Components

**Models/** - Pure data models with CommunityToolkit.Mvvm
- `RegisterModel.cs`: Contains `FieldModel`, `RegisterModel`, `PeripheralModel` classes
  - All inherit from `ObservableObject`
  - Use `[ObservableProperty]` for all UI-bound properties
  - Bit manipulation in `UpdateValueFromField()` and `UpdateFieldsFromValue()`
- `ChipInfo.cs`: Chip metadata for ComboBox selection
- `ConsoleMessage.cs`: Log message model for console window
  - Properties: `Timestamp`, `Level`, `Message`
  - Used by `ConsoleViewModel` to display logs
- `JsonParser.cs`: JSON parser with two main methods:
  - `GetAvailableChips(jsonPath)`: Returns all chips from all devices
  - `ParseJsonFile(jsonPath, chipName)`: Parses specific chip's registers
  - **Uses `EmbeddedResourceHelper`**: All file loading goes through helper for embedded resource support
  - File system takes priority over embedded resources (allows user override)
- `JsonModels.cs`: Data transfer objects for JSON serialization
  - `DeviceData`, `DeviceInfo`, `ChipData`, `PeripheralData`, `RegisterData`, `FieldData`
- **Configuration Models**:
  - `SystemConfig.cs`: USB device configuration (from `usbconfig.json`)
    - Properties: `Vid`, `Pid`, `EnableAutoConnect`, `ScanDevices`
    - `SystemConfigLoader.Load()/Save()`: Load/save USB configuration
  - `I2cConfig.cs`: I2C protocol configuration (from `i2cconfig.json`)
    - Properties: `Clock`, `DeviceAddress`, `AddressSize`, `ValueSize`, `BytesPerPage`, `WriteDelay`, `WriteTimeout`, `ReadDelay`, `ReadTimeout`
    - `LoadFromFile()/SaveToFile()`: Load/save I2C settings
    - **NOTE**: Prefer using `I2cConfigService` for runtime access to ensure cross-view synchronization
  - `UartConfig.cs`: UART protocol configuration (from `uartconfig.json`)
    - Properties: `ReadDelay`, `WriteDelay`
    - `LoadFromFile()/SaveToFile()`: Load/save UART settings

**ViewModels/** - MVVM view models
- `MainViewModel.cs`: Main window logic
  - `AvailableChips`: ObservableCollection for ComboBox
  - `SelectedChip`: Triggers reload via `OnSelectedChipChanged()`
  - Hardware commands use `CanExecute = nameof(CanExecuteHardwareCommands)`
  - `ShowConsoleCommand`: Opens console window for log viewing
  - `CloseAllChildWindows()`: Closes all child windows, called in `MainWindow.Closing`
- `RegisterViewViewModel.cs`: Register view logic (Singleton)
  - Manages register tree display and hardware communication
  - Subscribes to `I2cConfigService.ConfigChanged` for parameter synchronization
  - Loads I2C config from chip JSON when loading I2C chips
  - `ResetColorCommand`: Resets all register value colors to black by saving current values as reference
- `I2cTestViewModel.cs`: I2C test tool logic (Transient)
  - Provides I2C read/write testing functionality
  - Subscribes to `I2cConfigService.ConfigChanged` for parameter synchronization
  - Changes to parameters auto-sync to RegisterViewViewModel and vice versa
- `RegisterItemViewModel.cs`: TreeView node representation
  - Three types: `Peripheral`, `Register`, `Field`
  - `FromPeripheral()`, `FromRegister()`, `FromField()` factory methods
  - **Value change highlighting**: Tracks `_previousValue` and sets `ValueColor` to red when value differs
  - `SaveCurrentValueAsReference()`: Updates reference value and resets color to black
  - `CheckValueChange()`: Auto-triggered on Value property changes
- `ConsoleViewModel.cs`: Console window logic
  - `Messages`: ObservableCollection of `ConsoleMessage` for log display
  - `ClearCommand`: Clears all console messages
  - Receives log messages from `LoggerService`
- `TaggedFieldsViewModel.cs`: Tagged fields monitoring (Reusable)
  - `MonitoredFields`: Collection of fields filtered by tags
  - `LoadFields(tree, tags)`: Loads fields matching specified tags using `RegisterLookupHelper`
  - `RegisterAction(tag, action)`: Registers callback for field value changes
  - Monitors field `PropertyChanged` events and executes registered actions

**Services/** - Hardware communication, logging, and utilities

- **Layered Hardware Communication Architecture**:
  ```
  Application Layer
      ↓
  IHardwareInterface (ReadRegister/WriteRegister)
      ↓
  Protocol Layer (UART, I2C)
      ↓
  ITransportLayer (Send/Receive data and commands)
      ↓
  Transport Layer (USB/HID, USB/CDC)
      ↓
  Low-level Implementation (HidDeviceInstance, SerialPort)
  ```

- **Application Layer**:
  - `IHardwareInterface`: Common interface for all hardware services (ReadRegister/WriteRegister)
  - `MockHardwareService`: In-memory simulation with random values for testing
  - `UsbHidService`: Backward compatibility wrapper using UartProtocolService + UsbHidTransport
  - `SerialPortService`: Legacy UART service (may be refactored to use UartProtocolService + UsbCdcTransport)

- **Protocol Layer** (implements IHardwareInterface):
  - `UartProtocolService`: UART protocol implementation (R:ADDR\n, W:ADDR:VALUE\n)
    - Read response formats: ADDR:VALUE (USB/HID) or V:VALUE (USB/CDC)
    - Write: No response expected
    - Uses ITransportLayer for actual communication
  - `I2cProtocolService`: I2C protocol implementation (I2C_READ/I2C_WRITE commands)
    - Read: I2C_READ:DEVICE_ADDR:REG_ADDR\n → VALUE
    - Write: I2C_WRITE:DEVICE_ADDR:REG_ADDR:VALUE\n → OK
    - Includes DeviceAddress property for I2C device addressing

- **Transport Layer Interface**:
  - `ITransportLayer`: Abstract transport interface with methods:
    - `SendDataAsync(byte[])`, `ReceiveDataAsync()`: Raw byte I/O
    - `SendCommandAsync(string)`, `ReceiveResponseAsync()`: String I/O
    - `Connect()`, `Disconnect()`, `IsConnected`

- **Transport Layer Implementations**:
  - `UsbHidTransport`: USB/HID transport wrapping UsbDeviceManager
    - Delegates to HidDeviceInstance for low-level HID operations
    - Handles HID report format: [Report ID][Header][Length][Data...]
  - `UsbCdcTransport`: USB/CDC (virtual COM port) transport wrapping SerialPort
    - Properties: PortName, BaudRate, ReadTimeout, WriteTimeout
    - Implements async read line functionality

- **USB Device Management**:
  - `UsbDeviceManager`: Singleton USB device manager with **global monitoring** and **auto-connect** features
    - `StartGlobalMonitoring()`: Monitors USB plug/unplug events continuously (500ms polling)
    - Auto-connects when target device is detected (based on VID/PID from `usbconfig.json`)
    - Works even if device is not initially plugged in
    - Automatically reconnects when device is re-plugged after removal
  - `HidDeviceInstance`: Low-level HID operations using HidSharp with **event-driven architecture**
    - **Event-Driven HID Reading**: Uses BeginRead/EndRead pattern with infinite timeout (no polling)
    - **HidReportParser**: Automatically parses incoming HID reports and distributes to queues (implements IDisposable)
      - Command queue (0xA1): ASCII command responses
      - I2C data queue (0xB0): I2C read responses
      - UART data queue (0xA3): UART data packets
      - Uses SemaphoreSlim for event-driven queue access (WaitForCommandAsync, WaitForI2cDataAsync)
      - **IMPORTANT**: Must dispose semaphores in Dispose() to prevent resource leaks
    - **Zero CPU polling**: Entire stack is event-driven from USB driver to application layer
    - Report I/O, state monitoring, and automatic reconnection on device removal

- **Configuration Files**:
  - `usbconfig.json`: USB device settings (VID/PID, auto-connect, scan devices)
  - `i2cconfig.json`: I2C protocol settings (clock, delays, page size, device address)
  - `uartconfig.json`: UART protocol settings (read/write delays)

- **Supported Protocol/Transport Combinations**:
  - UART over USB/HID: `UartProtocolService` + `UsbHidTransport`
  - I2C over USB/HID: `I2cProtocolService` + `UsbHidTransport`
  - UART over USB/CDC: `UartProtocolService` + `UsbCdcTransport` (virtual COM port)

- **Logging**:
  - `ILogger`: Logging interface with methods (Information, Warning, Error, etc.)
  - `LoggerService`: Implements `ILogger`, wraps Serilog's global `Log` class
  - `Logger`: Static global logger (legacy approach, prefer DI via `ILogger`)

- **I2C Configuration Synchronization**:
  - `I2cConfigService`: Singleton service for cross-view I2C parameter synchronization
    - Manages all I2C configuration (Clock, DeviceAddress, AddressSize, ValueSize, delays, timeouts, BytesPerPage)
    - Provides `ConfigChanged` event for real-time synchronization between views
    - Thread-safe with lock mechanism
    - Auto-saves to `i2cconfig.json`
    - Supports batch updates via `UpdateMultiple()` to reduce event triggering
  - **Two-way synchronization**: Register View ↔ I2cConfigService ↔ I2C Test View
    - Changes in either view automatically sync to the other
    - Uses `_isUpdatingFromService` flag to prevent circular notifications
    - Sender information included in events to avoid self-updates
  - **Chip JSON Integration**: When loading an I2C chip, configuration from chip JSON takes priority
    - `address` → I2C device address
    - `addressSize` → Register address width
    - `valueSize` → Value width
    - Chip config overrides `i2cconfig.json` settings

- **Dependency Injection**:
  - `ServiceCollectionExtensions`: Centralizes DI registration via `AddApplicationServices()`

**Converters/** - WPF value converters
- `HexConverter`: Bidirectional uint ↔ "0x{0:X8}" conversion
- `BoolToVisibilityConverter`, `ItemTypeToVisibilityConverter`

**Helpers/** - Utility helper classes
- `CrcHelper.cs`: CRC checksum calculation utilities for data integrity verification
- `RegisterLookupHelper.cs`: Static methods for searching register tree
  - `FindFieldViewModelsByTag(tree, tag)`: Recursively finds all fields with specified tag
  - `FindRegisterByName(tree, name)`: Finds register by name
  - Used by `TaggedFieldsViewModel` for field filtering
- `EmbeddedResourceHelper.cs`: Embedded resource loading with file system override support
  - `LoadJsonFile(filePath)`: Loads JSON file with priority: file system → embedded resource
  - `LoadJsonFileAsync(filePath)`: Async version of LoadJsonFile
  - **Loading Priority**:
    1. **First**: Check file system (allows user to override built-in definitions)
    2. **Second**: Fall back to embedded resource (ensures basic functionality)
  - Resource naming: `GmtTestTool.chips.{fileName}.json`
  - Used by `JsonParser` for all chip definition loading

**Resources/** - XAML resources
- `Converters.xaml`: Centralized resource dictionary for WPF value converters

**Views/** - WPF windows and user controls
- **Windows**:
  - `MainWindow.xaml/cs`: Main application window
    - Uses `MainViewModel` via DI injection in constructor
    - Displays register tree, chip selection, and hardware controls
    - **IMPORTANT**: `MainWindow.Closing` event calls `viewModel.CloseAllChildWindows()`
  - `ConsoleWindow.xaml/cs`: Console/log viewer window
    - Uses `ConsoleViewModel` via DI injection in constructor
    - Shows real-time log messages in scrollable list
  - `I2cTestWindow.xaml/cs`: I2C testing tool window
  - `UsbConnectionWindow.xaml/cs`: USB connection configuration window
  - `ChipsEditorWindow.xaml/cs`: Chip definition editor window
- **User Controls**:
  - `ConsoleUserControl.xaml/cs`: Reusable console display control
  - `RegisterViewUserControl.xaml`: TreeView for register visualization
  - `TaggedFieldsView.xaml/cs`: Displays filtered fields by tags
    - Binds to `TaggedFieldsViewModel.MonitoredFields`
    - Uses `SimpleFieldNodeTemplate` for consistent rendering

### Advanced Features

**Tagged Fields System**
- Fields can be tagged with identifiers (e.g., "MotorControl", "SensorInput") in JSON definition
- `RegisterLookupHelper.FindFieldViewModelsByTag()` searches entire register tree for tagged fields
- `TaggedFieldsViewModel` provides monitoring and action registration:
  1. `LoadFields(tree, tags)`: Filters and displays fields matching specified tags
  2. `RegisterAction(tag, action)`: Registers callback executed when field value changes
  3. Fields from different registers/peripherals can be grouped and monitored together
- **Use case**: Monitor distributed fields (e.g., status bits across multiple registers) in unified view
- See `TaggedFields/TAGGED_FIELDS_DEMO.md` for complete example

**Register Value Change Highlighting**
- Registers automatically track value changes and highlight differences in red
- `_previousValue` stored as reference baseline in `RegisterItemViewModel`
- `CheckValueChange()`: Auto-triggered on every value update
  - Red: Current value differs from reference
  - Black: Current value matches reference
- `ResetColorCommand`: Sets current values as new reference, clears all red highlighting
- See `REGISTER_COLOR_HIGHLIGHTING.md` for implementation details

**Design-Time Data Preview**
- ViewModels can provide sample data for XAML Designer preview
- Use `DesignerProperties.GetIsInDesignMode(new DependencyObject())` to detect design mode
- XAML attributes: `d:DataContext="{d:DesignInstance Type=...}"` and `d:ContentTemplate`
- Benefits: Preview UI layout without running app, instant feedback on XAML changes
- See `DESIGN_TIME_DATA.md` for complete guide and examples

**HotKey System**
- Three operation modes: UserMode (default), BackDoorMode, EngineeringMode
- Keyboard shortcuts:
  - `CTRL+SHIFT+ALT+F11`: Toggle BackDoorMode
  - `CTRL+SHIFT+ALT+F1`: Toggle EngineeringMode
  - Press same combination again to return to UserMode
- Mode persisted in Windows Registry for session continuity
- Status bar displays current mode when in BackDoorMode or EngineeringMode

### Critical Design Decisions

**Bit Field Synchronization**
When a field CheckBox changes:
1. `Field.Value` updates
2. Fires `PropertyChanged`
3. `RegisterItemViewModel` calls `Register.UpdateValueFromField(field)`
4. Bit mask operation: `Value = (Value & ~mask) | ((fieldValue << offset) & mask)`
5. UI auto-updates via binding

**Register Address Display**
- Since `BaseAddress` is always 0, display `addressOffset` directly
- Format: "0x{addressOffset:X8}" in TreeView

**Chip Selection Workflow**
1. App starts → `LoadAvailableChips()` → populates ComboBox
2. Select first chip by default → triggers `OnSelectedChipChanged()`
3. User changes selection → auto-reloads via `LoadSelectedChip()`
4. **I2C chip auto-configuration**: If chip protocol is I2C, load I2C settings from chip JSON and apply to I2cConfigService

**I2C Parameter Synchronization Workflow**
```
User modifies I2C parameter in Register View
    ↓
Property change handler triggered
    ↓
I2cConfigService.UpdateXxx(value, sender: this)
    ↓
Service saves to i2cconfig.json
    ↓
ConfigChanged event fired
    ↓
I2C Test View receives event
    ↓
Check sender != this (avoid circular update)
    ↓
Update local properties (_isUpdatingFromService = true)
    ↓
Sync complete (reverse direction works identically)
```

**USB Auto-Connect and Hot-Plug Monitoring Workflow**
```
Application Startup
    ↓
Load usbconfig.json (VID/PID, EnableAutoConnect)
    ↓
Scan USB devices
    ↓
Start global monitoring (500ms polling)
    ↓
┌─────────────────────────────────────┐
│ Device already plugged in?          │
│  YES → Immediately attempt connect  │
│  NO  → Wait for device insertion    │
└─────────────────────────────────────┘
    ↓
Monitor detects state change
    ↓
Device plugged in → Auto-connect
    ↓
Connection success?
    ├─ YES → Start device-level monitoring (detect removal)
    └─ NO  → Continue global monitoring, retry on next insertion
    ↓
Device unplugged → Detect removal
    ↓
Continue global monitoring, auto-reconnect on re-insertion
```

**Key Features**:
1. **Global Monitoring**: Always active, monitors VID/PID availability every 500ms
2. **Auto-Connect**: Automatically connects when configured device is detected
3. **Initial Connection**: If device is already plugged in at startup, connects immediately
4. **Hot-Plug Support**: Automatically reconnects when device is re-plugged
5. **Configurable**: Controlled by `usbconfig.json` (`enableAutoConnect` flag)

**Window Management and Lifecycle**
- **Child windows DO NOT set Owner property** - All child windows (ConsoleWindow, ChipsEditorWindow, UsbConnectionWindow, I2cTestWindow) are created without setting `Owner = MainWindow`
- **Why**: Setting Owner causes child windows to be constrained by MainWindow's z-order and Topmost settings, preventing proper window layering
- **Explicit cleanup**: `MainViewModel.CloseAllChildWindows()` is called in `MainWindow.Closing` event to ensure all child windows are properly closed
- **Pattern**:
  ```csharp
  // DO NOT do this (causes window layering issues)
  _childWindow.Owner = Application.Current.MainWindow;

  // CORRECT: No Owner, rely on explicit cleanup
  _childWindow = _serviceProvider.GetRequiredService<ChildWindow>();
  _childWindow.Closed += (s, e) => { _childWindow = null; };
  _childWindow.Show();
  ```
- **MainWindow.Closing handler**:
  ```csharp
  private void MainWindow_Closing(object? sender, CancelEventArgs e)
  {
      if (DataContext is MainViewModel viewModel)
      {
          viewModel.CloseAllChildWindows();
      }
  }
  ```

### Important Implementation Notes

**CommunityToolkit.Mvvm Source Generator Requirements**
- ViewModels must be `partial class`
- Private fields must use camelCase with underscore prefix (`_fieldName`)
- Generated properties are PascalCase (`FieldName`)
- Use `partial void OnPropertyChanged(Type value)` for property change hooks

**Hardware Communication Pattern**
- All hardware operations check `IsConnected` state
- Commands with hardware dependency: `[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]`
- Address calculation: `address = peripheral.BaseAddress + register.AddressOffset` (but BaseAddress is 0)

**Event-Driven HID Communication (Critical)**
- **DO NOT** use polling loops to read from HID queues
- **DO** use `HidReportParser.WaitForCommandAsync()` and `WaitForI2cDataAsync()` for event-driven reads
- **DO NOT** modify `HidDeviceInstance.BackgroundReadLoopInitiate()` - it uses BeginRead/EndRead callbacks
- HID reading flow:
  1. `HidStream.BeginRead()` initiates async read with infinite timeout
  2. When data arrives, `ReadCallback()` is invoked by I/O completion port
  3. `HidReportParser.ParseHidReport()` parses and enqueues data
  4. `SemaphoreSlim.Release()` notifies waiting consumers
  5. `WaitForXxxAsync()` immediately returns with data (no polling delay)
- This architecture achieves **zero CPU usage** when idle and **instant response** when data arrives

**JSON Parsing Specifics**
- Supports both complete device format `{ devices: [...] }` and single chip format
- `displayName` is ignored when identical to `name`
- Default `size` is 0x20 (32 bits) if not specified
- All descriptions are trimmed with `.Trim()`
- Uses Newtonsoft.Json with camelCase naming convention

## Common Development Workflows

**Adding a New Hardware Protocol**
1. Create new protocol service implementing `IHardwareInterface`
2. Inject `ITransportLayer` for communication
3. Register service in `ServiceCollectionExtensions.AddApplicationServices()`
4. Update UI to allow protocol selection

**Adding a New Window**
1. Create XAML + code-behind in `Views/`
2. Create corresponding ViewModel in `ViewModels/`
3. Register both in `ServiceCollectionExtensions` (choose Singleton/Transient)
4. Inject ViewModel into Window constructor, set `DataContext`
5. **DO NOT** set `Owner` property on child windows
6. Add cleanup logic in `MainViewModel.CloseAllChildWindows()` if needed

**Finding and Monitoring Specific Fields**
1. **By Tag**: Use `RegisterLookupHelper.FindFieldViewModelsByTag(tree, "TagName")`
2. **By Register Name**: Use `RegisterLookupHelper.FindRegisterByName(tree, "RegisterName")`
3. **Monitor Changes**:
   ```csharp
   var taggedVM = new TaggedFieldsViewModel(logger);
   taggedVM.LoadFields(registerTree, new[] { "MotorControl", "Status" });
   taggedVM.RegisterAction("MotorControl", field => {
       // Execute when field value changes
       logger.Information($"Field {field.Name} changed to {field.NumericValue}");
   });
   ```

**Working with Chip Definition Files (Embedded Resources)**
1. **Adding new chip definitions**:
   - Place JSON file in `chips/` folder in source code
   - Add to `.csproj` as `<EmbeddedResource Include="chips\YourChip.json" />`
   - File will be embedded in executable on next build
2. **Testing chip definitions during development**:
   - Option 1: Place JSON in `bin/Debug/net9.0-windows/chips/` (overrides embedded)
   - Option 2: Rebuild project to update embedded resource
3. **User overrides in production**:
   - Users can place custom JSON in `chips/` folder next to executable
   - File system version takes priority over embedded resource
   - No need to rebuild application

**Adding Design-Time Data to New Views**
1. In ViewModel constructor:
   ```csharp
   if (DesignerProperties.GetIsInDesignMode(new DependencyObject()))
   {
       // Create sample data for Designer preview
       MyCollection.Add(new SampleItem { Name = "Preview Item" });
   }
   ```
2. In XAML root element: `d:DataContext="{d:DesignInstance Type=local:MyViewModel}"`

## Additional Documentation

**User Guides**
- `README.md`: Complete user guide with feature descriptions, hardware protocol, and usage instructions

**Technical Documentation**
- `WPF_DI_DataContext綁定機制.md`: In-depth DI architecture, service registration, and DataContext binding
- `CommunityToolkit_重構說明.md`: CommunityToolkit.Mvvm refactoring notes and Source Generator usage
- `USB_HID自動偵測與讀寫流程.md`: USB auto-detection and HID communication flow
- `HID_REPORT_PARSER_實作說明.md`: HID report parser implementation and event-driven architecture
- `REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md`: Register system developer guide (Traditional Chinese)
- `REGISTER_COLOR_HIGHLIGHTING.md`: Register value change highlighting feature
- `DESIGN_TIME_DATA.md`: WPF design-time data preview guide
- `TaggedFields/TAGGED_FIELDS_DEMO.md`: Tagged fields monitoring system
- `專案摘要.md`: Project summary with complete feature checklist (Traditional Chinese)

**When to Consult Each Document**
- For **DI and startup flow details**: See `WPF_DI_DataContext綁定機制.md`
- For **MVVM patterns and Source Generators**: See `CommunityToolkit_重構說明.md`
- For **USB communication and auto-connect**: See `USB_HID自動偵測與讀寫流程.md`
- For **HID event-driven reading**: See `HID_REPORT_PARSER_實作說明.md`
- For **field tagging and monitoring**: See `TaggedFields/TAGGED_FIELDS_DEMO.md`
- For **design-time preview**: See `DESIGN_TIME_DATA.md`
- For **JSON file format**: See this document's "File Format" section above
- For **hardware communication protocol**: See `README.md`
- For **feature checklist and statistics**: See `專案摘要.md`
