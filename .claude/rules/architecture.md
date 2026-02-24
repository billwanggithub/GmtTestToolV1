# Architecture Reference

## MVVM + Source Generators

- CommunityToolkit.Mvvm Source Generators (see [README.md](../../README.md#mvvm-with-source-generators))
- ViewModels must be `partial class`
- Properties: `[ObservableProperty]`, Commands: `[RelayCommand]` (no manual implementation)
- Private fields: `_camelCase` → Generated properties: `PascalCase`
- Change hooks: `partial void OnPropertyChanged(Type value)`

## Dependency Injection

### Service Lifetimes

- **Singleton**: `ILogger`, `MainViewModel`, `ConsoleViewModel`, config services (`I2cConfigService`, `UartConfigService`, `PwmConfigService`, `ConfigurationManager`), `ChipModelCacheService`, `ChipStateService`, `PlotService`
- **Transient**: `MainWindow`, `ConsoleWindow`, child windows, `RegisterViewViewModel`, chip-specific ViewModels

### Injection Pattern

```csharp
// ✅ Always use constructor injection (never `new`)
public class MyViewModel : ObservableObject
{
    private readonly ILogger _logger;
    public MyViewModel(ILogger logger) { _logger = logger; }
}
```

Reference: `WPF_DI_DataContext綁定機制.md`

## Hardware Communication

Architecture and protocol combos: see [README.md](../../README.md#硬體通訊架構)

**Important**: HID and CDC are completely different USB classes with different drivers/APIs.

### Guarded Execution Pattern

All hardware services must use this pattern:

```csharp
private async Task ExecuteGuardedAsync(Func<Task> action, string name)
{
    if (!IsConnected) throw ...;
    if (IsBootDevice()) return;
    if (!await _lock.WaitAsync(...)) throw ...;
    try { await action(); }
    finally { _lock.Release(); }
}
```

### Event-Driven HID Reading

⚠️ **Never use polling loops for HID queue**

```csharp
// ✅ Event-driven with zero CPU consumption
var data = await _hidReportParser.WaitForCommandAsync(timeout);
```

Reference: `USB_HID自動偵測與讀寫流程.md`, `HID_REPORT_PARSER_實作說明.md`

### MXXXX UART Commands (A0-A9)

MXXXX chips use UART over HID with `UART:setb` encapsulation:

| Cmd | Format | Function | Response | Location |
|-----|--------|----------|----------|----------|
| **A2** | `A2[Addr]` | Read single register | UART stream | `UartOverHidService.cs:340` |
| **A3** | `A3[Addr][Length]` | Read multiple registers | UART stream | `UartOverHidService.cs:444` |
| **A0** | `A0[Addr][Data...]` | Batch write (implicit length) | None | `UartOverHidService.cs:577` |
| **A1** | `A1[Addr][Length][Data...]` | Batch write (explicit length) | None | `UartOverHidService.cs:572` |
| **A6** | `A6` | Reload memory | None | `UartOverHidService.cs:669` |
| **A7** | `A7[Addr]` | Write single eFuse byte ⚠️ | None | `UartOverHidService.cs:691` |
| **A8** | `A8[Addr][Length]` | Write multiple eFuse bytes ⚠️ | None | `UartOverHidService.cs:746` |
| **A9** | `A9[Data]` | Handshake | UART single byte | `UartOverHidService.cs:811` |

**High-level wrappers** (`MxxxxProtocolService.cs`):
- `ReloadMemoryDataAsync()` - A6 wrapper (line 318)
- `ProgramEfuseAsync(addr, length, confirmed)` - A7/A8 wrapper with safety confirmation (line 348)
- `PerformHandshakeAsync(data, expectedResponse)` - A9 wrapper with validation (line 412)

⚠️ **eFuse commands (A7/A8) are irreversible**: must set `confirmed = true`

Reference: `MXXXX_API_REFERENCE.md`, `UART_OVER_HID_COMMAND_FLOW.md`

## ViewModel Hierarchy

```
MainViewModel
  ↓ manages CurrentFamilyViewModel
IChipFamilyViewModel
  ├─ MxxxxViewModel (MXXXX series)
  ├─ GxxxxViewModel (GXXXX series)
  └─ GenericChipFamilyViewModel
       ↓ each manages
ISpecificChipViewModel (e.g., M8322caViewModel)
```

- Dynamic view resolution: WPF `DataTemplate` + `ContentControl` (ViewModel-First navigation)
- All chip family ViewModels inherit `ChipFamilyViewModelBase` (OPT-2 Template Method Pattern)

## Data Flow

### Chip Loading

```
MXXXX.json → GetAvailableChips() → ChipInfo[] (ComboBox)
  → user selects → ParseJsonFile(chipName) → PeripheralModel[]
  → ChipModelCacheService (Singleton cache) → RegisterItemViewModel (TreeView)
```

### Multi-Window Data Sync

`ChipModelCacheService` (Singleton) ensures all `RegisterViewViewModel` (Transient) share the same `PeripheralModel` cache. `RegisterItemViewModel` must implement `IDisposable` and unsubscribe Model events in `ClearRegisterTree` to prevent memory leaks.

### Embedded Resource Priority

File system → Embedded resources

## Operation Modes

- **UserMode** (default): hides peripherals with `tag: "backdoor"`
- **BackDoorMode**: `Ctrl+Shift+Alt+F11` — shows all hidden registers
- **EngineeringMode**: `Ctrl+Shift+Alt+F1` — shows all hidden registers

Shortcuts via `App.xaml.cs` `EventManager.RegisterClassHandler`, effective in all windows. Filter: `item.Peripheral.Tag.Contains("backdoor")`.
