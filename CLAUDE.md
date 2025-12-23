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

## Architecture Overview

This is a WPF application for visualizing and editing microcontroller registers using MVVM architecture with CommunityToolkit.Mvvm.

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

**Services/** - Hardware communication abstraction
- `IHardwareInterface`: Common interface for all hardware services
- `MockHardwareService`: In-memory simulation with random values
- `SerialPortService`: UART protocol (R:address\n, W:address:value\n)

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
