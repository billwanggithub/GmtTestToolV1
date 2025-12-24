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
powershell -ExecutionPolicy Bypass -File "D:\Temp\register\WpfApp1\DeleteReservedFiles.ps1"
```

This script scans and removes reserved filenames that may have been accidentally created during development.

## Dependencies

- **.NET 9.0 Windows** - Target framework
- **CommunityToolkit.Mvvm 8.3.2** - MVVM source generators (`[ObservableProperty]`, `[RelayCommand]`)
- **Newtonsoft.Json 13.0.3** - JSON serialization for XML/JSON conversion
- **System.IO.Ports 9.0.0** - Serial port communication with hardware

## Architecture Overview

This is a WPF application for visualizing and editing microcontroller registers using MVVM architecture with CommunityToolkit.Mvvm.

**Supported Devices**: Originally designed for STM32F411, now supports multiple MCU families (M8322, M8421, etc.) with multi-chip XML format and bidirectional XML/JSON conversion.

### Core Architecture Patterns

**MVVM with Source Generators**
- All ViewModels inherit from `ObservableObject` and use `[ObservableProperty]` attribute for property generation
- Commands use `[RelayCommand]` attribute which auto-generates `{MethodName}Command` properties
- Example: `[RelayCommand] private void LoadSvdFile()` generates `LoadSvdFileCommand`

**Multi-Chip XML Format Support**
- XML structure: `<devices>` → `<device>` → `<chip>` → `<peripherals>` → `<peripheral>` → `<registers>`
- Parser supports multiple chips per device (e.g., M8322AB, M8322CA, M8421AB, M8421CA)
- No `baseAddress` is used - `addressOffset` is treated as absolute address
- `PeripheralModel.BaseAddress` is always set to 0

**Data Flow**
```
M8322.xml → SvdParser.GetAvailableChips() → ChipInfo[]
                                          ↓
M8322.xml + chipName → SvdParser.ParseSvdFile() → PeripheralModel[]
                                                 ↓
                                          RegisterItemViewModel (TreeView)
```

**File Format Support**
- **XML Format** (Primary): CMSIS-SVD 1.1 compatible with custom `<tag>` element for metadata
- **JSON Format** (Export/Import): Bidirectional conversion via `FormatConverter` service
  - Complete device: `{ protocol, devices[] }` structure with all chips
  - Single chip: `{ name, hardwareVersion, peripherals[] }` for focused export
  - See `FORMAT_CONVERSION_README.md` for conversion workflows

**Global Numeric Format**
- `NumericFormat` enum: Hex, Decimal, Binary, Octal
- `GlobalFormat` property in MainViewModel controls all register value displays
- `UpdateAllFieldsFormat()` recursively updates entire tree when format changes

### Key Components

**Models/** - Pure data models with CommunityToolkit.Mvvm
- `RegisterModel.cs`: Contains `FieldModel`, `RegisterModel`, `PeripheralModel` classes
  - All inherit from `ObservableObject`
  - Use `[ObservableProperty]` for all UI-bound properties
  - Bit manipulation in `UpdateValueFromField()` and `UpdateFieldsFromValue()`
- `ChipInfo.cs`: Chip metadata for ComboBox selection
- `SvdParser.cs`: XML parser with two main methods:
  - `GetAvailableChips(path)`: Returns all chips from all devices
  - `ParseSvdFile(path, chipName)`: Parses specific chip's registers

**ViewModels/** - MVVM view models
- `MainViewModel.cs`: Main window logic
  - `AvailableChips`: ObservableCollection for ComboBox
  - `SelectedChip`: Triggers reload via `OnSelectedChipChanged()`
  - Hardware commands use `CanExecute = nameof(CanExecuteHardwareCommands)`
- `RegisterItemViewModel.cs`: TreeView node representation
  - Three types: `Peripheral`, `Register`, `Field`
  - `FromPeripheral()`, `FromRegister()`, `FromField()` factory methods

**Services/** - Hardware communication and utilities
- `IHardwareInterface`: Common interface for all hardware services
- `MockHardwareService`: In-memory simulation with random values
- `SerialPortService`: UART protocol (R:address\n, W:address:value\n)
- `FormatConverter`: XML ↔ JSON bidirectional conversion
  - `ConvertXmlToJson(xmlPath, jsonPath, chipName?)`: Export to JSON (all chips or single chip)
  - `ConvertJsonToXml(jsonPath, xmlPath)`: Import from JSON
  - Data structures: `DeviceData`, `DeviceInfo`, `ChipData`, `PeripheralData`, `RegisterData`, `FieldData`
  - Uses Newtonsoft.Json with camelCase property names and indented formatting

**Converters/** - WPF value converters
- `HexConverter`: Bidirectional uint ↔ "0x{0:X8}" conversion
- `BoolToVisibilityConverter`, `ItemTypeToVisibilityConverter`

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
3. User changes selection → auto-reloads via `LoadSvdFile()`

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

**XML Parsing Specifics**
- `displayName` is ignored when identical to `name`
- Default `size` is 0x20 (32 bits) if not specified
- All descriptions are trimmed with `.Trim()`
- Supports `derivedFrom` attribute for peripheral inheritance
- Custom `<tag>` element preserved during XML/JSON conversion

## Testing and Utilities

**TestConversion.cs** - Format conversion testing utility
- `RunTest(xmlPath)`: Test XML → JSON → XML round-trip conversion
- Validates data integrity and format preservation after conversion

## Additional Documentation

- `README.md`: Complete user guide with feature descriptions and usage instructions
- `FORMAT_CONVERSION_README.md`: Detailed XML/JSON conversion technical documentation
- `CONVERSION_GUIDE.md`: Quick visual guide for conversion workflows
- `專案摘要.md`: Project summary in Traditional Chinese
- `CommunityToolkit_重構說明.md`: CommunityToolkit.Mvvm refactoring notes
