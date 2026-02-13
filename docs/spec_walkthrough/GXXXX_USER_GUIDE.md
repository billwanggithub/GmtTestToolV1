# GXXXX Multi-Chip Complete User Guide

**Version**: 1.0
**Last Updated**: 2026-02-13
**Target Audience**: Test Engineers, Operators, Production Engineers, QC Personnel, R&D Engineers

---

> **Consolidation Note**: This document consolidates the following four original documents into a single comprehensive user guide:
>
> 1. `GXXXX_USER_OPERATION_GUIDE.md` -- Multi-chip operation walkthrough (English)
> 2. `GXXXX_USER_MODE_OPERATIONS.md` -- User Mode features and operations (English)
> 3. `GXXXX_BACKDOOR_MODE_OPERATIONS.md` -- BackDoor Mode operations (English)
> 4. `GXXXX_USER_MANUAL_ZH.md` -- GUI walkthrough with ASCII diagrams (Chinese)
>
> All unique content from each source document has been preserved. Overlapping sections (multi-chip configuration, tab switching, register synchronization, chip features) have been deduplicated and merged.

---

## Table of Contents

- [Part 1: Quick Start](#part-1-quick-start)
- [Part 2: Configuration](#part-2-configuration)
- [Part 3: Interface Layout](#part-3-interface-layout)
- [Part 4: Operating Modes](#part-4-operating-modes)
- [Part 5: Multi-Chip Operations](#part-5-multi-chip-operations)
- [Part 6: Register Operations](#part-6-register-operations)
- [Part 7: Chip-Specific Features](#part-7-chip-specific-features)
- [Part 8: GPIO Control Panel](#part-8-gpio-control-panel)
- [Part 9: Use Cases](#part-9-use-cases)
- [Part 10: Best Practices](#part-10-best-practices)
- [Part 11: Troubleshooting](#part-11-troubleshooting)
- [Part 12: Quick Reference](#part-12-quick-reference)
- [Appendix A: Chinese GUI Walkthrough](#appendix-a-chinese-gui-walkthrough)
- [Version History](#version-history)
- [Related Documentation](#related-documentation)

---

## Part 1: Quick Start

### What is GXXXX Multi-Chip Mode?

GXXXX multi-chip mode allows you to:

- View and control multiple GXXXX chips simultaneously
- Each chip has its own dedicated tab with independent register sets
- Open separate register windows for expanded views
- Automatic synchronization between tab and window views
- Test multiple chip variants without reconfiguration
- Side-by-side comparison of chip states via independent register windows

### Supported Chips

All GXXXX family chips support multi-chip mode:

| Chip | Default I2C Address (7-bit) | Key Features |
|------|-----------------------------|--------------|
| **G8200** | 0x48 | Basic GXXXX chip |
| **G8201** | 0x48 | VGH/VGL high-voltage controls, 8 voltage channels |
| **G8202L** | 0x72 | Pattern generator, EN_PWR GPIO control |
| **G8202P** | 0x48 | Voltage controls (VPOS/VNEG), VDD settings |
| **G8203** | 0x48 | G8201 hardware variant, same register layout |

Any other chips defined in `chips/GXXXX.json` are also supported.

### Operating Modes Overview

The application supports two primary modes for GXXXX chips:

| Aspect | User Mode | BackDoor Mode |
|--------|-----------|---------------|
| **Purpose** | Production use, routine testing | Engineering, debugging, calibration |
| **Status Bar** | "User Mode" / "General" (normal text) | "BackDoor" (blue text) |
| **Register Access** | General-purpose registers only | All registers (general + backdoor) |
| **Entry** | Default on startup | Chip-specific I2C unlock sequence |
| **I2C Test** | Available | Available |
| **GPIO Test** | Available | Available |
| **UART / PWM Tests** | Not available | Not available (requires Engineering Mode) |
| **Multi-Chip View** | Fully functional | Fully functional |
| **Safety Level** | Safe for production | Use with caution |
| **Persistence** | Default | Saved to Windows Registry, restored on restart |

**Note**: For GXXXX chips, BackDoor Mode provides additional **register access** but does NOT add menu items. Advanced menus (UART Tests, PWM Test, Security Tools) require Engineering Mode (`Ctrl+Shift+Alt+F1`).

---

## Part 2: Configuration

### Multi-Chip Configuration

Edit `appsettings.json` in the application root directory (or use the pre-configured `appsettings_gxxxx.json` template with `Debug-GXXXX`/`Release-GXXXX` build configurations):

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

#### Configuration Fields

| Field | Type | Description | Example Values |
|-------|------|-------------|----------------|
| `chipFamily` | string | Must be set to `"GXXXX"` to enable GXXXX family features | `"GXXXX"`, `"MXXXX"` |
| `multiChipView.enabled` | boolean | Enables/disables multi-chip tab layout | `true`, `false` |
| `multiChipView.chipNames` | string[] | Array of chip entries, optionally with I2C address override | `["G8202P:0x48", "G8202L:0x72"]` |

### I2C Address Override Format

Each entry in `chipNames` supports an optional I2C address override using colon notation:

| Format | Example | Description |
|--------|---------|-------------|
| `"ChipName"` | `"G8202P"` | Uses default address from `chips/GXXXX.json` |
| `"ChipName:0xAddress"` | `"G8202P:0x48"` | Overrides 7-bit I2C address to 0x48 |
| `"ChipName:Address"` | `"G8202P:48"` | Also works without `0x` prefix |

**Address range**: 0x00 to 0x7F (7-bit addresses only). The application automatically converts to 8-bit for I2C operations.

**Persistence**: When you edit I2C addresses via the toolbar at runtime, the modified addresses are saved back to `appsettings.json` on application exit via `SaveMultiChipAddresses()`.

#### Configuration Example: Four-Chip Mode (Default)

```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8201:0x48", "G8203:0x48", "G8202P:0x48", "G8202L:0x72"]
  }
}
```

**Result**: Four tabs (G8201, G8203, G8202P, G8202L), each with independent register sets and specified I2C addresses.

#### Configuration Example: Same Chip with Different Addresses (Chain Mode)

```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P:0x48", "G8202P:0x49"]
  }
}
```

**Result**: Two tabs for the same chip type at different I2C addresses (e.g., for daisy-chained devices).

#### Configuration Example: Two Chips Without Address Override

```json
{
  "chipFamily": "GXXXX",
  "multiChipView": {
    "enabled": true,
    "chipNames": ["G8202P", "G8202L"]
  }
}
```

**Result**: Two tabs, each using the default I2C address from `chips/GXXXX.json`.

### Build Configurations

Use Visual Studio build configurations to automatically copy the correct `appsettings` template:

| Build Configuration | Template File | Description |
|--------------------|---------------|-------------|
| `Debug-GXXXX` | `appsettings_gxxxx.json` | Debug build for GXXXX family |
| `Release-GXXXX` | `appsettings_gxxxx.json` | Release build for GXXXX family |
| `Debug-MXXXX` | `appsettings_mxxxx.json` | Debug build for MXXXX family |
| `Release-MXXXX` | `appsettings_mxxxx.json` | Release build for MXXXX family |

The MSBuild `ChipFamily` property controls which `appsettings_<family>.json` is automatically copied as `appsettings.json`.

### Single Chip Mode

To use single chip mode (standard combo-box chip selection):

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

### Important Configuration Notes

- **Chip Definition File**: All GXXXX chips are defined in `chips/GXXXX.json`
- **Exact Name Match**: Chip names are case-sensitive and must exactly match the `"name"` field in the chip definition
- **Application Restart**: Changes to `appsettings.json` require application restart to take effect
- **Family Requirement**: Multi-chip mode only works when `chipFamily` is set to `"GXXXX"`
- **Available Chips**: To see all available GXXXX chips, open `chips/GXXXX.json` and look for `"name"` fields under `devices[].chips[]`

---

## Part 3: Interface Layout

### Main Window Structure

```
+-----------------------------------------------------------+
|  +=====================================================+  |
|  ||         G-Series Family                           ||  |  <-- Top banner
|  +=====================================================+  |
+------------+----------------------------------------------+
|            |                                              |
|            |  [G8201] [G8203] [G8202P] [G8202L]          |  <-- Chip tabs
|            |                                              |
|  +--------+|  +----------------------------------------+ |
|  | Open   ||  |                                        | |
|  | Register||  |  Chip-specific content area            | |
|  +--------+|  |  (displays selected chip's interface)  | |
|            |  |                                        | |
|  +--------+|  +----------------------------------------+ |
|  | GPIO   ||                                              |
|  | Control ||                                              |
|  +--------+|                                              |
|            |                                              |
|  Left      |  Main content area                          |
|  sidebar   |  (tabbed view)                              |
|            |                                              |
+------------+----------------------------------------------+
```

#### Interface Sections

| Area | Description |
|------|-------------|
| **Top Banner** | Displays "G-Series Family" title, white background |
| **Left Sidebar** | Dark theme (#282828), 200px width, contains function buttons |
| **Chip Tabs** | Horizontal tab bar showing multiple chips (multi-chip mode) |
| **Main Content** | Displays the currently selected chip's interface |

### Left Sidebar Navigation

The left sidebar contains context-sensitive function buttons:

| Button | Icon | Visibility | Function |
|--------|------|------------|----------|
| **Open Register** | Chart icon | Multi-chip mode | Opens register window for current chip tab |
| **GPIO Control** | Lightning (green) | BackDoor/Engineering Mode | Opens GPIO control panel |

#### "Open Register" Button

```
+--------------+
|  [icon]      |
|  Open        |
|  Register    |
+--------------+
```

- Opens a register window for the **currently selected tab**
- Each chip can have its own independent register window
- Window title: "Register View - {ChipName}"
- Multiple register windows can be open simultaneously (one per chip)

#### "GPIO Control" Button

```
+--------------+
|  [icon]      |
|  GPIO        |
|  Control     |
+--------------+
```

- Opens the GPIO control panel window
- Provides PA4 (ENA) control and PEN control functions
- Supports loop testing and timing configuration
- **Visibility**: Only visible in BackDoor or Engineering Mode

### Multi-Chip Tab Interface

```
+--- Left sidebar --+-------------------------------------------+
|                    |                                           |
|  +----------+     |  +--------+ +--------+ +--------+ +----+ |
|  |  Open    |     |  | G8201  | | G8203  | | G8202P | | .. | |
|  |  Register|     |  +--------+ +--------+ +--------+ +----+ |
|  +----------+     |                                           |
|                    |  +---------------------------------+     |
|  +----------+     |  |                                 |     |
|  |  GPIO    |     |  |  Current tab content            |     |
|  |  Control |     |  |  (e.g. G8202L)                  |     |
|  +----------+     |  |                                 |     |
|                    |  |  * Register tab                 |     |
|                    |  |  * Test tab                     |     |
|                    |  |  * Controls / Pattern tab       |     |
|                    |  |                                 |     |
|                    |  +---------------------------------+     |
+--------------------+-------------------------------------------+
```

Each chip tab contains a toolbar area with:
- **Editable I2C address** field (7-bit hex format, e.g. `0x48`)
- **CRC display** showing register checksum values

### Register View Window Layout

```
+--------------- Register View - G8202L ------------------+
|  Search: [___________] [magnifier]                      |
|                                                         |
|  +--- Tree View -----+  +--- Register Details -------+ |
|  | > System          |  | Register: GPIO_CTRL        | |
|  |   > GPIO          |  | Address: 0x10              | |
|  |     > GPIO_CTRL   |  | Value: 0x05                | |
|  |   > I2C           |  |                            | |
|  |     > I2C_ADDR    |  | Fields:                    | |
|  |                   |  | +------------------------+ | |
|  |                   |  | | Enable:    [1] checked | | |
|  |                   |  | | Direction: [0] unchecked| | |
|  |                   |  | +------------------------+ | |
|  |                   |  |                            | |
|  |                   |  | [Read] [Write]             | |
|  +-------------------+  +----------------------------+ |
|                                                         |
|  [Read All Registers] [Write All Registers]             |
+---------------------------------------------------------+
```

**Register Window UI Behavior** (in multi-chip mode):

- The chip selection combobox is **hidden**
- The reload button is **hidden**
- Chip context is determined by the active tab when the window was opened
- Users cannot switch chips within the register window

**Rationale**: Prevents confusion -- the chip is already selected by tab context. Use tabs for chip selection; use the window for expanded view.

---

## Part 4: Operating Modes

### User Mode

**User Mode** is the standard operating mode for production environments and routine testing operations.

**Mode Indicator**: Status bar shows "User Mode" or "General" in normal text color.

**Characteristics**:
- Safe for production use
- Access to general-purpose registers
- Basic test functionality (I2C Test, GPIO Test)
- Multi-chip view fully functional
- Prevents accidental modification of critical chip configuration
- Default mode on application startup

#### Features and Capabilities

**Register Operations**:
- Read general-purpose registers -- View current chip state
- Write to read-write registers -- Modify configurable parameters
- View register bit fields -- See individual field values
- Monitor register value changes -- Track register modifications
- Export/import register configurations -- Save and load chip configurations
- Multi-chip register view -- Each chip in separate tab
- Register window synchronization -- Tab-to-Window real-time sync

**Test Functions**:

| Test | Description |
|------|-------------|
| **I2C Test** | Verify device connectivity, read/write individual registers, test I2C clock speeds, monitor communication status |
| **GPIO Test** | Set pin directions (input/output), read pin states, write pin values, test hardware connections |

**Available Menus**:

```
File
+-- Load Configuration
+-- Save Configuration
+-- Exit

View
+-- Console Window
+-- (Other views)

Tests
+-- I2C Test
+-- GPIO Test
```

#### Register Access by Chip

##### G8200 Chip (User Mode)

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00 | TMST | Read-Only | Temperature Sensor |
| 0x01 | VPOS | Read-Write | Positive Voltage Control |
| 0x02 | VNEG | Read-Write | Negative Voltage Control |
| 0x03 | VCOM | Read-Write | Common Voltage |
| ... | ... | ... | ... |

**Total Visible**: ~15 general registers

##### G8202L Chip (User Mode)

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00-0x7F | General Registers | Various | Standard chip configuration |

**Total Visible**: ~128 general registers

##### G8202P Chip (User Mode)

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00-0xEF | General Registers | Various | Standard chip configuration |

**Total Visible**: ~240 general registers

#### Production-Safe Guidelines

User Mode is designed for production safety:
- Cannot access backdoor/hidden registers
- Cannot modify critical chip calibration values
- Cannot access advanced engineering menus
- All operations are within safe operational bounds

### BackDoor Mode

**BackDoor Mode** is an advanced operating mode for engineers and technicians requiring full chip access for debugging, characterization, and development.

**Mode Indicator**: Status bar shows "BackDoor" in **blue** color.

**Characteristics**:
- Access to **all registers** (general + backdoor)
- Same test menus as User Mode (I2C Test, GPIO Test)
- Ability to modify hidden chip configuration
- Requires chip-specific unlock sequence via I2C
- Should be used with caution (can alter chip behavior)
- Persistent across application restarts (saved to Windows Registry)
- Multi-chip view fully functional (can unlock backdoor per chip independently)

#### What's New in BackDoor Mode

**Additional Register Access**:
- Backdoor Peripheral Groups -- Special register sections now visible
- Unlock Control Registers -- Registers for entering/exiting BackDoor Mode
- Hidden Configuration Registers -- Calibration and diagnostic registers
- Chip-Specific Backdoor Registers:
  - G8200: Register 0xF0 (UNLOCK_REG)
  - G8201: Register 0xF0 (UNLOCK_REG)
  - G8202P: Register 0xF0 (UNLOCK_REG)
  - G8202L: Registers 0x80, 0x81, 0x83 (BACKDOOR_SEQ1, SEQ2, VERIFY)
  - G8203: Register 0xF0 (UNLOCK_REG)

**Advanced Operations**:
- Read all chip registers including backdoor
- Write to all read-write registers including backdoor
- View complete register map
- Modify chip calibration values
- Access diagnostic registers
- Test chip behavior with different hidden configurations
- Debug chip internals
- Perform factory calibration

**Register Tree Structure** (BackDoor Mode):

```
[Folder] Peripheral: General
  +-- TMST (0x00) - Temperature Sensor
  +-- VPOS (0x01) - Positive Voltage Control
  +-- VNEG (0x02) - Negative Voltage Control
  +-- VCOM (0x03) - Common Voltage
  +-- ... (other general registers)

[Folder] Peripheral: BackDoor   [NOW VISIBLE]
  +-- UNLOCK_REG (0xF0) - BackDoor Unlock Control
  +-- BACKDOOR_SEQ1 (0x80) - Unlock Sequence 1
  +-- BACKDOOR_SEQ2 (0x81) - Unlock Sequence 2
  +-- BACKDOOR_VERIFY (0x83) - Verification Register
```

**Register Visibility by Chip** (BackDoor Mode):

| Chip | General Registers | BackDoor Registers | Newly Unlocked |
|------|------------------|-------------------|----------------|
| G8200 | ~15 visible | +1 (0xF0) | UNLOCK_REG |
| G8201 | ~240 visible | +1 (0xF0) | UNLOCK_REG |
| G8202P | ~240 visible | +1 (0xF0) | UNLOCK_REG |
| G8202L | ~128 visible | +3 (0x80, 0x81, 0x83) | BACKDOOR_SEQ1, SEQ2, VERIFY |
| G8203 | ~240 visible | +1 (0xF0) | UNLOCK_REG |

**Menu Structure** (BackDoor Mode for GXXXX):

```
File
+-- Load Configuration
+-- Save Configuration
+-- Exit

View
+-- Console Window
+-- (Other views)

Tests (Same as User Mode for GXXXX)
+-- I2C Test
+-- GPIO Test
```

**Important**: For GXXXX chips, BackDoor Mode does **NOT** add new menu items. The following menus remain unavailable and require Engineering Mode:
- Load Register Definition
- Security Tools
- View & Edit
- UART Tests
- PWM Test

#### Entering BackDoor Mode

BackDoor Mode requires a **chip-specific unlock sequence** to be sent via I2C.

**Prerequisites**:
- I2C communication must be active
- Correct chip must be selected (or correct chip tab in multi-chip view)
- Hardware connection must be stable

**I2C Address Note**: BackDoor commands use the current tab's I2C address from `RegisterViewViewModel.I2cDeviceAddress` (not hardcoded defaults). If you edited the address on the toolbar, BackDoor commands will use that edited address.

##### G8200 BackDoor (Address Switching)

**I2C Address Requirements**:
- General Mode Address: **0x48** (7-bit)
- BackDoor Mode Address: **0x72** (7-bit)

**Unlock Sequence**:
1. Set I2C address to general mode (0x48)
2. Write `0x40` to register `0xF0`
3. Write `0x80` to register `0xF0`
4. Switch I2C address to backdoor mode (0x72)
5. Verify device responds at backdoor address

**Flow**:
```
User Mode (Address: 0x48)
    | Write 0x40 -> 0xF0
    | Write 0x80 -> 0xF0
    | Switch Address -> 0x72
BackDoor Mode (Address: 0x72)
```

**Execution Time**: ~250ms (includes verification steps)

##### G8201 / G8202P / G8203 BackDoor (Simple 0xAB -> 0xBA Sequence)

**I2C Address**: 0x48 (7-bit, fixed, configurable via toolbar)

**Unlock Sequence**:
1. Write `0xAB` to register `0xF0`
2. Write `0xBA` to register `0xF0`

**Flow**:
```
User Mode (Address: 0x48)
    | Write 0xAB -> 0xF0
    | Write 0xBA -> 0xF0
BackDoor Mode (Address: 0x48, same)
```

**Execution Time**: ~100ms (simplest unlock sequence)

**Note**: G8203 is a hardware variant of G8201 with identical register layout and BackDoor sequence.

##### G8202L BackDoor (HV + GPIO + Verification)

**CRITICAL SAFETY WARNING**: G8202L requires HV (High Voltage) mode via GPIO control.

**I2C Address**: **0x72** (7-bit, fixed)

**GPIO Requirements**: EN_PWR pin control (Port 1, Pin 2). Requires MCU service for GPIO control.

**Unlock Sequence**:
1. Set EN_PWR GPIO pin to **High** (enable HV mode)
2. Wait 100ms for voltage stabilization
3. Write `0x0A` to register `0x80`
4. Write `0xCE` to register `0x81`
5. **Verify** register 0x83 read/write functionality:
   - Read original value from 0x83
   - Write 0xFF to 0x83
   - Read back and verify 0xFF
   - Restore original value to 0x83
6. Set EN_PWR GPIO pin to **Low** (return to 5V mode)

**Flow**:
```
User Mode (5V Mode)
    | EN_PWR = High (HV Mode ON)
    | Write 0x0A -> 0x80
    | Write 0xCE -> 0x81
    | Verify 0x83 Read/Write
    | EN_PWR = Low (HV Mode OFF)
BackDoor Mode (5V Mode, backdoor unlocked)
```

**Execution Time**: ~150ms (includes HV mode switching and verification)

**Critical Safety**:
- **Always** use `try...finally` pattern to ensure EN_PWR returns to Low
- Prolonged HV mode can damage the chip
- Minimize time in HV mode

#### Exiting BackDoor Mode

Each chip has a corresponding exit sequence to return to User Mode (General Mode).

**Multi-Chip Consideration**: In multi-chip view, you can exit BackDoor Mode for individual chips or all chips. Each chip must use its chip-specific exit sequence.

##### G8200 Exit

1. Verify device is in backdoor mode (address 0x72)
2. Write `0x00` to register `0xF0` (using backdoor address)
3. Wait 100ms for chip to process exit command
4. Switch I2C address back to general address (0x48)
5. Verify device responds at general address

**Execution Time**: ~450ms

##### G8201 / G8202P / G8203 Exit

1. Write `0x00` to register `0xF0`

**Execution Time**: ~50ms (simplest and fastest exit procedure)

##### G8202L Exit

1. (Optional) Write `0x00` to register `0x80` to clear unlock sequence
2. (Optional) Write `0x00` to register `0x81` to clear unlock sequence
3. Set EN_PWR GPIO pin to **Low** (disable HV mode) -- **CRITICAL STEP**

**Critical Note**: Setting EN_PWR to Low is the **primary exit mechanism**. Register writes are optional.

**Execution Time**: ~51ms

#### Unlock Sequence Comparison Table

| Chip | Unlock Registers | I2C Address Switch | GPIO Required | Verification | Complexity | Time |
|------|-----------------|-------------------|---------------|--------------|------------|------|
| **G8200** | 0xF0: 0x40, 0x80 | Yes (0x48 -> 0x72) | No | Yes | High | ~250ms |
| **G8201** | 0xF0: 0xAB, 0xBA | No (fixed 0x48) | No | No | **Low** | ~100ms |
| **G8202P** | 0xF0: 0xAB, 0xBA | No (fixed 0x48) | No | No | **Low** | ~100ms |
| **G8202L** | 0x80: 0x0A, 0x81: 0xCE | No (fixed 0x72) | Yes (EN_PWR) | Yes | High | ~150ms |
| **G8203** | 0xF0: 0xAB, 0xBA | No (fixed 0x48) | No | No | **Low** | ~100ms |

**Exit Sequence Comparison**:

| Chip | Exit Command | I2C Address Switch | GPIO Required | Time |
|------|-------------|-------------------|---------------|------|
| **G8200** | 0xF0: 0x00 | Yes (0x72 -> 0x48) | No | ~450ms |
| **G8201** | 0xF0: 0x00 | No | No | ~50ms |
| **G8202P** | 0xF0: 0x00 | No | No | ~50ms |
| **G8202L** | EN_PWR = Low | No | Yes | ~51ms |
| **G8203** | 0xF0: 0x00 | No | No | ~50ms |

#### Security Considerations

**Why Unlock Sequence is Required**:

1. **Prevents Accidental Modification**: Users cannot enter BackDoor Mode accidentally. Requires deliberate action and technical knowledge.
2. **Production Safety**: Production environments default to safe User Mode. BackDoor Mode cannot be entered without I2C command sequence.
3. **Access Control**: Only authorized personnel with technical knowledge can access. Unlock sequences are chip-specific and not immediately obvious.
4. **Audit Trail**: Mode switches can be logged for compliance. Backdoor operations are traceable per chip.

**G8202L HV Mode Risks**:

G8202L BackDoor Mode requires **HV (High Voltage) mode** via GPIO control.

**Potential Dangers**:
- Prolonged HV mode can **damage the chip permanently**
- Excessive heat generation during HV mode
- Reduced chip lifespan if HV mode used excessively
- Potential chip failure if EN_PWR not returned to Low

**Mitigation Strategies**:
1. Always use `try...finally` pattern for EN_PWR control
2. Minimize HV mode time -- complete backdoor operations quickly
3. Monitor chip temperature during extended operations
4. Implement timeout protection (e.g., 5 seconds maximum for HV mode)
5. In multi-chip view: Do not unlock multiple G8202L chips simultaneously

---

## Part 5: Multi-Chip Operations

### Tab Switching Behavior

When you click on a different chip tab, the following occurs automatically:

1. **Active RegisterView Switch**: Application switches to the selected chip's RegisterViewViewModel
2. **I2C Address Display**: Each tab shows its own I2C address in the toolbar (editable inline)
3. **CRC Update**: The CRC value for the selected chip's register set is recalculated and displayed
4. **Logging**: A log entry indicates the tab switch and I2C address of the selected chip

**Example Log Output**:
```
[MultiChipView] Switched to tab: G8202P (I2C Address: 0x48)
[MultiChipView] Active RegisterView CRC: 0x1234 (File: 0x1234)
```

**Important Characteristics**:
- **Instant Switching**: Tab switching does NOT reload chip data or create new instances
- **No Performance Overhead**: Previously loaded register data is retained
- **State Preservation**: Each tab maintains its register values throughout the application lifecycle
- **Independent Addressing**: Each tab's I2C address is fully independent; tabs do NOT sync to I2C Test View
- **BackDoor Address**: BackDoor commands use the current tab's I2C address (not hardcoded defaults)
- **Window Independence**: Switching tabs does not affect already-opened register windows

### Independent Register Sets

Each chip maintains its own completely independent register data:

- **Cross-Chip Isolation**: Different chips (e.g., G8202P vs G8202L) do not interfere with each other
- **Independent State**: Each chip tab stores its own register values, CRC, and modification state
- **Separate ViewModel Instances**: Each chip tab has its own `RegisterViewViewModel` instance, preventing cross-chip contamination

```
+-------------------------------------------------------------+
|  Storage: _tabRegisterViewModels                             |
|                                                              |
|  ["G8202P"] --> RegisterViewViewModel (independent instance) |
|  ["G8202L"] --> RegisterViewViewModel (independent instance) |
|  ["G8201"]  --> RegisterViewViewModel (independent instance) |
|  ["G8203"]  --> RegisterViewViewModel (independent instance) |
+-------------------------------------------------------------+
```

### Register Window Synchronization

Each chip tab has two synchronized register views:
1. Register view embedded in the chip tab
2. Optional register window opened via "Open Register" button

**Synchronization Rules**:
- Tab and window for the same chip share the **exact same RegisterViewViewModel instance**
- Changes in tab appear instantly in window and vice versa
- Zero-latency synchronization via shared ViewModel
- Both views observe same observable properties
- WPF `INotifyPropertyChanged` mechanism -- no polling or message passing required

**Synchronization Examples**:

| Action | Tab View Result | Window View Result |
|--------|----------------|-------------------|
| Change register value in tab | Value updates immediately | Same value appears instantly |
| Change register value in window | Same value appears instantly | Value updates immediately |
| Read register from hardware in tab | Both views update | Both views update |
| Write register to hardware in window | Both views reflect the write | Both views reflect the write |

### Opening Register Windows

**Procedure**:
1. Click on the desired chip tab (e.g., G8202P)
2. Click the "Open Register" button in the left navigation panel
3. A register window titled "Register View - {ChipName}" will open

**Window Reuse Rules**:

1. **Window Reuse and Activation**: If a register view window is already open for a chip, clicking "Open Register" again activates the existing window instead of creating a duplicate.

2. **One Window Per Chip**: Each chip can have **at most ONE** register window open at any time. You can have windows for multiple chips open simultaneously (one per chip).

3. **Window Independence from Tabs**: A register window remains tied to the chip it was opened from. Switching to a different chip tab does NOT change the window content. To view another chip, open a new register window from that chip's tab.

**Toolbar Lifecycle**:
- **When window opens**: Toolbar is hidden in both tab and window views (simplifies UI)
- **When window closes**: Toolbar reappears in tab view

### I2C Address Display and Editing

Each chip tab displays its I2C address in an editable TextBox on the toolbar:

- **Format**: 7-bit hex address (e.g., `0x48`)
- **Edit**: Click the address field, type a new hex value, press Enter
- **Scope**: Changes only affect the current tab (not other tabs or I2C Test View)
- **Persistence**: Modified addresses are saved to `appsettings.json` on application exit

### Multi-Chip BackDoor Unlock

In multi-chip mode, each chip must be unlocked **independently** using its chip-specific unlock sequence. Chips can have different unlock states simultaneously.

**Example Scenario**: Testing G8202P and G8202L simultaneously:

```
Step 1: Configure Multi-Chip Mode
  +-- appsettings.json: "chipNames": ["G8202P", "G8202L"]

Step 2: Application Startup
  +-- G8202P tab: User Mode (general registers only)
  +-- G8202L tab: User Mode (general registers only)

Step 3: Unlock G8202P (using G8202P unlock sequence)
  +-- Switch to G8202P tab
  +-- Execute unlock: 0xF0: 0xAB -> 0xBA
  +-- G8202P tab: BackDoor Mode (all registers visible)
       G8202L tab: Still User Mode (general registers only)

Step 4: Unlock G8202L (using G8202L unlock sequence)
  +-- Switch to G8202L tab
  +-- Execute unlock: EN_PWR High -> 0x80: 0x0A, 0x81: 0xCE -> Verify 0x83 -> EN_PWR Low
  +-- G8202P tab: BackDoor Mode
       G8202L tab: BackDoor Mode

Result: Both chips in BackDoor Mode independently
```

**Independent Chip Unlock Status**:

The global mode indicator shows "BackDoor" if **any** chip is in BackDoor Mode. However, each chip's register visibility depends on its individual unlock status:

- G8202P tab: Shows backdoor registers only if G8202P is unlocked
- G8202L tab: Shows backdoor registers only if G8202L is unlocked
- Status bar shows "User Mode" / "General" only if **all** chips are in User Mode

---

## Part 6: Register Operations

### Tree View Hierarchy

Registers are displayed in a 3-level hierarchy:

1. **Peripheral** - Top level, e.g.: GPIO, I2C, SPI, System
2. **Register** - Mid level, e.g.: GPIO_CTRL, I2C_ADDR
3. **Field** - Bottom level (bit fields within a register)

**Default Expand State**: Peripherals are expanded; Registers are collapsed (fields hidden).

**Navigation Operations**:
- Click the arrow to expand/collapse a single node
- Double-click a node to toggle expand/collapse
- Right-click → select "Expand All" / "Collapse All" to expand or collapse the entire tree

### Reading Registers

#### Reading a Single Register

1. In the tree view, select the desired register
2. Click the "Read" button
3. The value updates in the display

#### Reading All Registers

1. Click the "Read All Registers" button
2. All register values update in the tree view

**Console Output Example**:
```
[14:30:12] INFO: Reading register GPIO_CTRL (0x10)
[14:30:12] INFO: Read value: 0x05
```

### Writing Registers

#### Field Editing Methods

| Field Type | Editing Method |
|-----------|----------------|
| **Checkbox** | Click to toggle (for 1-bit fields) |
| **Numeric Spinner** | Click arrows or type value (for multi-bit fields) |
| **Text Box** | Type value and press Enter |

**Supported Value Formats**:
- Hexadecimal: `0x1A`
- Decimal: `26`
- Binary: `0b00011010`

#### Write Operations

**Write Single Register**:
1. Edit field values
2. Click the "Write" button
3. Value is sent to hardware

**Write All Registers**:
1. Edit multiple registers
2. Click "Write All Registers" button
3. All modified registers are written to hardware

### Advanced Features

#### AutoWrite

**Enable**: Check "Auto Write" in the right-click context menu.

**Behavior**: After editing a field, the value is written to hardware immediately (no need to click "Write").

**Use Cases**:
- Real-time testing
- Parameter tuning

#### AutoVerify

**Enable**: Check "Auto Verify" in the right-click context menu.

**Behavior**: After writing, the system automatically reads back and compares the value.

**Result Display**:
- Green: Value matches (write successful)
- Red: Value mismatch (write failed)

**Note**: AutoVerify requires AutoWrite to be enabled first.

**Console Output Example**:
```
[14:40:15] INFO: Writing register GPIO_CTRL (0x10)
[14:40:15] INFO: Write value: 0x07
[14:40:15] INFO: Verify: Read-back value matches (0x07)
```

### Right-Click Menu

Right-click on a register or field to display the context menu:

```
+--- Context Menu ----------------------------+
| R  Read Register                            |
| W  Write Register                           |
| ------------------------------------        |
| Reset Colors                                |
| Deselect All                                |
| Value Format >                              |
|   [ ] Binary                                |
|   [x] Hex                                   |
|   [ ] Decimal                               |
| Peripheral Display (_P) >                   |  <-- BackDoor/Engineering Mode
| ------------------------------------        |
| [ ] Allow Edit Read-Only Registers (_E)     |
| [ ] Auto Write (_W)                         |
| [ ] Auto Verify (_V)                        |
| ------------------------------------        |
| [ ] Show Info Panel (_I)                    |
+---------------------------------------------+
```

**Basic Operations**:

| Item | Function |
|------|----------|
| **Read Register** | Read the selected register |
| **Write Register** | Write the selected register |
| **Reset Colors** | Clear all register color indicators |
| **Deselect All** | Deselect all tree nodes |

**Display Settings**:

| Item | Function |
|------|----------|
| **Value Format** | Choose display format (Binary/Hex/Decimal) |
| **Peripheral Display (_P)** | Show/hide specific peripherals (*BackDoor/Engineering Mode only*) |
| **Show Info Panel (_I)** | Show/hide the right-side info panel |

**Advanced Options**:

| Item | Function |
|------|----------|
| **Allow Edit Read-Only Registers (_E)** | Enable editing of read-only registers |
| **Auto Write (_W)** | Enable auto-write functionality |
| **Auto Verify (_V)** | Enable auto-verify functionality (*requires Auto Write*) |

### Color Coding Guide

| Color | Meaning |
|-------|---------|
| **Black** | Default value, unchanged |
| **Blue** | Modified, not yet written to hardware |
| **Green** | Written successfully and verified |
| **Red** | Error or verification failed |
| **Yellow** | Recently changed |

### Configuration Import/Export

Available in both User Mode and BackDoor Mode:

- **Load Configuration** (File menu): Import previously saved register configurations
- **Save Configuration** (File menu): Export current register state to file

#### Supported File Formats

| Format | Extension | Description |
|--------|-----------|-------------|
| **JSON (plain)** | `.json` | Current standard format with full metadata |
| **CSV (legacy)** | `.csv` | Legacy register config format, auto-converted to JSON on load |

#### Loading Legacy CSV and Converting to JSON

If you have legacy CSV register config files, the system auto-detects and converts them to the new JSON format:

1. Click **File** menu → **Load Config** (or right-click in register tree → **Load Register Config**)
2. Select a `.csv` file in the file dialog
3. System detects the legacy CSV format and prompts: "Detected legacy CSV format, auto-convert to JSON?"
4. Click "Yes" to confirm
5. System parses the CSV content and adds current app/firmware version info
6. Choose output path — saved as plain JSON (`.json`)
7. After conversion, the system automatically loads the converted settings

#### File Naming Rules

**CSV conversion**: The system keeps the original CSV filename and only changes the extension:

```
Original:  G8202L_D6DA_260123_211326.csv
Converted: G8202L_D6DA_260123_211326.json
```

| Item | Rule |
|------|------|
| **File name body** | Same as original CSV filename |
| **Extension** | Changed to `.json` |
| **Fallback name** | `converted.json` if filename parsing fails |

**Normal save** (File → Save Config): The system generates a suggested filename:

```
{ChipName}_{CRC16hex}_{Timestamp}
```

Example: `G8202L_A1B2_20260214_143056`

- **CRC16**: 4-digit hex checksum (excluding BackDoor registers)
- **Timestamp**: `yyyyMMdd_HHmmss` format

---

## Part 7: Chip-Specific Features

### Feature Comparison Matrix

| Feature | G8200 | G8201 | G8202L | G8202P | G8203 |
|---------|-------|-------|--------|--------|-------|
| Voltage Channels (VPOS/VNEG) | N/A | 6 | N/A | 6 | 6 |
| VGH/VGL Channels | N/A | 2 | N/A | N/A | 2 |
| Total Voltage Channels | N/A | 8 | N/A | 6 | 8 |
| Controls Tab | No | Yes | No | Yes | Yes |
| Pattern Generator | No | No | Yes (BackDoor) | No | No |
| VDD Settings | No | No | No | Yes | No |
| Fault Flags | No | Yes (0x22, 0x23) | No | Yes (0x2A, 0x2B) | Yes (0x22, 0x23) |
| Bypass Flags | No | Yes (0x1E, 0x1F) | No | Yes (0x24, 0x25) | Yes (0x1E, 0x1F) |
| PG Selection | No | No | No | Yes (BackDoor) | No |
| EN_PWR GPIO Control | No | No | Yes | No | No |
| Default I2C Address | 0x48 | 0x48 | 0x72 | 0x48 | 0x48 |
| General Registers | ~15 | ~240 | ~128 | ~240 | ~240 |
| BackDoor Complexity | High | Low | High | Low | Low |
| BackDoor Unlock Time | ~250ms | ~100ms | ~150ms | ~100ms | ~100ms |

### G8202P Features

#### Tab Structure

Clicking the **G8202P tab** shows vertical sub-tabs:

| Tab Name | Description | Visibility |
|----------|-------------|------------|
| **Register** | Standard register tree view | Always visible |
| **Test** | BackDoor control interface | BackDoor/Engineering Mode |
| **Controls** | Voltage control interface | Always visible |

#### Voltage Controls (VPOS1-3, VNEG1-3)

Six voltage output channels controlled via dropdown menus:

| Channel | Range | Default Value | Description |
|---------|-------|---------------|-------------|
| VPOS1 | 0V ~ +12V | +5.0V | Positive voltage output 1 |
| VPOS2 | 0V ~ +12V | +3.3V | Positive voltage output 2 |
| VPOS3 | 0V ~ +12V | +1.8V | Positive voltage output 3 |
| VNEG1 | -12V ~ 0V | -5.0V | Negative voltage output 1 |
| VNEG2 | -12V ~ 0V | -3.3V | Negative voltage output 2 |
| VNEG3 | -12V ~ 0V | -1.8V | Negative voltage output 3 |

**AutoWrite Mechanism**:
- When I2C protocol is connected, voltage adjustments **automatically** trigger hardware writes
- No need to manually click "Apply" button
- System automatically writes both LSB and MSB register values to hardware
- **Performance Optimization**: Each adjustment performs only 2 writes (reduced from 4 writes in previous versions), cutting I2C bus traffic by 50%

**Manual Control Buttons**:
- **Read (R)**: Read current voltage values from hardware and update the ComboBox
- **Write (W)**: Force write LSB+MSB to hardware regardless of AutoWrite state

#### VDD Settings (Collapsed Expander)

VDD output configuration from register 0x1E (CONTROL3):

- **VDD_SET**: VDD output voltage selection
- **VDD_SEQB**: VDD sequence B control
- **VDD_ENR**: VDD enable register

Displayed in a collapsed Expander below Output Voltage in the left column.

#### Fault Flag Monitoring (BackDoor/Engineering Mode Only)

Read-only indicators showing fault conditions:
- Checked = Fault detected (overcurrent, overvoltage, etc.)
- Unchecked = No fault

#### Bypass Flags (BackDoor/Engineering Mode Only)

Enable/disable individual output channels:
- Checked = Channel bypassed (disabled)
- Unchecked = Channel active

#### PG Selection (BackDoor/Engineering Mode Only)

Power Good signal selection dropdown. Default value: Auto.

#### Controls Tab Synchronization

The Controls tab objects are bound to field objects or combinations of field objects in the G8202P register set:
- Any change on the Controls tab is reflected in the register view tab
- Any change in the register view tab is reflected in the Controls tab
- If a register window is open, it also shows the changes in real-time
- All three views (Controls tab, Register tab, Register window) stay synchronized

### G8201 / G8203 Features

G8201 and G8203 share the same register layout and Controls tab UI. They extend the G8202P voltage controls with additional high-voltage channels.

#### Tab Structure

Same as G8202P: Register, Test, Controls (three sub-tabs).

#### Voltage Controls (VPOS1-3, VNEG1-3 + VGH1, VGL1)

All G8202P voltage channels (VPOS1-3, VNEG1-3) plus:

| Channel | Range | Step | Description |
|---------|-------|------|-------------|
| VGH | 0V ~ +30V | 0.06V | High-voltage gate positive |
| VGL | -30V ~ 0V | -0.06V | High-voltage gate negative |

**Note**: VGH/VGL use 1-bit LSB (vs 2-bit for VPOS/VNEG), producing 512 voltage steps instead of 1024.

#### Additional Voltage Variable Lists

- VCOM (0x0D)
- VPDD (0x0E)
- VGL_DIS_TH (0x13)
- VDD (0x14)

#### Register Differences from G8202P

| Feature | G8202P | G8201/G8203 |
|---------|--------|-------------|
| Voltage channels | 6 (VPOS/VNEG) | 8 (+VGH/VGL) |
| Fault registers | 0x2A, 0x2B | 0x22, 0x23 |
| Bypass registers | 0x24, 0x25 | 0x1E, 0x1F |
| VPOS1 address | 0x03/0x04 | 0x01/0x02 |
| I2C address | 0x48 (7-bit) | 0x48 (7-bit) |

### G8202L Features

#### Tab Structure

Clicking the **G8202L tab** shows vertical sub-tabs:

| Tab Name | Description | Visibility |
|----------|-------------|------------|
| **Register** | Standard register tree view | Always visible |
| **Test** | BackDoor control interface (Enter/Exit buttons with status badge) | BackDoor/Engineering Mode |
| **Pattern** | Pattern generator | BackDoor/Engineering Mode |

#### Test Tab (BackDoor/Engineering Mode)

```
+------ Test Tab ---------------+
|                               |
|  Backdoor Status:             |
|  +--------------------+      |
|  |  [  Status  ]      |      |  <-- Badge: gray/blue/green/red
|  +--------------------+      |
|                               |
|  +--------+                   |
|  |  Enter |                   |  <-- Enables EN_PWR + I2C sequence
|  +--------+                   |
|                               |
|  +--------+                   |
|  |  Exit  |                   |  <-- Disables backdoor mode
|  +--------+                   |
+-------------------------------+
```

**Badge Colors**:

| Color | Status |
|-------|--------|
| Gray | Idle |
| Blue | In progress |
| Green | Entered |
| Red | Error |

#### Pattern Generator (BackDoor Mode)

```
+---------------- Pattern Generator -------------------+
|                                                       |
|  [Start] [Stop] [Load JSON] [Save JSON] FW: 0x...   |
|                                                       |
|  +--- Parameters ----+  +--- Pattern Icons --------+ |
|  | Mode: [0-3]       |  |  Mode 0: ||||....        | |
|  | Frequency: [Hz]   |  |  Mode 1: |.|.|.|.|       | |
|  | Duty Cycle: [%]   |  |  Mode 2: ||..||..||      | |
|  | Delay 1: [ms]     |  |  Mode 3: ||||||||..      | |
|  | Delay 2: [ms]     |  |                          | |
|  | Pulse Width: [us] |  +--------------------------+ |
|  +--------------------+                               |
+-------------------------------------------------------+
```

**Control Buttons**:

| Button | Function |
|--------|----------|
| **Start** | Begin generating pattern signal |
| **Stop** | Stop generating pattern signal |
| **Load JSON** | Import settings from JSON file |
| **Save JSON** | Export settings to JSON file |

**Parameters**:

| Parameter | Description | Range/Unit |
|-----------|-------------|------------|
| **Mode** | Pattern type (0-3) | 0 ~ 3 |
| **Frequency** | Output frequency | Hz |
| **Duty Cycle** | Pulse duty cycle | 0% ~ 100% |
| **Delay 1/2** | Timing delays | ms |
| **Pulse Width** | Pulse width | us |

**Workflow**:
1. Set parameters (mode, frequency, duty cycle, etc.)
2. (Optionally) Click "Save JSON" to save settings
3. Click "Start" to begin signal generation
4. Use oscilloscope to verify output waveform
5. Click "Stop" to end signal generation

#### EN_PWR GPIO Control

Required for BackDoor mode entry (HV mode activation). Controlled via GPIO Test panel or programmatically during BackDoor unlock sequence.

### G8200 Features

G8200 is the basic GXXXX chip with ~15 general registers. It does not have a specialized Controls tab. It follows the same register view synchronization mechanism and multi-chip operation rules as other GXXXX chips.

**Unique characteristics**:
- BackDoor mode uses address switching (0x48 -> 0x72)
- Most complex BackDoor exit sequence (~450ms)

---

## Part 8: GPIO Control Panel

**Access**: Click the "GPIO Control" button in the left sidebar (BackDoor/Engineering Mode only).

### GPIO Control Panel Layout

```
+------------- GPIO Control Panel ----------------+
|                                                  |
|  +--- PA4 (ENA) Control -------+                 |
|  | [x] PA4 (ENA) Enable        |                 |
|  +------------------------------+                 |
|                                                  |
|  +--- Loop Control -----------------------+      |
|  | [x] Repeat                             |      |
|  | High Time: [100] ms                    |      |
|  | Low Time:  [100] ms                    |      |
|  | +--------+  +--------+                |      |
|  | | > Run  |  | # Stop |                |      |
|  | +--------+  +--------+                |      |
|  +-----------------------------------------+      |
|                                                  |
|  +--- PEN Control -----------------------+      |
|  | [x] Enable PEN Control                |      |
|  | TD1: [50] ms                           |      |
|  | TD2: [50] ms                           |      |
|  +-----------------------------------------+      |
|                                                  |
|  Status: Running (Cycle 15/inf)                  |
+--------------------------------------------------+
```

### ENA Pin Control

**PA4 (ENA) Checkbox**:
- Checked: PA4 pin set to HIGH
- Unchecked: PA4 pin set to LOW

#### Single Pulse and Repeat Loop

**Timing Parameters**:

| Parameter | Description | Range | Default |
|-----------|-------------|-------|---------|
| **High Time** | Pin held HIGH duration | 0-10000 ms | 100 ms |
| **Low Time** | Pin held LOW duration | 0-10000 ms | 100 ms |

**Repeat Checkbox**:
- Checked: Infinite loop
- Unchecked: Execute once (single pulse)

**Control Buttons**:
- **Run**: Start the loop
- **Stop**: Stop the loop immediately

**Loop Sequence** (single cycle):
1. Set pin to HIGH
2. Wait [High Time] ms
3. Set pin to LOW
4. Wait [Low Time] ms
5. If "Repeat" is checked -> go to step 1
6. Otherwise stop

### PEN Control

**Enable PEN Control Checkbox**:
- Checked: Enable PEN signal control (IO1/IO2 sequence)
- Unchecked: End PEN control

**Timing Parameters**:

| Parameter | Description | Default |
|-----------|-------------|---------|
| **TD1** | Delay time 1 | 50 ms |
| **TD2** | Delay time 2 | 50 ms |

---

## Part 9: Use Cases

### Production Testing

**Scenario**: Factory testing multiple GXXXX chips on the same board.

**Workflow**:
1. Configure multi-chip mode in `appsettings.json`
2. Application loads with all configured chip tabs
3. Connect to hardware via I2C
4. Switch between chip tabs to test each chip
5. Use I2C Test to verify communication with each chip
6. Read general registers from each chip
7. Compare values against specifications
8. Save test results

**Benefits**:
- Test multiple chips without changing configuration
- Each chip has independent register state
- Safe for production environment (User Mode)

### Quality Control

**Scenario**: QC verification of multiple chip variants.

**Workflow**:
1. Load reference configurations for each chip
2. Switch between chip tabs
3. Read general registers from each chip
4. Compare values against chip-specific specifications
5. Use GPIO Test to verify pin functionality
6. Document results for each chip

**Benefits**:
- Simultaneous access to multiple chip definitions
- Easy comparison between chip variants

### Advanced Debugging (BackDoor Mode)

**Scenario**: Debugging multiple GXXXX chips simultaneously, requiring access to backdoor registers.

**Workflow**:
1. Configure multi-chip mode with chips needing debug
2. Enter BackDoor Mode for each chip independently
3. Open register windows for side-by-side comparison
4. Access backdoor registers on each chip
5. Compare hidden configuration across chips
6. Modify backdoor registers to test different behaviors
7. Exit BackDoor Mode for each chip when complete

**Benefits**:
- Simultaneous access to multiple chip backdoors
- Side-by-side register comparison
- Independent unlock per chip
- Full visibility into chip internals

### Chip Characterization (BackDoor Mode)

**Scenario**: Engineering team characterizing multiple chip variants simultaneously.

**Workflow**:
1. Configure multi-chip mode with all variants
2. Enter BackDoor Mode for all chips
3. Systematically read backdoor registers from each chip
4. Compare backdoor register maps across variants
5. Test write functionality on calibration registers
6. Document differences between chip variants
7. Exit BackDoor Mode for all chips

**Benefits**:
- Efficient characterization of multiple variants
- Direct comparison between chip types
- Complete register map access

### Factory Calibration (BackDoor Mode)

**Scenario**: Calibrating multiple chips on the same board before shipment.

**Workflow**:
1. Configure multi-chip mode with all on-board chips
2. Enter BackDoor Mode for each chip requiring calibration
3. Access calibration registers for each chip
4. Measure chip outputs (voltage, timing, etc.)
5. Write chip-specific calibration values to backdoor registers
6. Verify each chip meets specification
7. Exit BackDoor Mode for all chips

---

## Part 10: Best Practices

### Do's

1. **Use Multi-Chip View Effectively**
   - Configure only chips you are actively testing
   - Use tab switching to access different chips
   - Open register windows for detailed inspection
   - Take advantage of tab/window synchronization

2. **Follow Standardized Procedures**
   - Load predefined test configurations
   - Use documented test sequences for each chip
   - Document results systematically per chip
   - Verify chip-specific I2C addresses

3. **Maintain Safe Operation**
   - Keep chips in safe operational state
   - Avoid experimental modifications in User Mode
   - Report unexpected behavior per chip
   - Use I2C Test to verify communication before operations

4. **Document Activities**
   - Log test results per chip
   - Record any anomalies with chip identification
   - Note chip tab configuration used
   - Maintain audit trail

5. **Enter BackDoor Mode Deliberately** (BackDoor Mode)
   - Have a specific purpose before entering
   - Know which chip(s) and which registers you need to access
   - Plan your operations in advance
   - Document which chips require unlock

6. **Document All BackDoor Changes** (BackDoor Mode)
   - Log which registers you modify per chip
   - Record original and new values with chip identification
   - Document the reason for each change
   - Maintain engineering notebook with chip context

7. **Verify Chip State** (BackDoor Mode)
   - Check chip status before entering BackDoor Mode
   - Verify unlock was successful (check status bar and register tree)
   - Test basic functionality after modifications per chip
   - Confirm each chip is in expected state

8. **Exit BackDoor Properly** (BackDoor Mode)
   - Always exit BackDoor Mode when finished
   - Verify exit was successful per chip
   - Confirm backdoor registers are hidden again
   - Test chip functionality in User Mode

9. **Minimize G8202L HV Mode Risk** (BackDoor Mode)
   - Use HV mode for shortest time possible
   - Monitor chip temperature
   - Use try...finally for EN_PWR control
   - Test on sample chips first
   - Do not unlock multiple G8202L chips simultaneously

### Don'ts

1. **Don't Attempt Unauthorized Operations**
   - Don't try to access features beyond your mode's capabilities
   - Don't experiment with unknown configurations
   - Follow established procedures

2. **Don't Confuse Multi-Chip State**
   - Don't assume all chips have same register values
   - Don't apply configuration from one chip to another blindly
   - Don't forget which chip tab is currently active
   - Don't ignore chip-specific I2C addresses
   - Don't assume all chips have the same BackDoor unlock status

3. **Don't Skip Verification**
   - Don't skip I2C communication tests before operations
   - Don't proceed if chips show unexpected behavior
   - Don't ignore error messages or warnings

4. **Don't Leave Chips in BackDoor Mode** (BackDoor Mode)
   - Don't walk away with chips in BackDoor Mode
   - Don't leave application running in BackDoor Mode overnight
   - Don't forget to exit when finished
   - Don't disconnect hardware without exiting first

5. **Don't Modify Registers Randomly** (BackDoor Mode)
   - Don't write to registers without understanding their function
   - Don't experiment with unknown backdoor registers on production chips
   - Don't skip verification after write operations
   - Don't apply same values to all chips blindly

6. **Don't Use BackDoor in Production Without Authorization** (BackDoor Mode)
   - Don't enter BackDoor Mode on production line without permission
   - Don't use BackDoor Mode for routine testing
   - Don't bypass established procedures

7. **Don't Ignore Safety Warnings** (BackDoor Mode)
   - Don't extend HV mode beyond necessary time (G8202L)
   - Don't ignore chip temperature warnings
   - Don't skip finally blocks for GPIO cleanup (G8202L)
   - Don't unlock multiple G8202L chips simultaneously

---

## Part 11: Troubleshooting

### Communication Issues

**Problem**: Cannot communicate with specific chip

**Symptoms**:
- Select chip tab (e.g., G8202P)
- Try to read registers
- Communication fails or times out

**Solutions**:

1. **Verify I2C Address**
   - G8200: 0x48 (general) / 0x72 (backdoor)
   - G8201: 0x48
   - G8202P: 0x48
   - G8202L: 0x72
   - G8203: 0x48
   - Use I2C Test to verify communication at correct address

2. **Check Hardware Connection**
   - Verify I2C bus wiring (SDA, SCL, GND)
   - Check power supply to chip
   - Verify pull-up resistors on I2C lines

3. **Test with I2C Test View**
   - Switch to chip tab
   - Open I2C Test view
   - Use "Test Device" with chip's I2C address
   - Verify chip responds before register operations

4. **Review Console Logs**
   - Open Console Window (View -> Console)
   - Look for chip-specific communication errors
   - Check for I2C NACK or timeout messages

---

**Problem**: Voltage controls don't write to hardware

**Solutions**:
1. Check that I2C protocol is connected (AutoWrite requires active connection)
2. Verify I2C device address is correct for the chip
3. Try using the manual "Write (W)" button
4. Check console logs for I2C communication errors

### Tab Switching Issues

**Problem**: Tab switch doesn't update I2C address in I2C Test View

**Solutions**:
1. Check that I2C protocol is currently selected (synchronization only works with I2C)
2. Verify that the chip definition includes an I2C address field
3. Check logs for "Switched to tab" messages to confirm switching is detected
4. Manually set I2C address in I2C Test View to match selected chip

---

**Problem**: CRC values don't update after tab switch

**Solutions**:
1. Check if registers are actually loading
2. Look for error messages in the console log
3. Try manually refreshing (if reload button is visible)

### Register Window Issues

**Problem**: Multiple register windows open for the same chip

**Solution**: This should not happen if the application is working correctly. If it does:
1. Close all register windows
2. Restart the application
3. If problem persists, check the logs for errors related to window tracking

---

**Problem**: Register window shows different values than tab

**Solution**: This indicates a synchronization failure. Try:
1. Close the register window
2. Re-open it using the "Open Register" button
3. If problem persists, this is a bug -- check the logs and report to developers

---

**Problem**: Register window shows different chip data than expected

**Expected Behavior**: This is **CORRECT** behavior. Each chip's register window is independent. The window remains tied to the chip it was opened from. The window does NOT follow tab switching.

**Proper Workflow**:
1. Switch to G8202P tab -> Open Register -> Window shows G8202P
2. Switch to G8202L tab -> Open Register -> Window shows G8202L
3. Now you have two windows open (one per chip)
4. Both windows synchronized with their respective chip tabs

---

**Problem**: Cannot close register window

**Solution**:
1. Use Alt+F4 to force close
2. Click the X button repeatedly
3. If still stuck, restart the application

### Configuration Issues

**Problem**: Multi-chip mode doesn't activate after editing `appsettings.json`

**Solutions**:
1. Check that `"enabled": true` (not `"enabled": "true"` -- should be boolean, not string)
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

**Problem**: Configuration not loading (multi-chip view not showing)

**Solutions**:
1. Verify `appsettings.json` format (correct JSON syntax)
2. Check file location -- ensure `appsettings.json` is in application root directory
3. Verify file is not marked as read-only
4. Restart application (configuration is loaded at startup)
5. Check Console for JSON parsing errors

### BackDoor Mode Issues

**Problem**: Cannot enter BackDoor Mode on specific chip

**Solutions**:
1. Verify correct chip tab is selected before unlock command
2. Check chip-specific I2C address (G8200: 0x48, G8202P: 0x48, G8202L: 0x72)
3. Review console logs for chip-specific unlock errors
4. Test communication per chip using I2C Test view

---

**Problem**: Mixed BackDoor states in multi-chip view

**Expected Behavior**: This is **CORRECT** behavior. Each chip maintains independent BackDoor unlock state.

- Status bar shows "BackDoor" if **any** chip is in BackDoor Mode
- Status bar shows "User Mode" only if **all** chips are in User Mode
- Each chip tab shows backdoor registers only if that specific chip is unlocked

**Verification Steps**:
1. Switch to each chip tab
2. Check if backdoor peripheral group is visible
3. Check if backdoor registers are accessible

---

**Problem**: G8202L chip won't unlock (HV Mode)

**Solutions**:
1. Verify MCU service connection -- check if MCU service is initialized
2. Open GPIO Test view and try manual GPIO control for EN_PWR (Port 1, Pin 2)
3. Verify GPIO pin state changes
4. Check HV mode timing -- ensure 100ms delay after EN_PWR High
5. Don't rush through the unlock sequence; verify voltage stabilization time

### Diagnostic Checklist

**Before starting operations, verify**:

- [ ] I2C communication is active and verified
- [ ] Correct chip tab is selected
- [ ] Chip-specific I2C address is correct
- [ ] Hardware connection is stable
- [ ] Status bar shows expected mode ("User Mode" or "BackDoor")
- [ ] Console Window is open for monitoring
- [ ] Know which chips are configured in multi-chip view
- [ ] Have chip-specific specifications ready
- [ ] (G8202L only) MCU service connected, EN_PWR GPIO accessible
- [ ] (BackDoor) Have chip-specific unlock sequence ready

**After entering BackDoor Mode, verify**:

- [ ] Status bar shows "BackDoor" in **blue**
- [ ] Correct chip tab shows backdoor peripheral group
- [ ] Expected backdoor registers visible in that chip's tab
- [ ] Can read backdoor registers on that chip
- [ ] Other chip tabs unchanged (if not unlocked)
- [ ] (G8202L only) EN_PWR returned to Low after unlock
- [ ] No error messages in console for that chip

**After exiting BackDoor Mode, verify**:

- [ ] Status bar shows "General" in green (if all chips exited)
- [ ] Each exited chip's backdoor peripheral group disappeared
- [ ] Backdoor registers not visible on exited chips
- [ ] General registers still accessible on all chips
- [ ] (G8200) I2C address returned to 0x48
- [ ] (G8202L) EN_PWR GPIO is Low (5V mode)
- [ ] Chip functionality verified in User Mode per chip

### General Tips

1. **Check Logs First**: The console window (View -> Console) shows detailed logs of all operations
2. **Restart When in Doubt**: Many configuration changes require application restart
3. **One Change at a Time**: When troubleshooting, change only one setting at a time
4. **Verify Hardware Connection**: Many issues are actually hardware connection problems, not software bugs

---

## Part 12: Quick Reference

### Feature Availability by Mode

| Feature | User Mode | BackDoor Mode |
|---------|-----------|---------------|
| **General Registers** | Read/Write | Read/Write |
| **Backdoor Registers** | Not Visible | Visible & Accessible |
| **I2C Test** | Available | Available |
| **GPIO Test** | Available | Available |
| **UART Tests** | Not Available | Not Available (needs Engineering) |
| **PWM Test** | Not Available | Not Available (needs Engineering) |
| **Security Tools** | Not Available | Not Available (needs Engineering) |
| **Multi-Chip View** | Fully functional | Fully functional |
| **Independent Chip Unlock** | N/A | Each chip unlocks independently |
| **Register Window Sync** | Tab <-> Window | Tab <-> Window |
| **Tab Switching** | Instant | Instant |
| **Editable I2C Address** | Per-tab toolbar | Per-tab toolbar |
| **Configuration Import/Export** | Available | Available |
| **Entry Requirement** | Default mode | Chip-specific unlock sequence |
| **I2C Required** | No | Yes (for unlock) |
| **GPIO Required (G8202L)** | No | Yes (EN_PWR control) |
| **Status Bar Indicator** | "User Mode" / "General" | "BackDoor" (blue) |
| **Persistence** | Default on startup | Saved to Registry (restored on restart) |
| **Safety Level** | Safe for production | Use with caution |

### Chip I2C Address Table

| Chip | Default I2C Address (7-bit) | BackDoor Address | Configurable |
|------|-----------------------------|------------------|-------------|
| G8200 | 0x48 | 0x72 (address switch) | Yes (via toolbar or appsettings.json) |
| G8201 | 0x48 | 0x48 (same) | Yes |
| G8202P | 0x48 | 0x48 (same) | Yes |
| G8202L | 0x72 | 0x72 (same) | Yes |
| G8203 | 0x48 | 0x48 (same) | Yes |

### Register Count by Chip

| Chip | General Registers | BackDoor Registers | Total (BackDoor Mode) | Voltage Channels |
|------|------------------|-------------------|-----------------------|-----------------|
| G8200 | ~15 | +1 (0xF0) | ~16 | N/A |
| G8201 | ~240 | +1 (0xF0) | ~241 | 8 (VPOS/VNEG + VGH/VGL) |
| G8202P | ~240 | +1 (0xF0) | ~241 | 6 (VPOS/VNEG) |
| G8202L | ~128 | +3 (0x80, 0x81, 0x83) | ~131 | N/A |
| G8203 | ~240 | +1 (0xF0) | ~241 | 8 (VPOS/VNEG + VGH/VGL) |

### Chip Voltage Channel Summary

| Channel | G8200 | G8201 | G8202L | G8202P | G8203 |
|---------|-------|-------|--------|--------|-------|
| VPOS1 | -- | 0x01/0x02 | -- | 0x03/0x04 | 0x01/0x02 |
| VPOS2 | -- | Yes | -- | Yes | Yes |
| VPOS3 | -- | Yes | -- | Yes | Yes |
| VNEG1 | -- | Yes | -- | Yes | Yes |
| VNEG2 | -- | Yes | -- | Yes | Yes |
| VNEG3 | -- | Yes | -- | Yes | Yes |
| VGH | -- | 0V~+30V, 0.06V step | -- | -- | 0V~+30V, 0.06V step |
| VGL | -- | -30V~0V, -0.06V step | -- | -- | -30V~0V, -0.06V step |
| VCOM | -- | 0x0D | -- | -- | 0x0D |
| VPDD | -- | 0x0E | -- | -- | 0x0E |
| VGL_DIS_TH | -- | 0x13 | -- | -- | 0x13 |
| VDD | -- | 0x14 | -- | VDD_SET (0x1E) | 0x14 |

### BackDoor Unlock Quick Reference

| Chip | Step 1 | Step 2 | Step 3 | Step 4 | Step 5 | Time |
|------|--------|--------|--------|--------|--------|------|
| **G8200** | Addr=0x48 | W 0xF0=0x40 | W 0xF0=0x80 | Addr=0x72 | Verify | ~250ms |
| **G8201** | W 0xF0=0xAB | W 0xF0=0xBA | -- | -- | -- | ~100ms |
| **G8202P** | W 0xF0=0xAB | W 0xF0=0xBA | -- | -- | -- | ~100ms |
| **G8202L** | EN_PWR=High | Wait 100ms | W 0x80=0x0A | W 0x81=0xCE | Verify 0x83, EN_PWR=Low | ~150ms |
| **G8203** | W 0xF0=0xAB | W 0xF0=0xBA | -- | -- | -- | ~100ms |

---

## Appendix A: Chinese GUI Walkthrough

This appendix preserves the original Chinese (Traditional) interface documentation for reference.

### GXXXX 介面佈局說明

#### 介面總覽

```
+-----------------------------------------------------------+
|  +=====================================================+  |
|  ||         G-Series Family                           ||  |  <- 頂部橫幅
|  +=====================================================+  |
+------------+----------------------------------------------+
|            |                                              |
|            |  [G8201] [G8203] [G8202P] [G8202L] <- 晶片標籤頁
|            |                                              |
|  +--------+|  +----------------------------------------+ |
|  | 開啟   ||  |                                        | |
|  | 暫存器 ||  |  晶片專屬內容區域                      | |
|  +--------+|  |  (顯示所選晶片的介面)                  | |
|            |  |                                        | |
|  +--------+|  +----------------------------------------+ |
|  | GPIO   ||                                              |
|  | 控制   ||                                              |
|  +--------+|                                              |
|            |                                              |
|  左側      |  主要內容區域                                |
|  導航列    |  (標籤頁式視圖)                              |
|            |                                              |
+------------+----------------------------------------------+
```

#### 介面組成

| 區域 | 說明 |
|------|------|
| **頂部橫幅** | 顯示「G-Series Family」標題，白色背景 |
| **左側導航列** | 深色主題 (#282828)，寬度 200px，包含功能按鈕 |
| **晶片標籤頁** | 水平標籤列，顯示多個晶片（多晶片模式） |
| **主要內容區** | 顯示當前選擇晶片的專屬介面 |

#### 左側導航列按鈕

| 按鈕名稱 | 可見條件 | 功能說明 |
|---------|----------|----------|
| **開啟暫存器** | 多晶片模式 | 開啟當前標籤晶片的暫存器視窗 |
| **GPIO 控制** | BackDoor/Engineering 模式 | 開啟 GPIO 控制面板 |

#### 多晶片模式介面

```
+--- 左側導航列 --+-------------------------------------------+
|                  |                                           |
|  +----------+   |  +--------+ +--------+ +--------+ +----+ |
|  |  開啟    |   |  | G8201  | | G8203  | | G8202P | | .. | |
|  |  暫存器  |   |  +--------+ +--------+ +--------+ +----+ |
|  +----------+   |                                           |
|                  |  +---------------------------------+     |
|  +----------+   |  |                                 |     |
|  |  GPIO    |   |  |  當前標籤頁內容                 |     |
|  |  控制    |   |  |  (此範例為 G8202L)              |     |
|  +----------+   |  |                                 |     |
|                  |  |  * 暫存器標籤                   |     |
|                  |  |  * 測試標籤                     |     |
|                  |  |  * 模式標籤                     |     |
|                  |  |                                 |     |
|                  |  +---------------------------------+     |
+------------------+-------------------------------------------+
```

### 暫存器操作詳細說明

#### 暫存器視窗佈局

```
+--------------- Register View - G8202L ------------------+
|  搜尋: [___________] [magnifier]                        |
|                                                         |
|  +--- 樹狀視圖 ------+  +--- 暫存器詳細資訊 --------+ |
|  | > System          |  | 暫存器: GPIO_CTRL         | |
|  |   > GPIO          |  | 位址: 0x10                | |
|  |     > GPIO_CTRL   |  | 數值: 0x05                | |
|  |   > I2C           |  |                            | |
|  |     > I2C_ADDR    |  | 欄位:                     | |
|  |                   |  | +------------------------+ | |
|  |                   |  | | Enable:    [1] checked | | |
|  |                   |  | | Direction: [0] unchecked| | |
|  |                   |  | +------------------------+ | |
|  |                   |  |                            | |
|  |                   |  | [讀取] [寫入]             | |
|  +-------------------+  +----------------------------+ |
|                                                         |
|  [讀取所有暫存器] [寫入所有暫存器]                      |
+---------------------------------------------------------+
```

#### 樹狀視圖階層

暫存器以三層階層顯示：

1. **周邊（Peripheral）** - 頂層，例如：GPIO、I2C、SPI、System
2. **暫存器（Register）** - 中層，例如：GPIO_CTRL、I2C_ADDR
3. **欄位（Field）** - 底層

**導航操作**：
- 點擊箭頭展開/摺疊
- 雙擊節點切換展開/摺疊
- 右鍵點選 -> 選擇「全部展開」/「全部摺疊」

#### 讀取暫存器

**讀取單一暫存器**：
1. 在樹狀視圖中選擇暫存器
2. 點擊「讀取」按鈕
3. 數值更新顯示

**讀取所有暫存器**：
1. 點擊「讀取所有暫存器」按鈕
2. 所有暫存器數值在樹狀視圖中更新

#### 寫入暫存器

**編輯欄位數值**：

| 欄位類型 | 編輯方式 |
|---------|---------|
| **核取方塊** | 點擊切換（用於 1 位元欄位） |
| **數字調整框** | 點擊箭頭或輸入數值（用於多位元欄位） |
| **文字方塊** | 輸入數值後按 Enter |

**支援的數值格式**：
- 十六進位：`0x1A`
- 十進位：`26`
- 二進位：`0b00011010`

**寫入單一暫存器**：
1. 編輯欄位數值
2. 點擊「寫入」按鈕
3. 數值傳送至硬體

**寫入所有暫存器**：
1. 編輯多個暫存器
2. 點擊「寫入所有暫存器」按鈕
3. 所有修改過的暫存器寫入硬體

#### 進階功能

**自動寫入（Auto Write）**：
- 啟用方式：在右鍵選單勾選「Auto Write」核取方塊
- 行為：編輯欄位後立即寫入（無需點擊「寫入」按鈕）
- 適用場景：即時測試、參數調校

**自動驗證（Auto Verify）**：
- 啟用方式：在右鍵選單勾選「Auto Verify」核取方塊
- 行為：寫入後自動回讀並比對數值
- 結果：綠色 = 數值相符；紅色 = 數值不符
- 注意：必須先啟用「自動寫入」才能使用

#### 右鍵選單

```
+--- 右鍵選單 ---------------------------------+
| R  Read Register                             |
| W  Write Register                            |
| -----------------------------------------    |
| 重置顏色                                     |
| 取消選取                                     |
| 數值格式 >                                   |
|   [ ] Binary                                 |
|   [x] Hex                                    |
|   [ ] Decimal                                |
| 周邊顯示(_P) >     <- BackDoor/Engineering   |
| -----------------------------------------    |
| [ ] 允許編輯唯讀暫存器(_E)                    |
| [ ] 自動寫入(_W)                             |
| [ ] 自動驗證(_V)                             |
| -----------------------------------------    |
| [ ] 顯示資訊面板(_I)                         |
+----------------------------------------------+
```

### 晶片特定功能

#### G8202L 晶片標籤頁結構

```
+------ G8202L 晶片視圖 --------+
|  +----------++-----------+    |
|  | Register || 內容區域  |    |  <- 預設標籤
|  +----------+|           |    |
|  |  Test    ||           |    |
|  +----------+|           |    |
|  | Pattern  ||           |    |
|  +----------++-----------+    |
+-------------------------------+
```

| 標籤名稱 | 說明 | 顯示條件 |
|---------|------|---------|
| **Register** | 標準暫存器樹狀視圖 | 始終顯示 |
| **Test** | Backdoor 控制介面 | BackDoor/Engineering 模式 |
| **Pattern** | 模式產生器 | BackDoor/Engineering 模式 |

**Test 標籤（Backdoor 控制介面）**：

```
+------ Test 標籤 ----------------+
|                                 |
|  Backdoor 狀態:                 |
|  +--------------------+        |
|  |  [  狀態  ]        |        |  <- 徽章：灰/藍/綠/紅
|  +--------------------+        |
|                                 |
|  +--------+                     |
|  |  Enter |                     |  <- 啟動 EN_PWR + I2C 序列
|  +--------+                     |
|                                 |
|  +--------+                     |
|  |  Exit  |                     |  <- 停用 backdoor 模式
|  +--------+                     |
+---------------------------------+
```

**徽章顏色說明**：

| 顏色 | 狀態 |
|------|------|
| **灰色** | 閒置 |
| **藍色** | 進行中 |
| **綠色** | 已進入 |
| **紅色** | 錯誤 |

**Pattern 標籤（模式產生器）**：

```
+---------------- Pattern Generator ----------------------+
|                                                         |
|  [啟動] [停止] [載入 JSON] [儲存 JSON] FW: 0x...       |
|                                                         |
|  +--- 參數設定 ------+  +--- 模式圖示 ------------+   |
|  | 模式: [0-3]       |  |  Mode 0: ||||....       |   |
|  | 頻率: [Hz]        |  |  Mode 1: |.|.|.|.|      |   |
|  | 佔空比: [%]       |  |  Mode 2: ||..||..||     |   |
|  | 延遲 1: [ms]      |  |  Mode 3: ||||||||..     |   |
|  | 延遲 2: [ms]      |  |                         |   |
|  | 脈衝寬度: [us]    |  +-------------------------+   |
|  +--------------------+                                 |
+---------------------------------------------------------+
```

#### G8202P 晶片標籤頁結構

```
+------ G8202P 晶片視圖 --------+
|  +----------++-----------+    |
|  | Register || 內容區域  |    |  <- 預設標籤
|  +----------+|           |    |
|  |  Test    ||           |    |
|  +----------+|           |    |
|  | Controls ||           |    |  <- 始終可見
|  +----------++-----------+    |
+-------------------------------+
```

**Controls 標籤（電壓控制介面）**：

```
+------------- Controls 標籤 --------------------+
|                                                 |
|  +--- 輸出電壓 -----------+                     |
|  | VPOS1:  [5.0] V  [up/dn]                    |
|  | VPOS2:  [3.3] V  [up/dn]                    |
|  | VPOS3:  [1.8] V  [up/dn]                    |
|  | VNEG1: [-5.0] V  [up/dn]                    |
|  | VNEG2: [-3.3] V  [up/dn]                    |
|  | VNEG3: [-1.8] V  [up/dn]                    |
|  |                                              |
|  | [套用] [讀取]                                |
|  +----------------------------                  |
|                                                 |
|  +--- 故障旗標 (BackDoor/Eng) --------+        |
|  | [ ] VPOS1 Fault                     |        |
|  | [ ] VPOS2 Fault                     |        |
|  | [ ] VPOS3 Fault                     |        |
|  +-----------------------------------------+    |
|                                                 |
|  +--- 旁路旗標 (BackDoor/Eng) --------+        |
|  | [ ] Bypass VPOS1                    |        |
|  | [ ] Bypass VPOS2                    |        |
|  | [ ] Bypass VPOS3                    |        |
|  +-----------------------------------------+    |
|                                                 |
|  PG Sel: [Auto] (BackDoor/Eng)                  |
|                                                 |
+-------------------------------------------------+
```

**電壓通道規格**：

| 通道 | 範圍 | 預設值 | 說明 |
|------|------|--------|------|
| **VPOS1** | 0V ~ +12V | +5.0V | 正電壓輸出 1 |
| **VPOS2** | 0V ~ +12V | +3.3V | 正電壓輸出 2 |
| **VPOS3** | 0V ~ +12V | +1.8V | 正電壓輸出 3 |
| **VNEG1** | -12V ~ 0V | -5.0V | 負電壓輸出 1 |
| **VNEG2** | -12V ~ 0V | -3.3V | 負電壓輸出 2 |
| **VNEG3** | -12V ~ 0V | -1.8V | 負電壓輸出 3 |

**自動寫入機制**（2026-02-02 更新）：
- 當連接 I2C 協定時，電壓調整會自動觸發硬體寫入
- 無需手動點擊「套用」按鈕
- 系統自動將 LSB 和 MSB 暫存器數值寫入硬體
- 效能優化：每次調整僅寫入 2 次（相較於舊版的 4 次），減少 50% I2C 匯流排負載

**VDD 設定**（2026-02-12 新功能）：
- 位於 Controls 標籤左側欄位，預設摺疊的 Expander
- **VDD_SET**：VDD 輸出電壓選擇
- **VDD_SEQB**：VDD 序列 B 控制
- **VDD_ENR**：VDD 啟用暫存器
- 來源暫存器：0x1E (CONTROL3)

#### G8201 / G8203 晶片功能

G8201 和 G8203 共享相同的暫存器佈局和 Controls 標籤介面。與 G8202P 相同的三個標籤：Register、Test、Controls。

**額外電壓控制**（相較於 G8202P）：

| 通道 | 範圍 | 步進 | 說明 |
|------|------|------|------|
| **VGH** | 0V ~ +30V | 0.06V | 高壓閘極正電壓 |
| **VGL** | -30V ~ 0V | -0.06V | 高壓閘極負電壓 |

注意：VGH/VGL 使用 1-bit LSB（其他電壓使用 2-bit），產生 512 個電壓步階（而非 1024）。

**暫存器差異比較**：

| 功能 | G8202P | G8201/G8203 |
|------|--------|-------------|
| 電壓通道 | 6 (VPOS/VNEG) | 8 (+VGH/VGL) |
| 故障暫存器 | 0x2A, 0x2B | 0x22, 0x23 |
| 旁路暫存器 | 0x24, 0x25 | 0x1E, 0x1F |
| VPOS1 位址 | 0x03/0x04 | 0x01/0x02 |
| I2C 位址 | 0x48 | 0x48（相同） |

**電壓變數清單**：
- VCOM (0x0D)
- VPDD (0x0E)
- VGL_DIS_TH (0x13)
- VDD (0x14)

### 顏色編碼說明

| 顏色 | 意義 |
|------|------|
| **黑色** | 預設值，未變更 |
| **藍色** | 已修改，尚未寫入 |
| **綠色** | 寫入成功且驗證通過 |
| **紅色** | 錯誤或驗證失敗 |
| **黃色** | 最近變更 |

#### GPIO 控制面板

```
+------------- GPIO 控制面板 -------------------+
|                                                |
|  +--- PA4 (ENA) 控制 -------+                  |
|  | [x] PA4 (ENA) Enable      |                  |
|  +----------------------------+                  |
|                                                |
|  +--- 循環控制 --------------------------+     |
|  | [x] 重複                              |     |
|  | 高電位時間: [100] ms                  |     |
|  | 低電位時間: [100] ms                  |     |
|  | +--------+  +--------+               |     |
|  | | > 執行 |  | # 停止 |               |     |
|  | +--------+  +--------+               |     |
|  +----------------------------------------+     |
|                                                |
|  +--- PEN 控制 --------------------------+     |
|  | [x] 啟用 PEN 控制                     |     |
|  | TD1: [50] ms                           |     |
|  | TD2: [50] ms                           |     |
|  +----------------------------------------+     |
|                                                |
|  狀態: 執行中 (循環 15/inf)                    |
+------------------------------------------------+
```

**PA4 (ENA) 控制**：
- 勾選（[x]）：PA4 接腳設為 HIGH
- 未勾選（[ ]）：PA4 接腳設為 LOW

**循環控制時序參數**：

| 參數 | 說明 | 範圍 | 預設值 |
|------|------|------|--------|
| **高電位時間** | 接腳維持 HIGH 的時間 | 0-10000 ms | 100 ms |
| **低電位時間** | 接腳維持 LOW 的時間 | 0-10000 ms | 100 ms |

**PEN 控制**：
- 啟用 PEN 控制：啟用 PEN 信號控制
- TD1：延遲時間 1（預設 50 ms）
- TD2：延遲時間 2（預設 50 ms）

---

## Version History

This document consolidates version histories from all source documents.

### Consolidated Document

| Date | Version | Changes |
|------|---------|---------|
| 2026-02-13 | 1.0 | Initial consolidated document merging 4 source documents |

### Source Document: GXXXX_USER_OPERATION_GUIDE.md

| Date | Version | Changes |
|------|---------|---------|
| 2026-02-13 | 3.0 | Added G8201/G8203 support, I2C address override, editable toolbar address, VDD settings, build configurations, address persistence |
| 2026-02-02 | 2.0 | Split from comprehensive guide, added AutoWrite details, enhanced synchronization explanation |
| 2026-01-25 | 1.0 | Initial combined documentation |

### Source Document: GXXXX_USER_MODE_OPERATIONS.md

| Date | Version | Changes |
|------|---------|---------|
| 2026-02-13 | 2.0 | Added G8201/G8203 chips, I2C address override, editable toolbar address, build configurations |
| 2026-02-03 | 1.0 | Initial User Mode focused document |

### Source Document: GXXXX_BACKDOOR_MODE_OPERATIONS.md

| Date | Version | Changes |
|------|---------|---------|
| 2026-02-13 | 2.0 | Added G8201/G8203 BackDoor sequences, I2C address override, multi-chip considerations |
| 2026-02-03 | 1.0 | Initial BackDoor Mode focused document |

### Source Document: GXXXX_USER_MANUAL_ZH.md

| Date | Version | Changes |
|------|---------|---------|
| 2026-02-13 | 4.0.0 | Added G8201/G8203 chip features, I2C address override, VDD settings |

---

## Related Documentation

### Architecture and Implementation

- **[GXXXX_DEVELOPER_GUIDE.md](GXXXX_DEVELOPER_GUIDE.md)** -- Architecture, implementation details, code patterns, and BackDoor technical documentation

### Project Documentation

- **[CLAUDE.md](../../CLAUDE.md)** -- Project architecture and development guidelines
- **[README.md](../../README.md)** -- Project overview and getting started

### Technical Guides

- **[CHIP_DEFINITION_GUIDE.md](../CHIP_DEFINITION_GUIDE.md)** -- Chip JSON schema and tag usage
- **[TROUBLESHOOTING_GUIDE.md](../TROUBLESHOOTING_GUIDE.md)** -- Comprehensive troubleshooting

### Original Source Documents (consolidated into this guide, now deleted)

- `GXXXX_USER_OPERATION_GUIDE.md` -- Multi-chip operation walkthrough (deleted)
- `GXXXX_USER_MODE_OPERATIONS.md` -- User Mode features (deleted)
- `GXXXX_BACKDOOR_MODE_OPERATIONS.md` -- BackDoor Mode operations (deleted)
- `GXXXX_USER_MANUAL_ZH.md` -- GUI walkthrough in Chinese (deleted)

---

Version: 1.0 / Last Updated: 2026-02-13
