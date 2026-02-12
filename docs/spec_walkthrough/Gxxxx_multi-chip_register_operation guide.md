# GXXXX Multi-chip Register Operation Guide

## Description

This document describes how to operate multiple chips register view in GXXXX application.

## Configuration

### Enabling Multi-Chip Mode

Multi-chip mode is configured in `appsettings.json`. The application reads this configuration on startup to determine which chips to display and how to organize them.

**Build Configuration Switching** (Updated 2026-02-12):

The project supports VS build configurations that automatically select the correct `appsettings.json` variant:

| Build Configuration | ChipFamily | Source File |
|---------------------|------------|-------------|
| `Debug-GXXXX` / `Release-GXXXX` | GXXXX | `appsettings_gxxxx.json` |
| `Debug-MXXXX` / `Release-MXXXX` | MXXXX | `appsettings_mxxxx.json` |
| `Debug` / `Release` (default) | MXXXX | `appsettings_mxxxx.json` |

The build target `CopyChipFamilyConfig` copies the appropriate variant to `$(OutputPath)appsettings.json` after each build. Edit the source files (`appsettings_gxxxx.json` / `appsettings_mxxxx.json`) in the project root to change settings.

**Current Configuration Example** (from `appsettings_gxxxx.json`):

```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": [
      "G8201:0x48",
      "G8203:0x48",
      "G8202P:0x48",
      "G8202L:0x72"
    ]
  }
}
```

### Configuration Fields

| Field | Type | Description | Example Values |
|-------|------|-------------|----------------|
| `chipFamily` | string | Must NOT be `"MXXXX"` to enable multi-chip mode. Typically set to `"GXXXX"` for GXXXX family features | `"GXXXX"`, `"MXXXX"` |
| `multiChipView.enabled` | boolean | Enables/disables multi-chip tab layout | `true`, `false` |
| `multiChipView.chipNames` | string[] | Array of chip names with optional I2C address override | `["G8202P:0x48", "G8202L:0x72"]` |

### chipNames Format

Each entry in `chipNames` supports two formats:

| Format | Example | Description |
|--------|---------|-------------|
| `"ChipName"` | `"G8202P"` | Chip name only; uses the default I2C address from `GXXXX.json` |
| `"ChipName:0xAddress"` | `"G8202P:0x48"` | Chip name with I2C address override (7-bit hex) |

The `ChipName:0xAddress` format allows overriding the default I2C address defined in `GXXXX.json` for each chip. This is useful when:
- The same chip type is used at different I2C addresses on the board
- Customer-specific hardware uses non-default addresses
- Testing with address-shifted configurations

The address is specified in **7-bit format** (e.g., `0x48`) and is automatically converted to 8-bit format (e.g., `0x90`) for hardware communication.

### Configuration Examples

**Example 1: Multi-Chip Mode with Address Override**
```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8201:0x48", "G8203:0x48", "G8202P:0x48", "G8202L:0x72"]
  }
}
```
Result: Four tabs, each with independent register sets. Each chip uses the specified I2C address instead of the default from `GXXXX.json`.

**Example 2: Multi-Chip Mode without Address Override**
```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P", "G8202L"]
  }
}
```
Result: Two tabs with G8202P and G8202L, using default I2C addresses from `GXXXX.json`.

**Example 3: Single Chip Mode**
```json
{
  "chipFamily": "GXXXX",
  "chipName": "G8202P",
  "multiChipView": {
    "enabled": false,
    "chipNames": []
  }
}
```
Result: Single chip view for G8202P only.

**Example 4: Mixed Format (Some with Override, Some without)**
```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P:0x50", "G8202L", "G8201:0x49"]
  }
}
```
Result: Three tabs. G8202P uses address 0x50, G8202L uses its default address from `GXXXX.json`, G8201 uses address 0x49.

### Important Notes

- **Chip Definition File**: All GXXXX chips are defined in a single file `chips/GXXXX.json`. The chip name portion in `chipNames` entries must match a chip definition within this file (e.g., G8202P, G8202L, G8200, etc.)
- **Case-Insensitive Match**: Chip name matching is **case-insensitive** (`OrdinalIgnoreCase`). Both `"G8202P"` and `"g8202p"` will match the same chip definition.
- **Address Override Priority**: When an address is specified in `chipNames` (e.g., `"G8202P:0x48"`), it takes priority over the default address in `GXXXX.json`
- **Application Restart**: Changes to `appsettings.json` require application restart to take effect
- **Family Requirement**: Multi-chip mode is enabled when `chipFamily` is NOT `"MXXXX"` and `multiChipView.enabled` is `true` with at least one chip name. The check is: `!isMxxxx && enabled && chipNames.Any()` (GxxxxViewModel.cs:224-225)
- **Available Chips**: To see all available GXXXX chips, open `chips/GXXXX.json` and look for `"name"` fields under `devices[].chips[]`
- **Address Parsing**: The `ChipNameParser` class (Helpers/ChipNameParser.cs) handles parsing the `"ChipName:0xAddress"` format. Invalid addresses (out of 7-bit range 0x00-0x7F) are ignored and the chip falls back to its default address.

### I2C Address Handling in Multi-Chip Mode

Each chip in multi-chip mode maintains its own independent I2C address. The address can come from three sources:

1. **Default**: The address defined in `GXXXX.json` chip definition
2. **Override**: The address specified in `appsettings.json` via `"ChipName:0xAddress"` format (takes priority over default)
3. **Toolbar Edit**: The user can edit the I2C address directly on each chip tab's toolbar via the `I2cAddressDisplay` input field (highest priority, runtime only)

#### Address Source Priority

```
Toolbar edit (I2cAddressDisplay)       <-- Highest priority (runtime)
         | (if not edited)
appsettings.json "ChipName:0xAddress"  <-- Startup override
         | (if not specified)
GXXXX.json chip definition address     <-- Default fallback
```

#### Default Address (from GXXXX.json)

```json
{
  "name": "G8202P",
  "address": "0x48",
  "is8BitAddress": false,
  "protocol": "I2C"
}
```

#### Override Address (from appsettings.json)

```json
{
  "multiChipView": {
    "chipNames": ["G8202P:0x50", "G8202L:0x72"]
  }
}
```

In this example, G8202P uses 0x50 instead of its default 0x48 from `GXXXX.json`.

**Key Features** (Updated 2026-02-12):
- **appsettings.json Address Override**: The `"ChipName:0xAddress"` format in `chipNames` overrides the default address from `GXXXX.json`. This is parsed by `ChipNameParser` and applied via `SetI2cAddressOverride()` during chip loading.
- **Toolbar Editable I2C Address**: Each chip tab displays an editable I2C address field (`I2cAddressDisplay`) on the toolbar. Users can change the address at runtime; the change is applied immediately to `I2cDeviceAddress` and used for all subsequent hardware communication including backdoor enter/exit.
- **7-bit to 8-bit Conversion**: Both default and override addresses use 7-bit format (e.g., 0x48), which are automatically converted to 8-bit format (e.g., 0x90) for hardware communication
- **Independent Address Isolation**: Each chip tab maintains its own I2C address, preventing interference from shared configuration. In independent mode (`_disableGlobalSync = true`), address changes do NOT broadcast to the global `I2cConfigService`.
- **Persistent Override on Tab Switch**: The override address is stored in `_originalI2cDeviceAddress`, ensuring the correct address is restored when switching back to a tab
- **Direct Hardware Service Update**: In independent mode, the override address is directly set on the hardware service (`i2cSvc.DeviceAddress = overrideAddr8Bit`) bypassing the global sync mechanism
- **Backdoor Uses Current Address**: Backdoor enter/exit commands in all chip ViewModels (G8201, G8202P, G8203, G8202L) read the I2C address from `RegisterViewViewModel.I2cDeviceAddress` — the single source of truth that reflects toolbar edits, appsettings overrides, and JSON defaults. This ensures backdoor operations always target the correct address.
- **Optimized JSON Loading**: `GXXXX.json` is loaded once via `PreloadChipDefinitionsAsync()` and shared across all chip tabs via `SelectChipByNameWithPreloadedChipsAsync()` (83% reduction in file reads)

**Address Override Flow**:
```
appsettings.json: "G8202P:0x50"
  | ChipNameParser.Parse()
SetI2cAddressOverride(0x50)
  | LoadChipDefinition()
ParseI2cAddress() -> 0xA0 (8-bit)
  | (independent mode)
i2cSvc.DeviceAddress = 0xA0  <- direct set, no global broadcast
_originalI2cDeviceAddress = 0xA0  <- preserved for tab switch
```

**Toolbar Edit Flow**:
```
User edits I2cAddressDisplay on chip tab toolbar
  | I2cAddressDisplay.set parses hex string
I2cDeviceAddress = new 8-bit address
  | OnI2cDeviceAddressChanged()
Hardware service updated (if connected)
  | All subsequent operations (read/write/backdoor) use new address
```

**Address Examples**:
| Chip | Source | 7-bit Address | 8-bit Address (Hardware) | Display in Log |
|------|--------|--------------|-------------------------|----------------|
| G8202P | GXXXX.json default | 0x48 | 0x90 | I2C (0x90 [8-bit]) |
| G8202P | appsettings override | 0x50 | 0xA0 | I2C (0xA0 [8-bit]) |
| G8202P | toolbar edit | 0x55 | 0xAA | I2C (0xAA [8-bit]) |
| G8202L | appsettings override | 0x72 | 0xE4 | I2C (0xE4 [8-bit]) |
| G8200 | GXXXX.json default | 0x50 | 0xA0 | I2C (0xA0 [8-bit]) |

**Technical Implementation**:
- `ChipNameParser.Parse()` splits `"ChipName:0xAddress"` into chip name and optional address (Helpers/ChipNameParser.cs:17)
- `SetI2cAddressOverride()` stores the override address before chip loading (RegisterViewViewModel.cs:494)
- `ParseI2cAddress()` converts 7-bit to 8-bit format (RegisterViewViewModel.cs:1713)
- In independent mode, override is applied directly to `IHardwareInterface` as `II2cService` (RegisterViewViewModel.cs:2301-2308)
- `_originalI2cDeviceAddress` is updated after override to ensure correct tab-switch restoration (RegisterViewViewModel.cs:2316)
- `OnI2cDeviceAddressChanged` skips `UpdateDeviceAddressAsync` when `_disableGlobalSync=true` to prevent background tab loading from overwriting the active tab's address (RegisterViewViewModel.cs:788-804)
- `I2cAddressDisplay` property (RegisterViewViewModel.cs:332-348) provides a two-way hex string binding for the toolbar TextBox; setting it parses the hex value and updates `I2cDeviceAddress`
- `GetI2cAddress()` in chip ViewModels (G8201, G8202P, G8203, G8202L) reads `RegisterViewViewModel.I2cDeviceAddress` directly, ensuring backdoor commands use the current address (commit 7637b1e)

**I2C Test View Synchronization** (Updated 2026-02-12):

Two-way synchronization between chip tabs and I2C Test View:

**Direction 1: Tab Switch -> I2C Test View**
- When switching between chip tabs, the active tab's I2C address is automatically synchronized to I2C Test View
- This allows I2C Test View to always show and use the address of the currently active chip
- Synchronization occurs via `I2cConfigService` shared configuration service
- Log message: `[MultiChip Sync] Current chip I2C address: 0xXX -> Syncing to I2C Test View`
- Implementation:
  - `GxxxxViewModel.UpdateActiveRegisterView()` calls `SyncI2cAddressToConfigServiceAsync()` on tab switch (GxxxxViewModel.cs:1022)
  - `RegisterViewViewModel.SyncI2cAddressToConfigServiceAsync()` reads the per-tab `I2cDeviceAddress` property (not the shared service address) and updates the config service (RegisterViewViewModel.cs:1243)
  - `I2cTestViewModel` receives update via `I2cConfigService.I2cConfigChanged` event
- Only applies when the active chip tab protocol is I2C

**Direction 2: I2C Test View -> Active Tab**
- When the user changes the I2C address in I2C Test View, the change is forwarded to the active chip tab
- Implementation:
  - `GxxxxViewModel.OnI2cConfigChangedForMultiChip()` listens for `I2cConfigService.I2cConfigChanged` events (GxxxxViewModel.cs:1036)
  - Ignores events from `RegisterViewViewModel` sender (to prevent feedback loops from tab switch sync)
  - Calls `RegisterViewViewModel.UpdateI2cDeviceAddressFromExternal()` on the active tab (RegisterViewViewModel.cs:1268)
  - `UpdateI2cDeviceAddressFromExternal()` updates both hardware service and UI property without re-broadcasting to config service

**Address Restoration on Tab Switch**:
- When switching away from a tab, `RestorePreviousTabOriginalAddress()` is called (GxxxxViewModel.cs:979)
- This restores the previous tab's `_originalI2cDeviceAddress` (the configured address, not any I2C Test View override)
- This ensures each tab always returns to its configured address when switched back to

**Independent mode isolation**: Each tab's `I2cDeviceAddress` property is independent; only the active tab syncs to the config service on tab switch. Background tab loading does not affect the active tab's address in I2C Test View.
- Tab switch log shows the actual override address: `[MultiChipView] Switched to tab: G8202P (I2C Address: 0x50)`

**Backdoor I2C Address** (Updated 2026-02-12, commit 7637b1e):

Backdoor enter/exit commands in all GXXXX chip ViewModels use `RegisterViewViewModel.I2cDeviceAddress` as the single source of truth for the I2C address. This means:
- If the user changes the address via the toolbar, backdoor commands will use the new address
- If the address was set via appsettings.json override, backdoor commands will use that override
- If no override exists, backdoor commands will use the default address from GXXXX.json

**Previous behavior** (before fix): `GetI2cAddress()` parsed the address from `RegisterView.SelectedChip.Address` (the static chip JSON definition) and fell back to a hardcoded default (e.g., `0x48`). Toolbar edits were ignored by backdoor commands.

**Current behavior**: `GetI2cAddress()` reads `RegisterViewViewModel.I2cDeviceAddress` directly:
```csharp
private byte GetI2cAddress(byte defaultAddress7Bit)
{
    if (RegisterView is RegisterViewViewModel concreteVm)
    {
        return concreteVm.I2cDeviceAddress;  // Already 8-bit, reflects toolbar/override
    }
    return (byte)(defaultAddress7Bit << 1);  // Fallback (RegisterView is null)
}
```

**Affected ViewModels**: `G8201ViewModel`, `G8202pViewModel`, `G8203ViewModel`, `G8202lViewModel`

## GXXXX Multi-chip Register Operation

**These rules apply to ALL GXXXX family chips** (G8200, G8201, G8202L, G8202P, G8203, and any other chips defined in `chips/GXXXX.json`)

- For multiple chips view control, each chip has its own register set.
- Each chip has two synchronized register views: one is on the chip tab, the other one can be opened as register view window using "open register" button on GXXXX view left navigation panel
- These two register views are synchronized, any change on one view will be reflected on the other view.
- **All GXXXX chips follow the same multi-chip operation rules**: independent register sets, synchronized views, and shared model architecture.

### Chip-Specific ViewModel Resolution

Each chip name is resolved to a specific ViewModel class via `ResolveSpecificViewModel()` (GxxxxViewModel.cs:367-378):

| Chip Name | ViewModel Class | Has Controls Tab |
|-----------|----------------|-----------------|
| `G8201` | `G8201ViewModel` | No |
| `G8202L` | `G8202lViewModel` | No |
| `G8202P` | `G8202pViewModel` | Yes |
| `G8203` | `G8203ViewModel` | No |
| Others | `GenericSpecificChipViewModel` | No |

Each ViewModel extends `SpecificChipViewModelBase` and has its own independent `RegisterView` property assigned during tab creation.

### Register Window UI Behavior

When opening a register view window via the "Open Register" button in multi-chip mode:

**UI Simplification Rules**:
- The chip selection combobox (showing chip name) is **hidden** (`ChipComboBoxVisibility = Collapsed`)
- The reload button ("重新載入") is **shown** (allows reloading chip definition without switching chips)
- The chip context is already determined by the active tab when the window is opened
- Users cannot switch chips within the register window - they must use the tab interface

**Rationale**:
- Prevents confusion: the chip is already selected by tab context
- Consistent with in-tab register view behavior
- Encourages proper workflow: tab switching for chip selection, window for expanded view

**Implementation Details**:

1. **ViewModel Reuse for Synchronization** (ViewModels/Families/GxxxxViewModel.cs:546-563):
   - The `OpenRegister()` command **reuses the exact same RegisterViewViewModel instance** from the chip tab
   - Tab and window share the same ViewModel instance, ensuring real-time bidirectional synchronization
   - Tab RegisterViewViewModel instances are stored in `_tabRegisterViewModels` dictionary during tab creation (GxxxxViewModel.cs:783)

2. **Toolbar Visibility Management**:
   - `SetGxxxxMultiChipMode(true)` is called during tab creation to configure visibility (RegisterViewViewModel.cs:520-526):
     - `ChipComboBoxVisibility = Collapsed` (hides chip selection ComboBox)
     - `ReloadButtonVisibility = Visible` (shows reload button)
   - `ShowChipSelectionToolbar()` is called when window closes (restores toolbar in tab view)
   - This ensures the tab view remains usable after closing the popup window

3. **Window Reuse Logic** (ViewModels/Families/GxxxxViewModel.cs:500-523):
   - Only **one window per chip** is allowed at any time
   - Clicking "Open Register" when window already exists activates the existing window
   - Windows are tracked in `_openRegisterWindows` dictionary by chip name

**Visual Reference**: The hidden controls include the "Chip:" label and chip selection ComboBox that normally appear in the top toolbar of the register view. The reload button remains visible.

### Register Window Synchronization Rules

The following three rules govern the synchronization behavior between chip tabs and register windows:

#### Rule 1: Window Reuse and Activation

**Requirement**: If a register view window is already opened for a chip, clicking "Open Register" again should activate the existing window instead of creating a duplicate.

**Implementation**:
- Windows are tracked in `_openRegisterWindows` dictionary (key: chip name, value: Window instance)
- When `OpenRegister()` is called, it first checks if a window already exists for the chip
- If window exists and is visible, it activates the existing window using `Activate()`, `Focus()`, and temporary `Topmost` flag
- If window exists but is closed (stale reference), it removes the stale reference and creates a new window
- This ensures only one window per chip at any time

**Code Location**: `ViewModels/Families/GxxxxViewModel.cs:500-523`

#### Rule 2: One Window Per Chip

**Requirement**: Different chips open different register view windows. There should be only ONE window per chip at any time.

**Implementation**:
- Dictionary-based tracking ensures only one window entry per chip name
- When a window is closed, the `Closed` event handler removes it from the tracking dictionary
- Event handlers are also tracked separately in `_windowClosedHandlers` for proper cleanup
- Prevents duplicate windows and memory leaks

**Guarantees**:
- Chip A (e.g., G8202P) -> One window instance maximum
- Chip B (e.g., G8202L) -> One window instance maximum
- Attempting to open a second window for the same chip activates the existing one

**Code Location**: `ViewModels/Families/GxxxxViewModel.cs:27, 589-603`

#### Rule 3: Shared RegisterViewViewModel Instance

**Requirement**: Tab and window for the same chip share the exact same `RegisterViewViewModel` instance, enabling real-time bidirectional synchronization.

**Implementation** (Updated 2026-02-02, commit a48e6a5):
- During multi-chip tab creation, each tab's `RegisterViewViewModel` is stored in `_tabRegisterViewModels` dictionary
- When opening a register window, `GetOrCreateRegisterViewModel()` retrieves the tab's ViewModel instance from the dictionary
- The window reuses this **exact same instance** instead of creating a new one
- Changes to observable properties in either view immediately propagate to the other via WPF's `INotifyPropertyChanged`

**Synchronization Behavior**:
- User changes register value in tab -> Window updates instantly (real-time)
- User changes register value in window -> Tab updates instantly (real-time)
- Both views observe the same observable properties on the shared ViewModel instance
- Cross-chip isolation maintained: G8202P and G8202L have independent ViewModel instances (SetIndependentMode)
- **Performance**: Zero-latency synchronization through direct property observation (no polling or message passing)

**Toolbar Lifecycle**:
- When window opens: `SetGxxxxMultiChipMode(true)` ensures ComboBox hidden, reload button visible (GxxxxViewModel.cs:550)
- When window closes: `ShowChipSelectionToolbar()` is called (restores toolbar in tab view) (GxxxxViewModel.cs:596)
- This ensures the tab view remains fully functional after the window is closed

**Code Locations**:
- Tab ViewModel storage: `ViewModels/Families/GxxxxViewModel.cs:783`
- Window ViewModel reuse: `ViewModels/Families/GxxxxViewModel.cs:569-584` (GetOrCreateRegisterViewModel)
- Window creation: `ViewModels/Families/GxxxxViewModel.cs:546-563` (CreateNewRegisterWindow)
- Window closed handler: `ViewModels/Families/GxxxxViewModel.cs:589-603` (CreateWindowClosedHandler)

**Architecture Benefits**:
- **Zero Overhead**: No message passing, no event marshalling
- **Guaranteed Consistency**: Single source of truth (one ViewModel instance)
- **Memory Efficient**: No duplicate data structures
- **Developer Friendly**: Standard WPF data binding, no custom sync logic

**Important Note**: Each chip family (e.g., different chip models within GXXXX) maintains independent RegisterModel instances through `SetIndependentMode()` to prevent cross-chip register value contamination.

**Technical Reference**:
- Commit: `a48e6a5` - "feat: implement GXXXX register window-tab synchronization via shared ViewModel"

### Tab Switching Behavior

When switching between chip tabs in multi-chip mode, the following automatic behaviors occur:

**Automatic Updates on Tab Switch:**
1. **Previous Tab Address Restoration**: `RestorePreviousTabOriginalAddress()` restores the previous tab's configured I2C address, discarding any I2C Test View override (GxxxxViewModel.cs:966, 979-989)
2. **Active RegisterView Switch**: The application switches to the selected chip's `RegisterViewViewModel` instance
3. **I2C Address Synchronization**: The I2C device address of the newly selected chip is automatically synchronized to the shared `I2cConfigService` (GxxxxViewModel.cs:1022)
   - This ensures that the I2C Test View always uses the correct address for the currently selected chip
   - The synchronization only occurs if the current protocol is I2C
4. **CRC Update**: The CRC value for the selected chip's register set is recalculated and displayed (GxxxxViewModel.cs:1025)
5. **RegisterView Property Notification**: Forces DataTemplate binding refresh for the new RegisterView (GxxxxViewModel.cs:971, 1029)
6. **Logging**: A log entry is created indicating the tab switch and the I2C address of the selected chip

**Example Log Output:**
```
[MultiChipView] Switched to tab: G8202P (I2C Address: 0x48)
[MultiChip Sync] Current chip I2C address: 0x90 -> Syncing to I2C Test View
[MultiChipView] Active RegisterView CRC: 0x1234 (File: 0x1234)
```

**Technical Implementation:**
- The tab switching logic is handled in `GxxxxViewModel.OnSelectedTabIndexChanged()` (ViewModels/Families/GxxxxViewModel.cs:960-973)
- Previous tab index tracked via `_previousTabIndex` field (GxxxxViewModel.cs:809)
- Each chip tab maintains its own `RegisterViewViewModel` instance throughout the application lifecycle
- Switching tabs does NOT reload chip data or create new instances - it merely switches the active view
- This design ensures instant tab switching with no performance overhead

**Cross-View Synchronization:**
- Tab and window for the **same chip** share the exact same `RegisterViewViewModel` instance
- Changes made in the register window will immediately reflect in the chip tab view and vice versa (real-time bidirectional sync)
- This synchronization works through WPF's `INotifyPropertyChanged` mechanism on shared observable properties
- Different chips (e.g., G8202P vs G8202L) maintain **independent** RegisterViewViewModel instances to prevent cross-contamination
- The I2C Test View will automatically use the correct I2C address for hardware communication with the currently selected chip

### Chip-Specific Features

While all GXXXX chips share the same multi-chip architecture described above, some chips may have additional specialized controls.

#### G8202P Specific Controls

- The G8202P chip includes a special **Controls** tab with high-level UI controls for common operations
- The objects in Controls tabitem of G8202P are bound to field objects or combination of field objects of G8202P register set, any change on these objects of Control TabItem will be reflected to the fields of G8202P register set.

![G8202P Controls Tab](assets/G8202P_Controls_tab.png)

**Note**: Other GXXXX chips (G8200, G8201, G8202L, G8203, etc.) may not have this specialized Controls tab, but they all follow the same register view synchronization mechanism and multi-chip operation rules.

## Note

### User Perspective
- How synchronization works => When you change a register value in one view (tab or window), the change immediately appears in the other view
- This happens because both views are observing the same underlying register data

### Technical Implementation

The synchronization mechanism for GXXXX multi-chip mode uses a **shared ViewModel architecture**:

**Architecture Overview**:

**Layer 1: Shared ViewModel Layer** (One instance per chip)
- Tab and window for the **same chip** share the **exact same `RegisterViewViewModel` instance**
- This shared instance contains observable properties that both views bind to
- Changes to observable properties automatically propagate to all bound UI elements via WPF's `INotifyPropertyChanged`

**Layer 2: View Layer** (Multiple UI representations)
- Tab view: Displays the shared RegisterViewViewModel in the chip tab
- Window view: Displays the same shared RegisterViewViewModel in a popup window
- Both views bind to the same observable collections and properties
- Each view has its own `RegisterItemViewModel` instances for UI binding, but these wrap the same underlying models

**Layer 3: Model Layer** (Independent per chip)
- Each chip tab uses `SetIndependentMode()` to create its own `RegisterModel` and `PeripheralModel` instances
- This prevents cross-chip contamination (G8202P and G8202L have separate models)
- Models implement `INotifyPropertyChanged` for reactivity
- **Note**: Unlike other multi-view scenarios that use `ChipModelCacheService`, GXXXX multi-chip tabs use independent models to ensure different chips don't interfere with each other

**What are RegisterModel and PeripheralModel?**

`PeripheralModel` (Models/RegisterModel.cs lines 470-586):
- Represents a **peripheral module** grouping related registers
- Contains:
  - `Name`, `Description`, `Tag`: Identification properties
  - `BaseAddress`: Base address for all registers in this peripheral
  - `Registers`: List of `RegisterModel` instances belonging to this peripheral
  - `Crc`: CRC-16 checksum calculated from all register values
  - `I2cDeviceAddress`: Optional I2C device address for this peripheral
- Manages subscriber tracking to prevent duplicate logging from multiple views
- **GXXXX Structure**: GXXXX chips define two peripheral modules:
  - **"General"** peripheral (`tag: "General"`) - contains common registers
  - **"BackDoor"** peripheral (`tag: "BackDoor"`) - contains backdoor registers (visible only in BackDoor/Engineering modes)

`RegisterModel` (Models/RegisterModel.cs lines 182-465):
- Represents a **single register** within a peripheral
- Contains:
  - `Name`, `DisplayName`, `Description`, `Tag`: Identification properties
  - `AddressOffset`: Offset from peripheral's base address
  - `Value`: Current register value (observable)
  - `Size`: Register size in bits (8, 16, 32, etc.)
  - `Access`: Access mode ("read-only", "read-write", "write-only")
  - `ResetValue`: Default value after reset
  - `Fields`: List of `FieldModel` instances (bit fields within the register)
  - `ParentPeripheral`: Reference back to containing peripheral
- Provides mechanisms to prevent duplicate operations in multi-view scenarios:
  - **Thread-safe write locking** (`TryAcquireWriteLock`, `ReleaseWriteLock`): Ensures only one view writes to hardware at a time
  - **Hardware vs. user update differentiation** (`SetValueFromHardware` vs. direct `Value` setter): Prevents triggering hardware writes when reading from hardware
  - **Automatic field synchronization**: Updates all fields when register value changes (bidirectional register <-> field sync)
  - **Primary subscriber tracking** (`RegisterSubscriber`, `IsPrimarySubscriber`): Only the first subscribed view logs operations, preventing duplicate log entries
  - **Source tracking** (`_currentWriteSource`): Tracks which ViewModel initiated the write to avoid duplicate hardware operations

**How Shared ViewModel Enables Bidirectional Synchronization:**

For GXXXX multi-chip mode, tab and window share the **exact same RegisterViewViewModel instance**:

1. Tab view binds to `RegisterViewViewModel` instance #1
2. Window view binds to the **same** `RegisterViewViewModel` instance #1
3. Both views observe the same observable properties and collections
4. When **either view** triggers a property change, WPF's data binding system automatically updates **both UI representations**
5. This creates **instant bidirectional synchronization** - any change in one view immediately appears in the other

**Synchronization Flow** (Bidirectional via Shared ViewModel):

The synchronization works in BOTH directions because both views are bound to the same ViewModel instance:

**Direction 1: Tab -> Window**
1. User modifies register value in the tab view
2. The shared `RegisterViewViewModel` updates the underlying `RegisterModel` instance
3. `RegisterModel` fires `PropertyChanged` event
4. The shared ViewModel's observable properties update
5. Window's UI automatically updates via WPF data binding (same ViewModel instance)

**Direction 2: Window -> Tab**
1. User modifies register value in the window view
2. The shared `RegisterViewViewModel` updates the underlying `RegisterModel` instance
3. `RegisterModel` fires `PropertyChanged` event
4. The shared ViewModel's observable properties update
5. Tab's UI automatically updates via WPF data binding (same ViewModel instance)

**Key Characteristic**: Because both views are bound to the **exact same RegisterViewViewModel instance**, any change from any view immediately propagates through the shared observable properties to all bound UI elements via WPF's `INotifyPropertyChanged` mechanism.

**Cross-Chip Isolation**: Different chips (e.g., G8202P vs G8202L) have completely separate RegisterViewViewModel instances and underlying RegisterModel instances (via `SetIndependentMode()`), preventing any cross-chip interference.

**Preventing Duplicate Operations**: The system includes safeguards to prevent duplicate hardware operations when multiple views are synchronized:
- **Write Lock Mechanism** (`RegisterModel.TryAcquireWriteLock`): Only one view can write to a register at a time, preventing race conditions
- **Primary Subscriber Pattern** (`RegisterModel.IsPrimarySubscriber`): Only the first view logs register operations, avoiding duplicate log entries
- **Source Tracking** (`_currentWriteSource`): Tracks which view initiated the write operation
- **Hardware vs. User Updates** (`SetValueFromHardware` vs. `Value` setter): Distinguishes between hardware reads and user edits to prevent infinite update loops

**Key Components**:
- `GxxxxViewModel._tabRegisterViewModels`: Dictionary storing RegisterViewViewModel instances by chip name (enables ViewModel reuse) (GxxxxViewModel.cs:33)
- `RegisterViewViewModel.SetIndependentMode()`: Called for GXXXX tabs to create independent models per chip (prevents cross-chip contamination) (RegisterViewViewModel.cs:482)
- `RegisterViewViewModel.SetGxxxxMultiChipMode()`: Configures UI visibility for multi-chip mode (hides ComboBox, shows reload button) (RegisterViewViewModel.cs:520)
- `RegisterViewViewModel.HideChipSelectionToolbar()`: Hides entire toolbar when window opens (RegisterViewViewModel.cs:503)
- `RegisterViewViewModel.ShowChipSelectionToolbar()`: Restores toolbar when window closes (RegisterViewViewModel.cs:511)
- `GxxxxViewModel._openRegisterWindows`: Dictionary tracking open windows per chip (enforces one window per chip rule) (GxxxxViewModel.cs:27)

## Architecture Diagram

```
+-------------------------------------------------------------------+
|                        GXXXX Multi-Chip View                      |
+-------------------------------------------------------------------+
|                                                                   |
|  Chip Tab (G8202P)              "Open Register" Button            |
|  +-------------------+         +--------------------+             |
|  | Register View     |         | Register Window    |             |
|  | (in TabItem)      |<------->| (Separate Window)  |             |
|  +--------+----------+  Shared +--------+-----------+             |
|           |              VM              |                        |
|           |             Instance         |                        |
|           v                              v                        |
|  +--------------------------------------------------+            |
|  |  RegisterViewViewModel (Single Shared Instance)   |            |
|  |  - _currentFilePath: "chips/GXXXX.json"           |            |
|  |  - _isIndependentMode: true (per chip)            |            |
|  |  - _isGxxxxMultiChipMode: true                    |            |
|  |  - RegisterItems: List<RegisterItemViewModel>     |            |
|  |  - Observable Properties & Collections            |            |
|  +------------------------+--------------------------+            |
|                           |                                       |
|                           |  Contains                             |
|                           v                                       |
|              ====================================                 |
|              ||  Independent RegisterModels    ||                 |
|              ||  (Created via SetIndependent)  ||                 |
|              ||  - Address: 0x00               ||                 |
|              ||  - Value: 0x5A (Observable)    ||                 |
|              ||  - Peripherals: [...]          ||                 |
|              ====================================                 |
|                                                                   |
|  Storage: _tabRegisterViewModels["G8202P"] -> ViewModel instance  |
|                                                                   |
|  +--------------------------------------------------+            |
|  |  Different Chip Tab (G8202L)                      |            |
|  |  Has its OWN RegisterViewViewModel instance       |            |
|  |  (prevents cross-chip contamination)              |            |
|  +--------------------------------------------------+            |
|                                                                   |
+-------------------------------------------------------------------+

Legend:
- Tab and Window for SAME chip share the EXACT SAME ViewModel instance
- Both views bind to the same observable properties
- Changes propagate instantly via WPF INotifyPropertyChanged
- Different chips have completely independent ViewModel instances
```

## Multi-Chip Initialization Flow

```
GxxxxViewModel.OnAfterChipsLoadedAsync() [line 218]
  |
  Check: !isMxxxx && settings.MultiChipView.Enabled && chipNames.Any() [line 224-225]
  |
  IsMultiChipMode = true [line 228]
  |
  LoadMultiChipViewAsync(chipNames) [line 229]
  +-- Show ProgressWindow (centered, no Owner) [line 631-641]
  +-- PreloadChipDefinitionsAsync() [line 644]
  |     Load GXXXX.json once, store in _preloadedChips [line 670-701]
  |
  +-- For each chipName in chipNames:
  |     LoadChipTabAsync(chipName) [line 651]
  |     +-- ChipNameParser.Parse("G8202P:0x48") -> ("G8202P", 0x48) [line 709]
  |     +-- Find chipData in AvailableChips (case-insensitive) [line 711-712]
  |     +-- ResolveSpecificViewModel(chipName) [line 722]
  |     +-- CreateIndependentRegisterView(chipName, addressOverride) [line 723]
  |     |     +-- new RegisterViewViewModel (from DI) [line 757]
  |     |     +-- SetIndependentMode() [line 758]
  |     |     +-- SetGxxxxMultiChipMode(true) [line 759]
  |     |     +-- SetI2cAddressOverride(0x48) [line 764]
  |     |     +-- SelectChipByNameWithPreloadedChipsAsync() [line 770-773]
  |     |     +-- Store in _tabRegisterViewModels[chipName] [line 783]
  |     +-- Assign RegisterView to chip ViewModel [line 728]
  |     +-- Add MultiChipTabItem to MultiChipTabs [line 737]
  |
  +-- FinalizeMultiChipViewLoading() [line 654]
        +-- Select first tab (SelectedTabIndex = 0) [line 797]
        +-- Subscribe to I2cConfigChanged for bidirectional sync [line 802]
```

## G8202P Controls Tab Special Case

For the G8202P Controls tab, the binding is even more sophisticated:

- **Voltage Controls** (VPOS1-3, VNEG1-3): Bound to combined 10-bit values from LSB+MSB register pairs
- **VDD Settings**: Expandable section for VDD-related configuration fields (added 2026-02-12, commit 308c763)
- **Fault Flags**: Bound directly to `FieldModel` objects from registers 0x2A, 0x2B
- **Bypass Flags**: Bound to `FieldModel` objects from registers 0x24, 0x25
- **PG Selection**: Bound to register 0xE0 value

These controls are synchronized with both the register view tab AND any open register windows because they share the same `RegisterViewViewModel` instance which contains the same underlying `RegisterModel` instances.

### G8202P Voltage Controls Hardware Write Behavior

**Important**: The voltage controls (VPOS/VNEG ComboBoxes) rely on **AutoWrite** for hardware synchronization:

1. **User Changes ComboBox Value** -> The `OnVposXValueChanged` or `OnVnegXValueChanged` handler is triggered
2. **Register Values Updated** -> Both LSB and MSB register values are updated programmatically
3. **ValueChangedByUser Event** -> The register value change triggers the `ValueChangedByUser` event
4. **AutoWrite Mechanism** -> If AutoWrite is enabled (automatically enabled for I2C protocol), the system writes the new values to hardware
5. **AutoVerify (Optional)** -> If AutoVerify is enabled, the system reads back the values to verify the write operation

**Key Implementation Details** (`ViewModels/G8202pViewModel.cs`, updated 2026-02-02, commit 3a2e73c):
- Voltage change handlers **do NOT manually call WriteRegisterCommand**
- They update `Register.Value` directly, which triggers the AutoWrite mechanism
- This prevents duplicate writes (previously each register was written twice: once by AutoWrite, once manually)
- The mechanism is consistent with how other register editing methods work in the application
- **Performance Improvement**: Reduces I2C bus traffic by 50% (from 4 writes to 2 writes per voltage change)

**Write/Read Buttons**: Each voltage control has dedicated Read (R) and Write (W) buttons that allow manual hardware operations independent of AutoWrite:
- **Read Button**: Triggers `ReadTwoBytesVoltageCommand` to read LSB+MSB from hardware and update the ComboBox
- **Write Button**: Triggers `WriteTwoBytesVoltageCommand` to force write LSB+MSB to hardware regardless of AutoWrite state

**Technical Reference**:
- Before fix: Each voltage change -> 4 hardware writes (2x AutoWrite + 2x manual WriteRegisterCommand)
- After fix: Each voltage change -> 2 hardware writes (2x AutoWrite only)
- Commit: `3a2e73c` - "fix(G8202P): eliminate duplicate hardware writes in voltage controls"

## Key Differences: GXXXX Multi-Chip Architecture

**GXXXX Multi-Chip Mode** uses a unique hybrid architecture:

| Aspect | Implementation | Rationale |
|--------|----------------|-----------|
| **ViewModel Sharing** | Tab and Window for **same chip** share exact same RegisterViewViewModel instance | Enables real-time bidirectional synchronization between tab and window |
| **Model Independence** | Each chip tab uses `SetIndependentMode()` for its models | Prevents cross-chip contamination (G8202P != G8202L) |
| **Window Reuse** | One window per chip maximum | Prevents duplicate windows, enforces clear UX |
| **Toolbar Management** | ComboBox hidden, reload button shown in multi-chip mode; toolbar restored when window closes | Clear workflow: tabs for chip selection, window for expanded view |

**Comparison with Other Architectures**:

| Architecture | Used In | ViewModel Sharing | Model Sharing | Sync Behavior |
|--------------|---------|-------------------|---------------|---------------|
| **GXXXX Multi-Chip** | GXXXX family multi-chip mode | Same chip shares ViewModel | Independent per chip | Tab <-> Window: Real-time sync; Cross-chip: Isolated |
| **Cached Shared** | Some other scenarios | Separate ViewModels | ChipModelCacheService | Multiple views sync via shared models |
| **Independent** | MXXXX family, single chip | Separate ViewModels | Independent models | No synchronization between views |

**Key Implementation Details** (Updated 2026-02-12):
- Tab ViewModels stored in `_tabRegisterViewModels` dictionary (GxxxxViewModel.cs:33)
- Windows reuse tab ViewModels via `GetOrCreateRegisterViewModel()` (GxxxxViewModel.cs:569-584)
- Each chip calls `SetIndependentMode()` during tab creation (GxxxxViewModel.cs:758)
- `SetGxxxxMultiChipMode(true)` configures UI visibility per tab (GxxxxViewModel.cs:759)
- Cross-chip isolation prevents G8202P changes from affecting G8202L
- Tab switching restores previous tab's original address via `RestorePreviousTabOriginalAddress()` (GxxxxViewModel.cs:979)
- Bidirectional I2C Test View sync via `OnI2cConfigChangedForMultiChip()` (GxxxxViewModel.cs:1036)

## Data Structures Reference

### MultiChipTabItem (GxxxxViewModel.cs:1062-1067)

```csharp
public class MultiChipTabItem
{
    public string ChipName { get; set; }              // e.g., "G8202P"
    public ChipData? ChipData { get; set; }           // Chip info from JSON
    public ISpecificChipViewModel ViewModel { get; set; }  // Chip-specific VM
}
```

### Key Dictionaries in GxxxxViewModel

| Dictionary | Type | Purpose | Line |
|-----------|------|---------|------|
| `_tabRegisterViewModels` | `Dictionary<string, RegisterViewViewModel>` | Store each tab's independent RegisterView VM | 33 |
| `_openRegisterWindows` | `Dictionary<string, Window>` | Track open register windows per chip | 27 |
| `_windowClosedHandlers` | `Dictionary<string, EventHandler>` | Event handlers for window cleanup | 30 |

### Key Fields in RegisterViewViewModel

| Field | Type | Purpose | Line |
|-------|------|---------|------|
| `_isIndependentMode` | `bool` | Disable global I2C sync | 60 |
| `_disableGlobalSync` | `bool` | Skip global chip sync | 58 |
| `_i2cAddressOverride7Bit` | `byte?` | 7-bit address override from appsettings | 64 |
| `_originalI2cDeviceAddress` | `byte?` | Configured I2C address (8-bit), for tab switch restoration | 65 |
| `_isGxxxxMultiChipMode` | `bool` | UI flag for multi-chip mode | 89 |
| `ChipSelectionToolbarVisibility` | `Visibility` | Hide/show entire toolbar | 85 |
| `ChipComboBoxVisibility` | `Visibility` | Hide in multi-chip tabs | 93 |
| `ReloadButtonVisibility` | `Visibility` | Show in multi-chip tabs | 97 |
| `I2cAddressDisplay` | `string` | Editable hex I2C address on toolbar (two-way with `I2cDeviceAddress`) | 332 |

### Key Methods in RegisterViewViewModel for Multi-Chip

| Method | Line | Purpose |
|--------|------|---------|
| `SetIndependentMode()` | 482 | Enable independent mode (disable global sync) |
| `SetI2cAddressOverride()` | 494 | Set 7-bit address override from appsettings |
| `SetGxxxxMultiChipMode()` | 520 | Configure UI visibility for multi-chip mode |
| `HideChipSelectionToolbar()` | 503 | Hide toolbar when window opens |
| `ShowChipSelectionToolbar()` | 511 | Restore toolbar when window closes |
| `SyncI2cAddressToConfigServiceAsync()` | 1243 | Force sync current tab address to I2C Test View |
| `UpdateI2cDeviceAddressFromExternal()` | 1268 | Apply I2C Test View override to active tab |
| `RestoreOriginalI2cAddress()` | 1283 | Restore configured address on tab switch |
| `ParseI2cAddress()` | 1713 | Convert 7-bit to 8-bit I2C address |
| `SelectChipByNameWithPreloadedChipsAsync()` | 1403 | Load chip from preloaded list (avoids re-loading JSON) |
| `UpdateChipCrc()` | 1865 | Recalculate CRC for current chip's registers |
