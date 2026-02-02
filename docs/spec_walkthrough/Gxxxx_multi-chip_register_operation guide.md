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

## GXXXX Multi-chip Register Operation

**These rules apply to ALL GXXXX family chips** (G8200, G8202L, G8202P, and any other chips defined in `chips/GXXXX.json`)

- For multiple chips view control, each chip has its own register set.
- Each chip has two synchronized register views: one is on the chip tab, the other one can be opened as register view window using "open register" button on GXXXX view left navigation panel

![Gxxxx Open Register Button](assets/gxxxx_open_register_button.png)
![Registerview On Chip Tabcontrol](assets/registerview_on_chip_tabcontrol.png)

- These two register views are synchronized, any change on one view will be reflected on the other view.
- **All GXXXX chips follow the same multi-chip operation rules**: independent register sets, synchronized views, and shared model architecture.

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
- When you switch to a different chip tab, any open register windows for that chip will also be synchronized
- Changes made in the register window will immediately reflect in the chip tab view and vice versa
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

The synchronization mechanism uses a **3-layer architecture**:

**Layer 1: View Layer** (Separate per view)
- Each view (tab and window) has its own `RegisterViewViewModel` instance
- Each view has its own `RegisterItemViewModel` instances for UI binding

**Layer 2: Model Layer** (Shared via cache)
- `ChipModelCacheService` maintains a cache of `RegisterModel` and `PeripheralModel` instances
- When a chip is loaded, the cache returns **the same model instances** to all views
- These shared models implement `INotifyPropertyChanged`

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

**Why Sharing These Models Enables Bidirectional Synchronization:**
1. View A's `RegisterItemViewModel` wraps `RegisterModel` instance #123
2. View B's `RegisterItemViewModel` wraps the **same** `RegisterModel` instance #123
3. When **either view** changes `RegisterModel.Value`, it fires `PropertyChanged`
4. **All other views** (subscribed to the same model) receive the event
5. All subscribed views' UI update automatically via WPF data binding
6. This creates a **many-to-many bidirectional synchronization** - any view can be the source, all other views are automatically updated

**Layer 3: Synchronization Flow** (Bidirectional)

The synchronization works in BOTH directions - changes from either view propagate to the other:

**Direction 1: View A → View B**
1. User modifies register value in View A
2. View A's ViewModel updates the shared `RegisterModel` instance
3. `RegisterModel` fires `PropertyChanged` event
4. View B's ViewModel (observing the same `RegisterModel`) receives the event
5. View B's UI automatically updates via data binding

**Direction 2: View B → View A**
1. User modifies register value in View B
2. View B's ViewModel updates the shared `RegisterModel` instance
3. `RegisterModel` fires `PropertyChanged` event
4. View A's ViewModel (observing the same `RegisterModel`) receives the event
5. View A's UI automatically updates via data binding

**Key Characteristic**: Because both views observe the **same RegisterModel instance**, any change from any view immediately propagates to all other views through WPF's `INotifyPropertyChanged` mechanism.

**Preventing Duplicate Operations**: The system includes safeguards to prevent duplicate hardware operations when multiple views are synchronized:
- **Write Lock Mechanism** (`RegisterModel.TryAcquireWriteLock`): Only one view can write to a register at a time, preventing race conditions
- **Primary Subscriber Pattern** (`RegisterModel.IsPrimarySubscriber`): Only the first view logs register operations, avoiding duplicate log entries
- **Source Tracking** (`_currentWriteSource`): Tracks which view initiated the write operation
- **Hardware vs. User Updates** (`SetValueFromHardware` vs. `Value` setter): Distinguishes between hardware reads and user edits to prevent infinite update loops

**Key Components**:
- `ChipModelCacheService`: Manages shared model instances (Services/Data/ChipModelCacheService.cs)
- `RegisterViewViewModel._isIndependentMode`: When `false` (default for GXXXX multi-chip), enables cache-based sharing
- `RegisterViewViewModel.GetOrLoadChipDataAsync()`: Retrieves shared models from cache

## Architecture Diagram

```
┌─────────────────────────────────────────────────────────────────┐
│                        GXXXX Multi-Chip View                     │
├─────────────────────────────────────────────────────────────────┤
│                                                                  │
│  Chip Tab (G8202P)              "Open Register" Button          │
│  ┌─────────────────┐            ┌──────────────────┐           │
│  │ Register View   │            │ Register Window  │           │
│  │ (in TabItem)    │            │ (Separate Window)│           │
│  └────────┬────────┘            └────────┬─────────┘           │
│           │                              │                      │
│           ↓                              ↓                      │
│  ┌─────────────────────────────────────────────────┐           │
│  │     RegisterViewViewModel (Instance A)          │           │
│  │  - _currentFilePath: "chips/G8202P.json"        │           │
│  │  - _isIndependentMode: false                    │           │
│  │  - RegisterItems: List<RegisterItemViewModel>   │           │
│  └─────────────────┬───────────────────────────────┘           │
│                    │                                             │
│                    │  Wraps & Observes                          │
│                    ↓                                             │
│           ╔════════════════════════════════╗                    │
│           ║  ChipModelCacheService         ║                    │
│           ║  _cache["G8202P"] →            ║                    │
│           ║  [SHARED] RegisterModel[]      ║ ← Shared Models    │
│           ║  - Address: 0x00               ║                    │
│           ║  - Value: 0x5A (Observable)    ║                    │
│           ╚════════════════════════════════╝                    │
│                    ↑                                             │
│                    │  Wraps & Observes                          │
│                    │                                             │
│  ┌─────────────────┴───────────────────────────────┐           │
│  │     RegisterViewViewModel (Instance B)          │           │
│  │  - _currentFilePath: "chips/G8202P.json"        │           │
│  │  - _isIndependentMode: false                    │           │
│  │  - RegisterItems: List<RegisterItemViewModel>   │           │
│  └─────────────────────────────────────────────────┘           │
│           ↑                              ↑                      │
│           │                              │                      │
│  ┌────────┴────────┐            ┌────────┴─────────┐           │
│  │ Register View   │            │ Register Window  │           │
│  │ (in TabItem)    │            │ (Separate Window)│           │
│  └─────────────────┘            └──────────────────┘           │
│                                                                  │
└─────────────────────────────────────────────────────────────────┘

Legend:
- Each view has its own ViewModel instances (Layer 1)
- Both ViewModels observe the SAME RegisterModel instances (Layer 2)
- Changes to RegisterModel propagate via INotifyPropertyChanged
```

## G8202P Controls Tab Special Case

For the G8202P Controls tab, the binding is even more sophisticated:

- **Voltage Controls** (VPOS1-3, VNEG1-3): Bound to combined 10-bit values from LSB+MSB register pairs
- **Fault Flags**: Bound directly to `FieldModel` objects from registers 0x2A, 0x2B
- **Bypass Flags**: Bound to `FieldModel` objects from registers 0x24, 0x25
- **PG Selection**: Bound to register 0xE0 value

These controls are synchronized with both the register view tab AND any open register windows because they all share the same underlying `RegisterModel` instances managed by `ChipModelCacheService`.

## Key Differences: Shared vs. Independent Mode

| Mode | When Used | Behavior | Model Instances |
|------|-----------|----------|-----------------|
| **Shared Mode** (default) | GXXXX multi-chip tabs/windows | Changes sync across all views of same chip | One set per chip (cached) |
| **Independent Mode** | Single chip view, MXXXX family | Each view has its own copy | Separate per view |

To use independent mode, call `RegisterViewViewModel.SetIndependentMode(true)` before loading chip data.
