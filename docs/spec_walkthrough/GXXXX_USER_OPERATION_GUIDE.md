# GXXXX Multi-Chip Operation Guide

**Version**: 2.0
**Last Updated**: 2026-02-02
**Target Audience**: Test Engineers, Operators, Users
**Related Documentation**: For implementation details, see [GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md](GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md)

---

## 📑 Table of Contents

1. [Quick Start](#quick-start)
2. [Multi-Chip Configuration](#multi-chip-configuration)
3. [Multi-Chip Mode Operation](#multi-chip-mode-operation)
4. [Register Window Features](#register-window-features)
5. [Tab Switching Behavior](#tab-switching-behavior)
6. [Chip-Specific Features](#chip-specific-features)
7. [Troubleshooting](#troubleshooting)

---

## Quick Start

### What is Multi-Chip Mode?

GXXXX multi-chip mode allows you to:
- View and control multiple GXXXX chips simultaneously
- Each chip has its own dedicated tab with independent register sets
- Open separate register windows for expanded views
- Automatic synchronization between tab and window views

### Supported Chips

All GXXXX family chips support multi-chip mode:
- G8200
- G8202L
- G8202P
- Any other chips defined in `chips/GXXXX.json`

---

## Multi-Chip Configuration

### Configuration File Location

Edit `appsettings.json` in the application root directory:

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

#### Example 1: Multi-Chip Mode (Default)

```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P", "G8202L"]
  }
}
```

**Result**: Two tabs with G8202P and G8202L, each with independent register sets.

#### Example 2: Single Chip Mode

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

**Result**: Single chip view for G8202P only.

#### Example 3: Three Chip Configuration

```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P", "G8202L", "G8200"]
  }
}
```

**Result**: Three tabs, each with its own register set and controls.

### Important Notes

- **Chip Definition File**: All GXXXX chips are defined in `chips/GXXXX.json`
- **Exact Name Match**: Chip names are case-sensitive and must exactly match the `"name"` field in the chip definition
- **Application Restart**: Changes to `appsettings.json` require application restart to take effect
- **Family Requirement**: Multi-chip mode only works when `chipFamily` is set to `"GXXXX"`
- **Available Chips**: To see all available GXXXX chips, open `chips/GXXXX.json` and look for `"name"` fields under `devices[].chips[]`

---

## Multi-Chip Mode Operation

### How Multi-Chip Mode Works

**These rules apply to ALL GXXXX family chips** (G8200, G8202L, G8202P, and any other chips defined in `chips/GXXXX.json`)

- Each chip has its own register set
- Each chip has two synchronized register views:
  1. Register view embedded in the chip tab
  2. Optional register window opened via "Open Register" button

![Gxxxx Open Register Button](assets/gxxxx_open_register_button.png)
![Registerview On Chip Tabcontrol](assets/registerview_on_chip_tabcontrol.png)

### Key Operating Principles

1. **Independent Register Sets**: Each chip maintains its own register values
2. **Synchronized Views**: Tab and window for the same chip show identical data in real-time
3. **Cross-Chip Isolation**: Different chips (e.g., G8202P vs G8202L) don't interfere with each other
4. **Automatic Sync**: Changes in one view instantly appear in the other view (zero latency)

---

## Register Window Features

### Opening a Register Window

1. Click on the desired chip tab (e.g., G8202P)
2. Click the "Open Register" button in the left navigation panel
3. A register window titled "Register View - {ChipName}" will open

### Register Window UI Behavior

When opening a register view window in multi-chip mode:

**Simplified UI** (compared to standalone register view):
- The chip selection combobox is **hidden**
- The reload button ("重新載入") is **hidden**
- Chip context is determined by the active tab when window is opened
- Users cannot switch chips within the register window

**Rationale**:
- Prevents confusion: the chip is already selected by tab context
- Consistent with in-tab register view behavior
- Proper workflow: use tabs for chip selection, use window for expanded view

### Window Reuse Rules

#### Rule 1: Window Reuse and Activation

**Behavior**: If a register view window is already open for a chip, clicking "Open Register" again activates the existing window instead of creating a duplicate.

**Example**:
1. Open G8202P register window
2. Minimize the window
3. Click "Open Register" again → Window restores and comes to front

#### Rule 2: One Window Per Chip

**Behavior**: Each chip can have **at most ONE** register window open at any time.

**Example**:
- Chip A (G8202P) → Maximum 1 window
- Chip B (G8202L) → Maximum 1 window
- You can have both windows open simultaneously (one per chip)
- Attempting to open a second window for the same chip activates the existing one

#### Rule 3: Real-Time Synchronization

**Behavior**: Tab and window for the same chip display **identical data** with **zero latency**.

**How it works**:
- Both views share the exact same data model
- Changes in either view immediately appear in the other
- No manual refresh needed
- No network delay or polling

**Synchronization Examples**:

| Action | Tab View Result | Window View Result |
|--------|----------------|-------------------|
| Change register value in tab | Value updates immediately | Same value appears instantly |
| Change register value in window | Same value appears instantly | Value updates immediately |
| Read register from hardware in tab | Both views update | Both views update |
| Write register to hardware in window | Both views reflect the write | Both views reflect the write |

### Toolbar Lifecycle

**When window opens**:
- Toolbar is hidden in both tab and window views
- Simplifies UI by removing redundant controls

**When window closes**:
- Toolbar reappears in tab view
- Tab view remains fully functional

---

## Tab Switching Behavior

### What Happens When You Switch Tabs

When you click on a different chip tab, the following occurs automatically:

1. **Active RegisterView Switch**: Application switches to the selected chip's register view instance
2. **I2C Address Synchronization**:
   - The I2C device address of the newly selected chip is automatically synchronized to the shared I2C configuration service
   - This ensures that the I2C Test View always uses the correct address for the currently selected chip
   - Synchronization only occurs if the current protocol is I2C
3. **CRC Update**: The CRC value for the selected chip's register set is recalculated and displayed
4. **Logging**: A log entry indicates the tab switch and I2C address of the selected chip

**Example Log Output**:
```
[MultiChipView] Switched to tab: G8202P (I2C Address: 0x58)
[MultiChipView] Active RegisterView CRC: 0x1234 (File: 0x1234)
```

### Important Characteristics

- **Instant Switching**: Tab switching does NOT reload chip data or create new instances
- **No Performance Overhead**: Previously loaded register data is retained
- **State Preservation**: Each tab maintains its register values throughout the application lifecycle
- **I2C Test Synchronization**: The I2C Test View automatically uses the correct I2C address for hardware communication

---

## Chip-Specific Features

### G8202P Specific Controls

The G8202P chip includes a special **Controls** tab with high-level UI controls for common operations.

![G8202P Controls Tab](assets/G8202P_Controls_tab.png)

#### Voltage Controls (VPOS1-3, VNEG1-3)

**Description**: Control six voltage output channels via dropdown menus.

**Voltage Channels**:

| Channel | Range | Default Value | Description |
|---------|-------|---------------|-------------|
| VPOS1 | 0V ~ +12V | +5.0V | Positive voltage output 1 |
| VPOS2 | 0V ~ +12V | +3.3V | Positive voltage output 2 |
| VPOS3 | 0V ~ +12V | +1.8V | Positive voltage output 3 |
| VNEG1 | -12V ~ 0V | -5.0V | Negative voltage output 1 |
| VNEG2 | -12V ~ 0V | -3.3V | Negative voltage output 2 |
| VNEG3 | -12V ~ 0V | -1.8V | Negative voltage output 3 |

**AutoWrite Mechanism** (Updated 2026-02-02):
- When I2C protocol is connected, voltage adjustments **automatically** trigger hardware writes
- No need to manually click "Apply" button
- System automatically writes both LSB and MSB register values to hardware
- **Performance Optimization**: Each adjustment performs only 2 writes (reduced from 4 writes in previous versions), cutting I2C bus traffic by 50%

**Manual Control Buttons**:
- **Read (R)**: Read current voltage values from hardware and update the ComboBox
- **Write (W)**: Force write LSB+MSB to hardware regardless of AutoWrite state

#### Fault Flags (BackDoor/Engineering Mode Only)

**Description**: Read-only indicators showing fault conditions.

**Behavior**:
- Checked (☑) = Fault detected (overcurrent, overvoltage, etc.)
- Unchecked (☐) = No fault

#### Bypass Flags (BackDoor/Engineering Mode Only)

**Description**: Enable/disable individual output channels.

**Behavior**:
- Checked (☑) = Channel bypassed (disabled)
- Unchecked (☐) = Channel active

#### PG Selection (BackDoor/Engineering Mode Only)

**Description**: Power Good signal selection dropdown.

**Default Value**: Auto

#### Controls Tab Synchronization

**Important**: The Controls tab objects are bound to field objects or combinations of field objects in the G8202P register set.

**What this means**:
- Any change on the Controls tab is reflected in the register view tab
- Any change in the register view tab is reflected in the Controls tab
- If a register window is open, it also shows the changes in real-time
- All three views (Controls tab, Register tab, Register window) stay synchronized

### Other GXXXX Chips

**Note**: Other GXXXX chips (G8200, G8202L, etc.) may not have specialized Controls tabs, but they all follow the same register view synchronization mechanism and multi-chip operation rules.

---

## Troubleshooting

### Configuration Issues

**Problem**: Multi-chip mode doesn't activate after editing `appsettings.json`

**Solutions**:
1. Check that `"enabled": true` (not `"enabled": "true"` - should be boolean, not string)
2. Verify chip names exactly match those in `chips/GXXXX.json` (case-sensitive)
3. Ensure `"chipFamily": "GXXXX"` is set correctly
4. Restart the application completely

---

**Problem**: Chip tab shows "Chip not found" or doesn't load

**Solutions**:
1. Open `chips/GXXXX.json` and verify the chip name exists
2. Check spelling and capitalization (e.g., "G8202P" not "g8202p")
3. Ensure the chip definition has all required fields (`name`, `hardwareVersion`, `peripherals`, etc.)

---

### Register Window Issues

**Problem**: Multiple register windows open for the same chip

**Solution**: This shouldn't happen if the application is working correctly. If it does:
1. Close all register windows
2. Restart the application
3. If problem persists, check the logs for errors related to window tracking

---

**Problem**: Register window shows different values than tab

**Solution**: This indicates a synchronization failure. Try:
1. Close the register window
2. Re-open it using the "Open Register" button
3. If problem persists, this is a bug - check the logs and report to developers

---

**Problem**: Cannot close register window

**Solution**:
1. Use Alt+F4 to force close
2. Click the X button repeatedly
3. If still stuck, restart the application

---

### Tab Switching Issues

**Problem**: Tab switch doesn't update I2C address in I2C Test View

**Solutions**:
1. Check that I2C protocol is currently selected (synchronization only works with I2C)
2. Verify that the chip definition includes an I2C address field
3. Check logs for "Switched to tab" messages to confirm switching is detected

---

**Problem**: CRC values don't update after tab switch

**Solutions**:
1. This is unusual - check if registers are actually loading
2. Look for error messages in the console log
3. Try manually refreshing (if reload button is visible)

---

### Synchronization Issues

**Problem**: Changes in tab don't appear in window (or vice versa)

**Solution**: This should NEVER happen with the current architecture. If it does:
1. Close the register window and re-open
2. If problem persists, this is a critical bug
3. Check logs for exceptions related to property change notifications
4. Report to developers with reproduction steps

---

**Problem**: Voltage controls don't write to hardware

**Solutions**:
1. Check that I2C protocol is connected (AutoWrite requires active connection)
2. Verify I2C device address is correct for the chip
3. Try using the manual "Write (W)" button
4. Check console logs for I2C communication errors

---

### General Tips

1. **Check Logs First**: The console window (View → Console) shows detailed logs of all operations
2. **Restart When in Doubt**: Many configuration changes require application restart
3. **One Change at a Time**: When troubleshooting, change only one setting at a time
4. **Verify Hardware Connection**: Many issues are actually hardware connection problems, not software bugs

---

## Technical Architecture (Simplified)

### How Synchronization Works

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
│  │  - CurrentFilePath: "chips/GXXXX.json"           │          │
│  │  - SelectedChipName: "G8202P"                    │          │
│  │  - IsIndependentMode: true (per chip)            │          │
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

### Key Takeaways for Users

1. **One Data Model Per Chip**: Each chip tab has its own independent data
2. **Shared View Model**: Tab and window for the same chip share the same data model
3. **Instant Sync**: Changes appear immediately because they're looking at the same data
4. **No Polling**: System doesn't check for updates - changes trigger automatic notifications

---

## Version History

### Version 2.0 (2026-02-02)
- Split from comprehensive implementation guide into user-focused document
- Added voltage control AutoWrite mechanism details (50% I2C traffic reduction)
- Enhanced register window synchronization explanation
- Added comprehensive troubleshooting section
- Updated for latest architecture (commit a48e6a5)

### Version 1.0 (2026-01-25)
- Initial combined documentation (now split into separate guides)

---

**Document Maintenance**: This guide focuses on user operation. For implementation details, architecture patterns, and code examples, see [GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md](GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md).

**Last Updated**: 2026-02-02
**Maintainer**: Development Team
