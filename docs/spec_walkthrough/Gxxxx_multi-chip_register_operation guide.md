# GXXXX Multi-chip Register Operation Guide

## Description

This document describes how to operate multiple chips register view in GXXXX application.

## Configuration

### Enabling Multi-Chip Mode

Multi-chip mode is configured in `appsettings.json`. The application reads this configuration on startup to determine which chips to display and how to organize them.

**Current Configuration Example** (from appsettings.json):

```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": [
      "G8202P",
      "G8202L"
    ]
  }
}
```

### Configuration Fields

| Field | Type | Description | Example Values |
|-------|------|-------------|----------------|
| `chipFamily` | string | Must be set to `"GXXXX"` to enable GXXXX family features | `"GXXXX"`, `"MXXXX"` |
| `multiChipView.enabled` | boolean | Enables/disables multi-chip tab layout | `true`, `false` |
| `multiChipView.chipNames` | string[] | Array of chip names to display as separate tabs | `["G8202P", "G8202L"]` |

### Configuration Examples

**Example 1: Multi-Chip Mode (Default)**
```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P", "G8202L"]
  }
}
```
Result: Two tabs with G8202P and G8202L, each with independent register sets.

**Example 2: Single Chip Mode**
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

**Example 3: Three Chip Configuration**
```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P", "G8202L", "G8202M"]
  }
}
```
Result: Three tabs, each with its own register set and controls.

### Important Notes

- **Chip Definition File**: All GXXXX chips are defined in a single file `chips/GXXXX.json`. Each chip name in `chipNames` array must match a chip definition within this file (e.g., G8202P, G8202L, G8200, etc.)
- **Exact Name Match**: Chip names are case-sensitive and must exactly match the `"name"` field in the chip definition within `GXXXX.json`
- **Application Restart**: Changes to `appsettings.json` require application restart to take effect
- **Family Requirement**: Multi-chip mode only works when `chipFamily` is set to `"GXXXX"`
- **Available Chips**: To see all available GXXXX chips, open `chips/GXXXX.json` and look for `"name"` fields under `devices[].chips[]`

### I2C Address Handling in Multi-Chip Mode

Each chip in multi-chip mode maintains its own independent I2C address as defined in `GXXXX.json`:

**Address Configuration Example**:
```json
{
  "name": "G8202P",
  "address": "0x48",
  "is8BitAddress": false,
  "protocol": "I2C"
}
```

**Key Features** (Fixed in 2026-02-04):
- **7-bit to 8-bit Conversion**: Chip definitions use 7-bit I2C addresses (e.g., 0x48), which are automatically converted to 8-bit format (e.g., 0x90) for hardware communication
- **Independent Address Isolation**: Each chip tab maintains its own I2C address, preventing interference from shared configuration
- **Optimized JSON Loading**: `GXXXX.json` is loaded once and shared across all chip tabs (83% reduction in file reads)
- **Protocol Switch Messages**: Logs correctly display chip-specific addresses:
  - G8202P: `已切換至 I2C (0x90 [8-bit]) 協議`
  - G8202L: `已切換至 I2C (0xE6 [8-bit]) 協議`

**Address Examples**:
| Chip | 7-bit Address (JSON) | 8-bit Address (Hardware) | Display in Log |
|------|---------------------|-------------------------|----------------|
| G8202P | 0x48 | 0x90 | I2C (0x90 [8-bit]) |
| G8202L | 0x73 | 0xE6 | I2C (0xE6 [8-bit]) |
| G8200 | 0x50 | 0xA0 | I2C (0xA0 [8-bit]) |

**Technical Implementation**:
- `ParseI2cAddress()` converts 7-bit to 8-bit format (RegisterViewViewModel.cs:~1579)
- Address conversion occurs before hardware service creation (RegisterViewViewModel.cs:~1510)
- Independent mode prevents shared config from overwriting chip-specific addresses (RegisterViewViewModel.cs:~635)
- Each chip tab uses its own `RegisterViewViewModel` instance with `_disableGlobalSync = true`

**I2C Test View Synchronization** (Added 2026-02-04):
- When switching between chip tabs, the active tab's I2C address is automatically synchronized to I2C Test View
- This allows I2C Test View to always show and use the address of the currently active chip
- Synchronization occurs via `I2cConfigService` shared configuration service
- Log message: `[MultiChipView] Syncing active tab to I2C Test View (Protocol: I2C (0xXX [8-bit]))`
- Implementation:
  - `GxxxxViewModel.UpdateActiveRegisterView()` calls `SyncI2cAddressToConfigServiceAsync()` on tab switch
  - `RegisterViewViewModel.SyncI2cAddressToConfigServiceAsync()` updates config service (RegisterViewViewModel.cs:~1230)
  - `I2cTestViewModel` receives update via `I2cConfigService.I2cConfigChanged` event
- Only applies when the active chip tab protocol is I2C

## GXXXX Multi-chip Register Operation

**These rules apply to ALL GXXXX family chips** (G8200, G8202L, G8202P, and any other chips defined in `chips/GXXXX.json`)

- For multiple chips view control, each chip has its own register set.
- Each chip has two synchronized register views: one is on the chip tab, the other one can be opened as register view window using "open register" button on GXXXX view left navigation panel

![Gxxxx Open Register Button](assets/gxxxx_open_register_button.png)
![Registerview On Chip Tabcontrol](assets/registerview_on_chip_tabcontrol.png)

- These two register views are synchronized, any change on one view will be reflected on the other view.
- **All GXXXX chips follow the same multi-chip operation rules**: independent register sets, synchronized views, and shared model architecture.

### Register Window UI Behavior

When opening a register view window via the "Open Register" button in multi-chip mode:

**UI Simplification Rules**:
- The chip selection combobox (showing chip name) is **hidden**
- The reload button ("重新載入") is **hidden**
- The chip context is already determined by the active tab when the window is opened
- Users cannot switch chips within the register window - they must use the tab interface

**Rationale**:
- Prevents confusion: the chip is already selected by tab context
- Consistent with in-tab register view behavior
- Encourages proper workflow: tab switching for chip selection, window for expanded view

**Implementation Details**:

1. **ViewModel Reuse for Synchronization** (ViewModels/Families/GxxxxViewModel.cs:527-547):
   - The `OpenRegister()` command **reuses the exact same RegisterViewViewModel instance** from the chip tab
   - Tab and window share the same ViewModel instance, ensuring real-time bidirectional synchronization
   - Tab RegisterViewViewModel instances are stored in `_tabRegisterViewModels` dictionary during tab creation

2. **Toolbar Visibility Management**:
   - `HideChipSelectionToolbar()` is called before showing the window (hides toolbar in both tab and window views)
   - `ShowChipSelectionToolbar()` is called when window closes (restores toolbar in tab view)
   - This ensures the tab view remains usable after closing the popup window

3. **Window Reuse Logic** (ViewModels/Families/GxxxxViewModel.cs:502-526):
   - Only **one window per chip** is allowed at any time
   - Clicking "Open Register" when window already exists activates the existing window
   - Windows are tracked in `_openRegisterWindows` dictionary by chip name

**Visual Reference**: The hidden controls include the "Chip:" label, chip selection ComboBox, and "重新載入" (reload) button that normally appear in the top toolbar of the register view.

### Register Window Synchronization Rules

The following three rules govern the synchronization behavior between chip tabs and register windows:

#### Rule 1: Window Reuse and Activation

**Requirement**: If a register view window is already opened for a chip, clicking "Open Register" again should activate the existing window instead of creating a duplicate.

**Implementation**:
- Windows are tracked in `_openRegisterWindows` dictionary (key: chip name, value: Window instance)
- When `OpenRegister()` is called, it first checks if a window already exists for the chip
- If window exists and is visible, it activates the existing window using `Activate()`, `Focus()`, and temporary `Topmost` flag
- If window exists but is closed, it removes the stale reference and creates a new window
- This ensures only one window per chip at any time

**Code Location**: `ViewModels/Families/GxxxViewModel.cs:502-526`

#### Rule 2: One Window Per Chip

**Requirement**: Different chips open different register view windows. There should be only ONE window per chip at any time.

**Implementation**:
- Dictionary-based tracking ensures only one window entry per chip name
- When a window is closed, the `Closed` event handler removes it from the tracking dictionary
- Event handlers are also tracked separately in `_windowClosedHandlers` for proper cleanup
- Prevents duplicate windows and memory leaks

**Guarantees**:
- Chip A (e.g., G8202P) → One window instance maximum
- Chip B (e.g., G8202L) → One window instance maximum
- Attempting to open a second window for the same chip activates the existing one

**Code Location**: `ViewModels/Families/GxxxxViewModel.cs:25, 553-566`

#### Rule 3: Shared RegisterViewViewModel Instance

**Requirement**: Tab and window for the same chip share the exact same `RegisterViewViewModel` instance, enabling real-time bidirectional synchronization.

**Implementation** (Updated 2026-02-02, commit a48e6a5):
- During multi-chip tab creation, each tab's `RegisterViewViewModel` is stored in `_tabRegisterViewModels` dictionary
- When opening a register window, `OpenRegister()` retrieves the tab's ViewModel instance from the dictionary
- The window reuses this **exact same instance** instead of creating a new one
- Changes to observable properties in either view immediately propagate to the other via WPF's `INotifyPropertyChanged`

**Synchronization Behavior**:
- User changes register value in tab → Window updates instantly (real-time)
- User changes register value in window → Tab updates instantly (real-time)
- Both views observe the same observable properties on the shared ViewModel instance
- Cross-chip isolation maintained: G8202P and G8202L have independent ViewModel instances (SetIndependentMode)
- **Performance**: Zero-latency synchronization through direct property observation (no polling or message passing)

**Toolbar Lifecycle**:
- When window opens: `HideChipSelectionToolbar()` is called (hides toolbar in both tab and window)
- When window closes: `ShowChipSelectionToolbar()` is called (restores toolbar in tab view)
- This ensures the tab view remains fully functional after the window is closed

**Code Locations**:
- Tab ViewModel storage: `ViewModels/Families/GxxxxViewModel.cs:609`
- Window ViewModel reuse: `ViewModels/Families/GxxxxViewModel.cs:530-547`
- Toolbar lifecycle: `ViewModels/Families/GxxxxViewModel.cs:545, 555-561`

**Architecture Benefits**:
- ✅ **Zero Overhead**: No message passing, no event marshalling
- ✅ **Guaranteed Consistency**: Single source of truth (one ViewModel instance)
- ✅ **Memory Efficient**: No duplicate data structures
- ✅ **Developer Friendly**: Standard WPF data binding, no custom sync logic

**Important Note**: Each chip family (e.g., different chip models within GXXXX) maintains independent RegisterModel instances through `SetIndependentMode()` to prevent cross-chip register value contamination.

**Technical Reference**:
- Commit: `a48e6a5` - "feat: implement GXXXX register window-tab synchronization via shared ViewModel"

### Tab Switching Behavior

When switching between chip tabs in multi-chip mode, the following automatic behaviors occur:

**Automatic Updates on Tab Switch:**
1. **Active RegisterView Switch**: The application switches to the selected chip's `RegisterViewViewModel` instance
2. **I2C Address Synchronization**: The I2C device address of the newly selected chip is automatically synchronized to the shared `I2cConfigService`
   - This ensures that the I2C Test View always uses the correct address for the currently selected chip
   - The synchronization only occurs if the current protocol is I2C
3. **CRC Update**: The CRC value for the selected chip's register set is recalculated and displayed
4. **Logging**: A log entry is created indicating the tab switch and the I2C address of the selected chip

**Example Log Output:**
```
[MultiChipView] Switched to tab: G8202P (I2C Address: 0x58)
[MultiChipView] Active RegisterView CRC: 0x1234 (File: 0x1234)
```

**Technical Implementation:**
- The tab switching logic is handled in `GxxxxViewModel.OnSelectedTabIndexChanged()` (ViewModels/Families/GxxxxViewModel.cs:802-840)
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

**Note**: Other GXXXX chips (G8200, G8202L, etc.) may not have this specialized Controls tab, but they all follow the same register view synchronization mechanism and multi-chip operation rules.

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
  - **Automatic field synchronization**: Updates all fields when register value changes (bidirectional register ↔ field sync)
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

**Direction 1: Tab → Window**
1. User modifies register value in the tab view
2. The shared `RegisterViewViewModel` updates the underlying `RegisterModel` instance
3. `RegisterModel` fires `PropertyChanged` event
4. The shared ViewModel's observable properties update
5. Window's UI automatically updates via WPF data binding (same ViewModel instance)

**Direction 2: Window → Tab**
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
- `GxxxxViewModel._tabRegisterViewModels`: Dictionary storing RegisterViewViewModel instances by chip name (enables ViewModel reuse)
- `RegisterViewViewModel.SetIndependentMode()`: Called for GXXXX tabs to create independent models per chip (prevents cross-chip contamination)
- `RegisterViewViewModel.HideChipSelectionToolbar()`: Hides toolbar when window opens
- `RegisterViewViewModel.ShowChipSelectionToolbar()`: Restores toolbar when window closes
- `GxxxxViewModel._openRegisterWindows`: Dictionary tracking open windows per chip (enforces one window per chip rule)

## Architecture Diagram

```
┌─────────────────────────────────────────────────────────────────┐
│                        GXXXX Multi-Chip View                     │
├─────────────────────────────────────────────────────────────────┤
│                                                                  │
│  Chip Tab (G8202P)              "Open Register" Button          │
│  ┌─────────────────┐            ┌──────────────────┐           │
│  │ Register View   │            │ Register Window  │           │
│  │ (in TabItem)    │◄───────────┤ (Separate Window)│           │
│  └────────┬────────┘   Shared   └────────┬─────────┘           │
│           │            ViewModel          │                     │
│           │            Instance            │                     │
│           ↓                                ↓                     │
│  ┌──────────────────────────────────────────────────┐          │
│  │  RegisterViewViewModel (Single Shared Instance)  │          │
│  │  - _currentFilePath: "chips/G8202P.json"         │          │
│  │  - _isIndependentMode: true (per chip)           │          │
│  │  - RegisterItems: List<RegisterItemViewModel>    │          │
│  │  - Observable Properties & Collections           │          │
│  └─────────────────────┬────────────────────────────┘          │
│                        │                                         │
│                        │  Contains                               │
│                        ↓                                         │
│           ╔═══════════════════════════════╗                     │
│           ║  Independent RegisterModels   ║                     │
│           ║  (Created via SetIndependent) ║                     │
│           ║  - Address: 0x00              ║                     │
│           ║  - Value: 0x5A (Observable)   ║                     │
│           ║  - Peripherals: [...]         ║                     │
│           ╚═══════════════════════════════╝                     │
│                                                                  │
│  Storage: _tabRegisterViewModels["G8202P"] → ViewModel instance │
│                                                                  │
│  ┌────────────────────────────────────────────────┐            │
│  │  Different Chip Tab (G8202L)                   │            │
│  │  Has its OWN RegisterViewViewModel instance    │            │
│  │  (prevents cross-chip contamination)           │            │
│  └────────────────────────────────────────────────┘            │
│                                                                  │
└─────────────────────────────────────────────────────────────────┘

Legend:
- Tab and Window for SAME chip share the EXACT SAME ViewModel instance
- Both views bind to the same observable properties
- Changes propagate instantly via WPF INotifyPropertyChanged
- Different chips have completely independent ViewModel instances
```

## G8202P Controls Tab Special Case

For the G8202P Controls tab, the binding is even more sophisticated:

- **Voltage Controls** (VPOS1-3, VNEG1-3): Bound to combined 10-bit values from LSB+MSB register pairs
- **Fault Flags**: Bound directly to `FieldModel` objects from registers 0x2A, 0x2B
- **Bypass Flags**: Bound to `FieldModel` objects from registers 0x24, 0x25
- **PG Selection**: Bound to register 0xE0 value

These controls are synchronized with both the register view tab AND any open register windows because they share the same `RegisterViewViewModel` instance which contains the same underlying `RegisterModel` instances.

### G8202P Voltage Controls Hardware Write Behavior

**Important**: The voltage controls (VPOS/VNEG ComboBoxes) rely on **AutoWrite** for hardware synchronization:

1. **User Changes ComboBox Value** → The `OnVposXValueChanged` or `OnVnegXValueChanged` handler is triggered
2. **Register Values Updated** → Both LSB and MSB register values are updated programmatically
3. **ValueChangedByUser Event** → The register value change triggers the `ValueChangedByUser` event
4. **AutoWrite Mechanism** → If AutoWrite is enabled (automatically enabled for I2C protocol), the system writes the new values to hardware
5. **AutoVerify (Optional)** → If AutoVerify is enabled, the system reads back the values to verify the write operation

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
- Before fix: Each voltage change → 4 hardware writes (2x AutoWrite + 2x manual WriteRegisterCommand)
- After fix: Each voltage change → 2 hardware writes (2x AutoWrite only)
- Commit: `3a2e73c` - "fix(G8202P): eliminate duplicate hardware writes in voltage controls"

## Key Differences: GXXXX Multi-Chip Architecture

**GXXXX Multi-Chip Mode** uses a unique hybrid architecture:

| Aspect | Implementation | Rationale |
|--------|----------------|-----------|
| **ViewModel Sharing** | Tab and Window for **same chip** share exact same RegisterViewViewModel instance | Enables real-time bidirectional synchronization between tab and window |
| **Model Independence** | Each chip tab uses `SetIndependentMode()` for its models | Prevents cross-chip contamination (G8202P ≠ G8202L) |
| **Window Reuse** | One window per chip maximum | Prevents duplicate windows, enforces clear UX |
| **Toolbar Management** | Hidden in window, shown in tab after window closes | Clear workflow: tabs for chip selection, window for expanded view |

**Comparison with Other Architectures**:

| Architecture | Used In | ViewModel Sharing | Model Sharing | Sync Behavior |
|--------------|---------|-------------------|---------------|---------------|
| **GXXXX Multi-Chip** | GXXXX family multi-chip mode | ✅ Same chip shares ViewModel | ❌ Independent per chip | Tab ↔ Window: Real-time sync<br>Cross-chip: Isolated |
| **Cached Shared** | Some other scenarios | ❌ Separate ViewModels | ✅ ChipModelCacheService | Multiple views sync via shared models |
| **Independent** | MXXXX family, single chip | ❌ Separate ViewModels | ❌ Independent models | No synchronization between views |

**Key Implementation Details**:
- Tab ViewModels stored in `_tabRegisterViewModels` dictionary (GxxxxViewModel.cs:30)
- Windows reuse tab ViewModels (GxxxxViewModel.cs:530-547)
- Each chip calls `SetIndependentMode()` during tab creation (GxxxxViewModel.cs:602)
- Cross-chip isolation prevents G8202P changes from affecting G8202L
