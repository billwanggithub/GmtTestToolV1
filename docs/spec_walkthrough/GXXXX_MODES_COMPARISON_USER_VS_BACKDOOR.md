# GXXXX Multi-Chip Operation Modes: User Mode vs BackDoor Mode

**Version**: 4.0
**Last Updated**: 2026-02-03
**Target Audience**: Test Engineers, Operators, Users
**Scope**: GXXXX Family Multi-Chip View Operations Only

---

## 📑 Table of Contents

1. [Overview](#overview)
2. [User Mode](#user-mode)
   - [Mode Definition](#user-mode-definition)
   - [Available Features](#user-mode-available-features)
   - [Register Access](#user-mode-register-access)
   - [Available Menus](#user-mode-available-menus)
   - [Multi-Chip View](#multi-chip-view-in-user-mode)
   - [Use Cases](#user-mode-use-cases)
   - [Best Practices](#user-mode-best-practices)
3. [BackDoor Mode](#backdoor-mode)
   - [Mode Definition](#backdoor-mode-definition)
   - [What's New in BackDoor Mode](#whats-new-in-backdoor-mode)
   - [Register Access](#backdoor-mode-register-access)
   - [Available Menus](#backdoor-mode-available-menus)
   - [Multi-Chip View](#multi-chip-view-in-backdoor-mode)
   - [Entering BackDoor Mode](#entering-backdoor-mode)
   - [Exiting BackDoor Mode](#exiting-backdoor-mode)
   - [Use Cases](#backdoor-mode-use-cases)
   - [Security Considerations](#backdoor-mode-security-considerations)
   - [Best Practices](#backdoor-mode-best-practices)
4. [Quick Comparison Table](#quick-comparison-table)
5. [Troubleshooting](#troubleshooting)
6. [Related Documentation](#related-documentation)

---

## Overview

The GmtTestTool application supports three operation modes for GXXXX family chips:
- **User Mode** (一般使用者模式) - Standard production mode
- **BackDoor Mode** (後門模式) - Advanced engineering mode
- **Engineering Mode** (工程模式) - *Not covered in this document*

This document focuses exclusively on **GXXXX family multi-chip view operations**, comparing User Mode and BackDoor Mode.

**GXXXX Supported Chips**:
- G8200
- G8202L
- G8202P
- Any other chips defined in `chips/GXXXX.json`

**Document Structure**:
- **Section 2**: User Mode - What you can do in standard mode
- **Section 3**: BackDoor Mode - Additional features unlocked for engineering
- **Section 4**: Quick comparison table

**Multi-Chip View**: GXXXX family supports displaying multiple chips simultaneously in tabbed interface, with each chip having independent register sets and synchronized views.

---

# User Mode

## User Mode Definition

**Purpose**: Standard operating mode for end users and production environments.

**Mode Indicator**: Status bar shows "User Mode" or "General" in normal text color

**Characteristics**:
- ✅ Safe for production use
- ✅ Access to general-purpose registers
- ✅ Basic test functionality (I2C Test, GPIO Test)
- ✅ Multi-chip view fully functional
- ✅ Prevents accidental modification of critical chip configuration
- ✅ Default mode on application startup

---

## User Mode Available Features

### Register Operations

What you can do with registers in User Mode:

- ✅ **Read general-purpose registers** - View current chip state
- ✅ **Write to read-write registers** - Modify configurable parameters
- ✅ **View register bit fields** - See individual field values
- ✅ **Monitor register value changes** - Track register modifications
- ✅ **Export/import register configurations** - Save and load chip configurations
- ✅ **Multi-chip register view** - Each chip in separate tab
- ✅ **Register window synchronization** - Tab ↔ Window real-time sync

---

### Test Functions

Available test menus in User Mode:

- ✅ **I2C Test** - Test I2C communication with chips
  - Verify device connectivity
  - Read/write individual registers via I2C
  - Test different I2C clock speeds

- ✅ **GPIO Test** - Control and monitor GPIO pins
  - Set pin directions (input/output)
  - Read pin states
  - Write pin values

---

## User Mode Register Access

### Visible Registers

**Register Tree Structure** (Example for single chip):
```
📁 Peripheral: General
  ├─ 📄 TMST (0x00) - Temperature Sensor
  ├─ 📄 VPOS (0x01) - Positive Voltage Control
  ├─ 📄 VNEG (0x02) - Negative Voltage Control
  ├─ 📄 VCOM (0x03) - Common Voltage
  └─ 📄 ... (other general registers)
```

---

### Register Visibility by Chip

#### G8200 Chip (User Mode)

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00 | TMST | Read-Only | Temperature Sensor |
| 0x01 | VPOS | Read-Write | Positive Voltage Control |
| 0x02 | VNEG | Read-Write | Negative Voltage Control |
| 0x03 | VCOM | Read-Write | Common Voltage |
| ... | ... | ... | ... |

**Total Visible**: ~15 general registers

---

#### G8202L Chip (User Mode)

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00-0x7F | General Registers | Various | Standard chip configuration |

**Total Visible**: ~128 general registers

---

#### G8202P Chip (User Mode)

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00-0xEF | General Registers | Various | Standard chip configuration |

**Total Visible**: ~240 general registers

---

## User Mode Available Menus

### Main Menu Structure

```
File
├─ Load Configuration
├─ Save Configuration
└─ Exit

View
├─ Console Window
└─ (Other views)

Tests
├─ I2C Test
└─ GPIO Test
```

---

## Multi-Chip View in User Mode

### Configuration

**Enable Multi-Chip Mode** (`appsettings.json`):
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

**Result**: Two tabs displayed - one for G8202P, one for G8202L, each with independent register sets.

---

### Multi-Chip View Structure

```
┌─────────────────────────────────────────────────────────┐
│  Main Window - GXXXX Multi-Chip View                    │
├─────────────────────────────────────────────────────────┤
│                                                          │
│  ┌──────────┐  ┌──────────┐                            │
│  │ G8202P ✓ │  │ G8202L   │  ← Chip Tabs               │
│  └──────────┘  └──────────┘                            │
│                                                          │
│  ┌───────────────────────────────────────────────┐     │
│  │ G8202P Register View                          │     │
│  │ ┌─────────────────────────────────────────┐   │     │
│  │ │ 📁 Peripheral: General                  │   │     │
│  │ │   ├─ TMST (0x00)                        │   │     │
│  │ │   ├─ VPOS (0x01)                        │   │     │
│  │ │   └─ VNEG (0x02)                        │   │     │
│  │ └─────────────────────────────────────────┘   │     │
│  │                                               │     │
│  │ [Open Register] ← Opens synchronized window  │     │
│  └───────────────────────────────────────────────┘     │
│                                                          │
└─────────────────────────────────────────────────────────┘
```

---

### Register View Synchronization

**Tab and Window Synchronization**:
- Each chip tab contains an embedded register view
- "Open Register" button opens a synchronized register window
- Tab and window share the **exact same RegisterViewViewModel instance**
- Changes in tab appear instantly in window and vice versa

**Example Workflow**:
1. Select G8202P tab
2. Click "Open Register" button
3. Register window opens showing G8202P registers
4. Change register value in tab → window updates instantly
5. Change register value in window → tab updates instantly
6. Close window → tab view remains functional

**Technical Details**:
- Zero-latency synchronization via shared ViewModel
- Both views observe same observable properties
- WPF `INotifyPropertyChanged` mechanism
- No polling or message passing required

---

### Tab Switching Behavior

**When Switching Between Chip Tabs**:

1. **Active RegisterView Switch**: Application switches to selected chip's RegisterViewViewModel
2. **I2C Address Synchronization**: Selected chip's I2C address is synchronized to I2C Test View
3. **CRC Update**: CRC value recalculated for selected chip
4. **Logging**: Tab switch event logged with chip name and I2C address

**Example Log**:
```
[MultiChipView] Switched to tab: G8202P (I2C Address: 0x58)
[MultiChipView] Active RegisterView CRC: 0x1234 (File: 0x1234)
```

**Important**: Each chip maintains its own register state throughout application lifecycle. Switching tabs does NOT reload data.

---

## User Mode Use Cases

### 1. Multi-Chip Production Testing

**Scenario**: Factory testing multiple GXXXX chips on same board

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
- Safe for production environment

---

### 2. Multi-Chip Quality Control

**Scenario**: QC verification of multiple chip variants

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

---

### 3. Multi-Chip Troubleshooting

**Scenario**: Diagnosing issues across multiple chips

**Workflow**:
1. Open register windows for both chips
2. Compare register values side-by-side
3. Use I2C Test to verify communication with each
4. Identify differences in chip behavior
5. Provide recommendations based on findings

**Benefits**:
- Side-by-side register comparison
- Independent register window per chip
- Real-time synchronization between tab and window
- Safe diagnostic tools available

---

## User Mode Best Practices

### Do's ✅

1. **Use Multi-Chip View Effectively**
   - Configure only chips you're actively testing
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
   - Avoid experimental modifications
   - Report unexpected behavior per chip
   - Use I2C Test to verify communication before operations

4. **Document Activities**
   - Log test results per chip
   - Record any anomalies with chip identification
   - Note chip tab configuration used
   - Maintain audit trail

---

### Don'ts ❌

1. **Don't Attempt Unauthorized Operations**
   - Don't try to access features beyond User Mode capabilities
   - Don't attempt to bypass mode restrictions
   - Don't experiment with unknown configurations

2. **Don't Confuse Multi-Chip State**
   - Don't assume all chips have same register values
   - Don't apply configuration from one chip to another blindly
   - Don't forget which chip tab is currently active
   - Don't ignore chip-specific I2C addresses

---

# BackDoor Mode

## BackDoor Mode Definition

**Purpose**: Advanced mode for engineers and technicians requiring full chip access for debugging, characterization, and development.

**Mode Indicator**: Status bar shows "BackDoor" in **blue** color

**Characteristics**:
- ✅ Access to **all registers** (general + backdoor)
- ✅ Same test menus as User Mode (I2C Test, GPIO Test)
- ✅ Ability to modify hidden chip configuration
- ⚠️ Requires chip-specific unlock sequence via I2C
- ⚠️ Should be used with caution (can alter chip behavior)
- ⚠️ Not persistent (returns to User Mode after application restart)
- ✅ Multi-chip view fully functional (can unlock backdoor per chip independently)

**Important**: For GXXXX chips, BackDoor Mode provides **register access** but NOT additional menu items. Advanced menus (UART Tests, PWM Test, Security Tools) require Engineering Mode.

---

## What's New in BackDoor Mode

BackDoor Mode unlocks additional capabilities beyond User Mode:

### Additional Register Access

**Newly Accessible**:
- ✅ **Backdoor Peripheral Groups** - Special register sections now visible
- ✅ **Unlock Control Registers** - Registers for entering/exiting BackDoor Mode
- ✅ **Hidden Configuration Registers** - Calibration and diagnostic registers
- ✅ **Chip-Specific Backdoor Registers**:
  - G8200: Register 0xF0 (UNLOCK_REG)
  - G8202P: Register 0xF0 (UNLOCK_REG)
  - G8202L: Registers 0x80, 0x81, 0x83 (BACKDOOR_SEQ1, SEQ2, VERIFY)

### Advanced Operations

**What You Can Now Do**:
- ✅ Read all chip registers including backdoor
- ✅ Write to all read-write registers including backdoor
- ✅ View complete register map
- ✅ Modify chip calibration values
- ✅ Access diagnostic registers
- ✅ Test chip behavior with different hidden configurations
- ✅ Debug chip internals
- ✅ Perform factory calibration

---

## BackDoor Mode Register Access

### Visible Registers

**Register Tree Structure** (Example - BackDoor Mode):
```
📁 Peripheral: General
  ├─ 📄 TMST (0x00) - Temperature Sensor
  ├─ 📄 VPOS (0x01) - Positive Voltage Control
  ├─ 📄 VNEG (0x02) - Negative Voltage Control
  ├─ 📄 VCOM (0x03) - Common Voltage
  └─ 📄 ... (other general registers)

📁 Peripheral: BackDoor ✨ [NOW VISIBLE]
  ├─ 📄 UNLOCK_REG (0xF0) - BackDoor Unlock Control
  ├─ 📄 BACKDOOR_SEQ1 (0x80) - Unlock Sequence 1
  ├─ 📄 BACKDOOR_SEQ2 (0x81) - Unlock Sequence 2
  └─ 📄 BACKDOOR_VERIFY (0x83) - Verification Register
```

---

### Register Visibility by Chip

#### G8200 Chip (BackDoor Mode)

| Register Address | Name | Access | Visible | Status |
|-----------------|------|--------|---------|--------|
| 0x00 | TMST | Read-Only | ✅ | (Same as User Mode) |
| 0x01 | VPOS | Read-Write | ✅ | (Same as User Mode) |
| 0x02 | VNEG | Read-Write | ✅ | (Same as User Mode) |
| 0x03 | VCOM | Read-Write | ✅ | (Same as User Mode) |
| ... | ... | ... | ✅ | (Same as User Mode) |
| 0xF0 | UNLOCK_REG | Write-Only | ✅ | ✨ **NEW in BackDoor** |

**Total Visible**: ~16 registers (general + backdoor)
**Newly Unlocked**: 1 backdoor register (0xF0)

---

#### G8202L Chip (BackDoor Mode)

| Register Address | Name | Access | Visible | Status |
|-----------------|------|--------|---------|--------|
| 0x00-0x7F | General Registers | Various | ✅ | (Same as User Mode) |
| 0x80 | BACKDOOR_SEQ1 | Write-Only | ✅ | ✨ **NEW in BackDoor** |
| 0x81 | BACKDOOR_SEQ2 | Write-Only | ✅ | ✨ **NEW in BackDoor** |
| 0x83 | BACKDOOR_VERIFY | Read-Write | ✅ | ✨ **NEW in BackDoor** |

**Total Visible**: ~131 registers (general + backdoor)
**Newly Unlocked**: 3 backdoor registers (0x80, 0x81, 0x83)

---

#### G8202P Chip (BackDoor Mode)

| Register Address | Name | Access | Visible | Status |
|-----------------|------|--------|---------|--------|
| 0x00-0xEF | General Registers | Various | ✅ | (Same as User Mode) |
| 0xF0 | UNLOCK_REG | Write-Only | ✅ | ✨ **NEW in BackDoor** |

**Total Visible**: ~241 registers (general + backdoor)
**Newly Unlocked**: 1 backdoor register (0xF0)

---

## BackDoor Mode Available Menus

### Main Menu Structure (BackDoor Mode)

```
File
├─ Load Configuration
├─ Save Configuration
└─ Exit

View
├─ Console Window
└─ (Other views)

Tests (Same as User Mode for GXXXX)
├─ I2C Test
└─ GPIO Test
```

**Important**: For GXXXX chips, BackDoor Mode does **NOT** add new menu items. The following menus remain unavailable and require Engineering Mode:
- Load Register Definition
- Security Tools
- View & Edit
- UART Tests
- PWM Test

**Menu Visibility Logic** (`MainViewModel.cs`):
```csharp
// GXXXX-specific menu control
public bool ShowGxxxxEngineeringMenu => IsEngineeringMode && IsGxxxxChipSelected;

// UART and PWM tests require Engineering Mode for GXXXX
public bool ShowUartTests => IsGxxxxChipSelected
    ? ShowGxxxxEngineeringMenu  // GXXXX: Engineering Mode required
    : IsBackDoorOrEngineeringMode; // Other chips: BackDoor Mode OK

public bool ShowPwmTest => IsGxxxxChipSelected
    ? ShowGxxxxEngineeringMenu  // GXXXX: Engineering Mode required
    : IsBackDoorOrEngineeringMode; // Other chips: BackDoor Mode OK
```

---

## Multi-Chip View in BackDoor Mode

### Multi-Chip BackDoor Unlock

**Important**: In multi-chip mode, each chip must be unlocked **independently** using its chip-specific unlock sequence.

**Example Scenario**: Testing G8202P and G8202L simultaneously

```
Step 1: Configure Multi-Chip Mode
  └─ appsettings.json: "chipNames": ["G8202P", "G8202L"]

Step 2: Application Startup
  ├─ G8202P tab: User Mode (general registers only)
  └─ G8202L tab: User Mode (general registers only)

Step 3: Unlock G8202P (using G8202P unlock sequence)
  ├─ Switch to G8202P tab
  ├─ Execute unlock: 0xF0: 0xAB → 0xBA
  └─ G8202P tab: BackDoor Mode (all registers visible)
       G8202L tab: Still User Mode (general registers only)

Step 4: Unlock G8202L (using G8202L unlock sequence)
  ├─ Switch to G8202L tab
  ├─ Execute unlock: EN_PWR High → 0x80: 0x0A, 0x81: 0xCE → Verify 0x83 → EN_PWR Low
  └─ G8202P tab: BackDoor Mode
       G8202L tab: BackDoor Mode

Result: Both chips in BackDoor Mode independently
```

---

### Multi-Chip View Structure (BackDoor Mode)

```
┌─────────────────────────────────────────────────────────┐
│  Main Window - GXXXX Multi-Chip View (BackDoor Mode)    │
├─────────────────────────────────────────────────────────┤
│  Status Bar: "BackDoor" (Blue) ← Mode applies globally  │
│                                                          │
│  ┌──────────┐  ┌──────────┐                            │
│  │ G8202P ✓ │  │ G8202L   │  ← Both unlocked           │
│  └──────────┘  └──────────┘                            │
│                                                          │
│  ┌───────────────────────────────────────────────┐     │
│  │ G8202P Register View (BackDoor Mode)          │     │
│  │ ┌─────────────────────────────────────────┐   │     │
│  │ │ 📁 Peripheral: General                  │   │     │
│  │ │   ├─ TMST (0x00)                        │   │     │
│  │ │   ├─ VPOS (0x01)                        │   │     │
│  │ │   └─ VNEG (0x02)                        │   │     │
│  │ │                                          │   │     │
│  │ │ 📁 Peripheral: BackDoor ✨ [VISIBLE]    │   │     │
│  │ │   └─ UNLOCK_REG (0xF0) ← Now visible    │   │     │
│  │ └─────────────────────────────────────────┘   │     │
│  │                                               │     │
│  │ [Open Register] ← Opens synchronized window  │     │
│  └───────────────────────────────────────────────┘     │
│                                                          │
└─────────────────────────────────────────────────────────┘
```

**Key Differences from User Mode**:
- Backdoor peripheral group now visible in each chip tab
- Each chip shows its chip-specific backdoor registers
- G8202P shows 0xF0 (UNLOCK_REG)
- G8202L shows 0x80, 0x81, 0x83 (BACKDOOR_SEQ1, SEQ2, VERIFY)
- Status bar shows "BackDoor" in blue

---

### Independent Chip Unlock Status

**Scenario**: Mixed mode states in multi-chip view

```
Configuration: ["G8202P", "G8202L", "G8200"]

Chip States:
├─ G8202P: BackDoor Mode ✅ (unlocked)
├─ G8202L: User Mode ⭕ (not unlocked)
└─ G8200:  BackDoor Mode ✅ (unlocked)

Result:
├─ G8202P tab: Backdoor registers visible (0xF0)
├─ G8202L tab: Backdoor registers hidden (0x80, 0x81, 0x83)
└─ G8200 tab:  Backdoor registers visible (0xF0)
```

**Important**: Each chip maintains independent BackDoor unlock state. Application mode indicator shows "BackDoor" globally, but each chip's register visibility depends on its individual unlock status.

---

## Entering BackDoor Mode

BackDoor Mode requires a **chip-specific unlock sequence** to be sent via I2C. Each GXXXX chip has a unique unlock procedure.

**Prerequisites**:
- I2C communication must be active
- Correct chip must be selected (or correct chip tab in multi-chip view)
- Hardware connection must be stable

**Multi-Chip Consideration**: In multi-chip view, switch to the desired chip tab before executing unlock sequence.

---

### G8200 Chip - Enter BackDoor Mode

**I2C Address Requirements**:
- General Mode Address: **0x48** (7-bit)
- BackDoor Mode Address: **0x72** (7-bit)

**Unlock Sequence**:
1. Set I2C address to general mode (0x48)
2. Write `0x40` to register `0xF0`
3. Write `0x80` to register `0xF0`
4. Switch I2C address to backdoor mode (0x72)
5. Verify device responds at backdoor address

**Expected Result**:
- Status bar shows "BackDoor" in **blue**
- G8200 tab: Backdoor peripheral group appears in register tree
- G8200 tab: Register 0xF0 becomes visible
- Other chip tabs: Unchanged (remain in their current state)

**Execution Time**: ~250ms (includes verification steps)

**Detailed Flow**:
```
User Mode (Address: 0x48)
    ↓ Write 0x40 → 0xF0
    ↓ Write 0x80 → 0xF0
    ↓ Switch Address → 0x72
BackDoor Mode (Address: 0x72)
```

---

### G8202P Chip - Enter BackDoor Mode

**I2C Address Requirements**:
- Fixed Address: **0x48** (7-bit)
- No address switching required

**Unlock Sequence**:
1. Set I2C address to 0x48 (if not already set)
2. Write `0xAB` to register `0xF0`
3. Write `0xBA` to register `0xF0`

**Expected Result**:
- Status bar shows "BackDoor" in **blue**
- G8202P tab: Register 0xF0 becomes visible
- G8202P tab: Backdoor peripheral group appears
- Other chip tabs: Unchanged

**Execution Time**: ~100ms (simplest unlock sequence)

**Detailed Flow**:
```
User Mode (Address: 0x48)
    ↓ Write 0xAB → 0xF0
    ↓ Write 0xBA → 0xF0
BackDoor Mode (Address: 0x48, same)
```

**Advantage**: Simplest unlock sequence for GXXXX family - only 2 register writes, no address switching.

---

### G8202L Chip - Enter BackDoor Mode

**I2C Address Requirements**:
- Fixed Address: **0x72** (7-bit)

**GPIO Requirements**:
- EN_PWR pin control (Port 1, Pin 2)
- Requires MCU service for GPIO control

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

**Expected Result**:
- Status bar shows "BackDoor" in **blue**
- G8202L tab: Registers 0x80, 0x81, 0x83 become visible
- G8202L tab: Backdoor peripheral group appears
- Other chip tabs: Unchanged

**Execution Time**: ~150ms (includes HV mode switching and verification)

**Detailed Flow**:
```
User Mode (5V Mode)
    ↓ EN_PWR = High (HV Mode ON)
    ↓ Write 0x0A → 0x80
    ↓ Write 0xCE → 0x81
    ↓ Verify 0x83 Read/Write
    ↓ EN_PWR = Low (HV Mode OFF)
BackDoor Mode (5V Mode, backdoor unlocked)
```

**Critical Safety**:
- **Always** use `try...finally` pattern to ensure EN_PWR returns to Low
- Prolonged HV mode can damage the chip
- Minimize time in HV mode

**Code Pattern**:
```csharp
try
{
    // Enable HV mode
    await SetGpioPinAsync(EN_PWR, High);
    await Task.Delay(100);

    // Unlock sequence
    await WriteRegisterAsync(0x80, 0x0A);
    await WriteRegisterAsync(0x81, 0xCE);

    // Verify
    await VerifyRegister0x83();
}
finally
{
    // CRITICAL: Always disable HV mode
    await SetGpioPinAsync(EN_PWR, Low);
}
```

---

### Unlock Sequence Comparison

| Chip | Unlock Registers | I2C Address Switch | GPIO Required | Verification | Complexity | Time |
|------|-----------------|-------------------|---------------|--------------|------------|------|
| **G8200** | 0xF0: 0x40 → 0x80 | ✅ Yes (0x48 → 0x72) | ❌ No | ✅ Yes | High | ~250ms |
| **G8202P** | 0xF0: 0xAB → 0xBA | ❌ No (fixed 0x48) | ❌ No | ❌ No | **Low** | ~100ms |
| **G8202L** | 0x80: 0x0A, 0x81: 0xCE | ❌ No (fixed 0x72) | ✅ Yes (EN_PWR) | ✅ Yes | High | ~150ms |

**Simplest**: G8202P (only 2 writes)
**Most Complex**: G8200 and G8202L (require verification and additional steps)

---

## Exiting BackDoor Mode

Each chip has a corresponding exit sequence to return to User Mode (General Mode).

**Multi-Chip Consideration**: In multi-chip view, you can exit BackDoor Mode for individual chips or all chips. Each chip must use its chip-specific exit sequence.

---

### G8200 Chip - Exit BackDoor Mode

**Exit Sequence**:
1. Verify device is in backdoor mode (address 0x72)
2. Write `0x00` to register `0xF0` (using backdoor address)
3. Wait 100ms for chip to process exit command
4. Switch I2C address back to general address (0x48)
5. Verify device responds at general address

**Expected Result**:
- Status bar shows "General" in **green** (if all chips exited)
- G8200 tab: Backdoor peripheral group disappears from register tree
- G8200 tab: Register 0xF0 becomes hidden again
- Other chip tabs: Unchanged

**Execution Time**: ~450ms

---

### G8202P Chip - Exit BackDoor Mode

**Exit Sequence**:
1. Write `0x00` to register `0xF0`

**Expected Result**:
- Status bar shows "General" in **green** (if all chips exited)
- G8202P tab: Register 0xF0 becomes hidden
- G8202P tab: Backdoor peripheral group disappears
- Other chip tabs: Unchanged

**Execution Time**: ~50ms (simplest exit)

**Advantage**: Single register write - simplest and fastest exit procedure.

---

### G8202L Chip - Exit BackDoor Mode

**Exit Sequence**:
1. (Optional) Write `0x00` to register `0x80` to clear unlock sequence
2. (Optional) Write `0x00` to register `0x81` to clear unlock sequence
3. Set EN_PWR GPIO pin to **Low** (disable HV mode) - **CRITICAL STEP**

**Expected Result**:
- Status bar shows "General" in **green** (if all chips exited)
- G8202L tab: Registers 0x80, 0x81, 0x83 become hidden
- G8202L tab: Backdoor peripheral group disappears
- Other chip tabs: Unchanged

**Execution Time**: ~51ms

**Critical Note**:
- Setting EN_PWR to Low is the **primary exit mechanism**
- Register writes are optional (mainly for symmetry with enter sequence)

**Safety Pattern**:
```csharp
try
{
    // Clear unlock sequence (optional)
    await WriteRegisterAsync(0x80, 0x00);
    await WriteRegisterAsync(0x81, 0x00);
}
finally
{
    // CRITICAL: Always ensure HV mode is disabled
    await SetGpioPinAsync(EN_PWR, Low);
}
```

---

### Exit Sequence Comparison

| Chip | Exit Command | I2C Address Switch | GPIO Required | Complexity | Time |
|------|-------------|-------------------|---------------|------------|------|
| **G8200** | 0xF0: 0x00 | ✅ Yes (0x72 → 0x48) | ❌ No | High | ~450ms |
| **G8202P** | 0xF0: 0x00 | ❌ No | ❌ No | **Low** | ~50ms |
| **G8202L** | EN_PWR = Low | ❌ No | ✅ Yes | Medium | ~51ms |

**Simplest**: G8202P (single write)
**Fastest**: G8202P (~50ms)

---

## BackDoor Mode Use Cases

### 1. Multi-Chip Advanced Debugging

**Scenario**: Debugging multiple GXXXX chips simultaneously, requires access to backdoor registers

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

---

### 2. Multi-Chip Characterization

**Scenario**: Engineering team characterizing multiple chip variants simultaneously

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

---

### 3. Multi-Chip Factory Calibration

**Scenario**: Calibrating multiple chips on same board before shipment

**Workflow**:
1. Configure multi-chip mode with all on-board chips
2. Enter BackDoor Mode for each chip requiring calibration
3. Access calibration registers for each chip
4. Measure chip outputs (voltage, timing, etc.)
5. Write chip-specific calibration values to backdoor registers
6. Verify each chip meets specification
7. Exit BackDoor Mode for all chips

**Benefits**:
- Calibrate multiple chips without reconfiguration
- Independent calibration per chip
- Access to chip-specific calibration registers

---

## BackDoor Mode Security Considerations

### Why Unlock Sequence is Required

**Security Reasons**:

1. **Prevents Accidental Modification**
   - Users cannot enter BackDoor Mode accidentally
   - Requires deliberate action and technical knowledge
   - Protects against unintentional chip damage
   - Multi-chip view: Must unlock each chip individually

2. **Production Safety**
   - Production environments default to safe User Mode
   - BackDoor Mode cannot be entered without I2C command sequence
   - Ensures quality control processes remain safe

3. **Access Control**
   - Only authorized personnel with technical knowledge can access
   - Unlock sequences are chip-specific and not immediately obvious
   - Acts as basic authentication mechanism

4. **Audit Trail**
   - Mode switches can be logged for compliance
   - Backdoor operations are traceable per chip
   - Supports quality assurance processes

---

### G8202L HV Mode Risks

⚠️ **CRITICAL SAFETY WARNING**

**Risk**: G8202L BackDoor Mode requires **HV (High Voltage) mode** via GPIO control

**Potential Dangers**:
- ⚠️ Prolonged HV mode can **damage the chip permanently**
- ⚠️ Excessive heat generation during HV mode
- ⚠️ Reduced chip lifespan if HV mode used excessively
- ⚠️ Potential chip failure if EN_PWR not returned to Low

**Multi-Chip Consideration**: If testing multiple G8202L chips, ensure each chip's HV mode duration is minimized independently.

**Mitigation Strategies**:

1. **Always Use try...finally**
   ```csharp
   try
   {
       await SetGpioPinAsync(EN_PWR, High);
       // Backdoor operations
   }
   finally
   {
       // CRITICAL: Always execute
       await SetGpioPinAsync(EN_PWR, Low);
   }
   ```

2. **Minimize HV Mode Time**
   - Complete backdoor operations as quickly as possible
   - Don't leave chip in HV mode while idle
   - Exit BackDoor Mode immediately after completing work
   - In multi-chip view: Don't unlock all G8202L chips simultaneously

3. **Monitor Chip Temperature**
   - Check chip temperature during extended HV mode operations
   - Abort if chip becomes excessively hot
   - Allow cooling time between HV mode sessions

4. **Implement Timeout Protection**
   - Add maximum time limit for HV mode (e.g., 5 seconds)
   - Automatically disable HV mode if timeout expires

---

## BackDoor Mode Best Practices

### Do's ✅

1. **Enter BackDoor Mode Deliberately**
   - Have a specific purpose before entering
   - Know which chip(s) and which registers you need to access
   - Plan your operations in advance
   - Multi-chip: Document which chips require unlock

2. **Document All Changes**
   - Log which registers you modify per chip
   - Record original and new values with chip identification
   - Document the reason for each change
   - Maintain engineering notebook with chip context

3. **Verify Chip State**
   - Check chip status before entering BackDoor Mode
   - Verify unlock was successful (check status bar and register tree)
   - Test basic functionality after modifications per chip
   - Confirm each chip is in expected state

4. **Exit Properly**
   - Always exit BackDoor Mode when finished
   - Verify exit was successful per chip
   - Confirm backdoor registers are hidden again
   - Test chip functionality in User Mode

5. **Minimize Risk (G8202L)**
   - Use HV mode for shortest time possible
   - Monitor chip temperature
   - Use try...finally for EN_PWR control
   - Test on sample chips first
   - Multi-chip: Don't unlock multiple G8202L chips simultaneously

6. **Use Multi-Chip View Efficiently**
   - Only unlock chips that need backdoor access
   - Exit backdoor for chips no longer needing advanced access
   - Use register windows for side-by-side comparison

---

### Don'ts ❌

1. **Don't Leave Chips in BackDoor Mode**
   - Don't walk away with chips in BackDoor Mode
   - Don't leave application running in BackDoor Mode overnight
   - Don't forget to exit when finished
   - Don't disconnect hardware without exiting first

2. **Don't Modify Registers Randomly**
   - Don't write to registers without understanding their function
   - Don't experiment with unknown backdoor registers on production chips
   - Don't skip verification after write operations
   - Multi-chip: Don't apply same values to all chips blindly

3. **Don't Use in Production Without Authorization**
   - Don't enter BackDoor Mode on production line without permission
   - Don't use BackDoor Mode for routine testing
   - Don't bypass established procedures

4. **Don't Ignore Safety Warnings**
   - Don't extend HV mode beyond necessary time (G8202L)
   - Don't ignore chip temperature warnings
   - Don't skip finally blocks for GPIO cleanup (G8202L)
   - Multi-chip: Don't unlock multiple G8202L simultaneously

5. **Don't Confuse Multi-Chip State**
   - Don't assume all chips have same BackDoor unlock status
   - Don't apply unlock sequence for wrong chip type
   - Don't forget which chip tab is currently active
   - Don't mix up chip-specific I2C addresses

---

# Quick Comparison Table

## Feature Comparison Matrix (GXXXX Family)

| Feature | User Mode | BackDoor Mode |
|---------|-----------|---------------|
| **General Registers** | ✅ Read/Write | ✅ Read/Write |
| **Backdoor Registers** | Not Visible | ✅ Visible & Accessible |
| **I2C Test** | ✅ Available | ✅ Available |
| **GPIO Test** | ✅ Available | ✅ Available |
| **UART Tests** | Not Available | Not Available (needs Engineering) |
| **PWM Test** | Not Available | Not Available (needs Engineering) |
| **Security Tools** | Not Available | Not Available (needs Engineering) |
| **Multi-Chip View** | ✅ Fully functional | ✅ Fully functional |
| **Independent Chip Unlock** | N/A | ✅ Each chip unlocks independently |
| **Register Window Sync** | ✅ Tab ↔ Window | ✅ Tab ↔ Window |
| **Tab Switching** | ✅ Instant | ✅ Instant |
| **I2C Address Sync** | ✅ Auto-sync on tab switch | ✅ Auto-sync on tab switch |
| **Entry Requirement** | Default mode | Chip-specific unlock sequence |
| **I2C Required** | ❌ No | ✅ Yes (for unlock) |
| **GPIO Required (G8202L)** | ❌ No | ✅ Yes (EN_PWR control) |
| **Status Bar Indicator** | "User Mode" / "General" | "BackDoor" (blue) |
| **Persistence** | ✅ Default on startup | ❌ Lost on restart |
| **Safety Level** | ✅ Safe for production | ⚠️ Use with caution |

---

## Chip-Specific Unlock Requirements (GXXXX Family)

| Chip | I2C Address | Unlock Registers | GPIO Required | Verification | Complexity | Time |
|------|------------|-----------------|---------------|--------------|------------|------|
| **G8200** | 0x48 → 0x72 | 0xF0: 0x40, 0x80 | ❌ | ✅ | High | ~250ms |
| **G8202P** | 0x48 (fixed) | 0xF0: 0xAB, 0xBA | ❌ | ❌ | **Low** | ~100ms |
| **G8202L** | 0x72 (fixed) | 0x80: 0x0A, 0x81: 0xCE | ✅ EN_PWR | ✅ | High | ~150ms |

---

## Register Visibility Summary (GXXXX Family)

| Chip | General Registers | Backdoor Registers (User) | Backdoor Registers (BackDoor) |
|------|------------------|--------------------------|------------------------------|
| **G8200** | ~15 visible | Not visible | +1 (0xF0) |
| **G8202P** | ~240 visible | Not visible | +1 (0xF0) |
| **G8202L** | ~128 visible | Not visible | +3 (0x80, 0x81, 0x83) |

---

# Troubleshooting

## Common Issues and Solutions (GXXXX Multi-Chip View)

### Issue: Cannot Enter BackDoor Mode on Specific Chip

**Symptoms**:
- Click "Enter BackDoor Mode" for G8202P chip tab
- Status remains "User Mode" for that chip
- Backdoor registers still not visible in that chip's tab
- Other chip tabs unaffected

**Solutions**:

1. **Verify Correct Chip Tab Selected**
   - Ensure chip tab is active before unlock command
   - Check chip name in tab header
   - Verify I2C address matches chip in tab

2. **Check Chip-Specific I2C Address**
   - G8200: Starts at 0x48, switches to 0x72
   - G8202P: Fixed at 0x48
   - G8202L: Fixed at 0x72
   - Use I2C Test to verify communication at correct address

3. **Review Console Logs**
   - Open Console Window (View → Console)
   - Look for chip-specific unlock errors
   - Check for I2C NACK at chip's address

4. **Test Communication per Chip**
   - Switch to chip tab
   - Open I2C Test view
   - Use "Test Device" with chip's I2C address
   - Verify chip responds before unlock attempt

---

### Issue: Mixed BackDoor States in Multi-Chip View

**Symptoms**:
- G8202P chip unlocked successfully (backdoor registers visible)
- G8202L chip still in User Mode (backdoor registers not visible)
- Status bar shows "BackDoor" globally
- Confusion about which chips are actually unlocked

**Expected Behavior**:
- ✅ This is **CORRECT** behavior
- Each chip maintains independent BackDoor unlock state
- Status bar shows global mode, but register visibility is per-chip
- Some chips can be unlocked while others remain in User Mode

**Clarification**:

**Global Mode Indicator**:
- Status bar shows "BackDoor" if **any** chip is in BackDoor Mode
- Status bar shows "User Mode" only if **all** chips are in User Mode

**Per-Chip Register Visibility**:
- G8202P tab: Shows backdoor registers only if G8202P unlocked
- G8202L tab: Shows backdoor registers only if G8202L unlocked

**Verification Steps**:
1. Switch to each chip tab
2. Check if backdoor peripheral group is visible
3. Check if backdoor registers are accessible

---

### Issue: G8202L Chip Won't Unlock (HV Mode)

**Symptoms**:
- Execute G8202L unlock sequence
- Status remains "User Mode"
- Backdoor registers (0x80, 0x81, 0x83) still not visible
- Other chips may unlock successfully

**Solutions**:

1. **Verify MCU Service Connection**
   - Check if MCU service is initialized
   - Open GPIO Test view
   - Try manual GPIO control for EN_PWR (Port 1, Pin 2)
   - Verify GPIO pin state changes

2. **Manual GPIO Test**
   - Set EN_PWR to High manually
   - Wait 100ms
   - Set EN_PWR to Low manually
   - Verify pin responds to commands

3. **Check HV Mode Timing**
   - Ensure 100ms delay after EN_PWR High
   - Don't rush through unlock sequence
   - Verify voltage stabilization time

---

### Issue: Register Window Shows Different Chip Data

**Symptoms**:
- Open register window for G8202P
- Switch to G8202L chip tab
- Register window still shows G8202P data
- Window title says "Register View - G8202P"

**Expected Behavior**:
- ✅ This is **CORRECT** behavior
- Each chip's register window is independent
- Window remains tied to the chip it was opened from
- Window does NOT follow tab switching

**Proper Workflow**:
1. Switch to G8202P tab → Open Register → Window shows G8202P
2. Switch to G8202L tab → Open Register → Window shows G8202L
3. Now you have two windows open (one per chip)
4. Both windows synchronized with their respective chip tabs

---

### Issue: Tab Switch Doesn't Update I2C Address

**Symptoms**:
- Switch from G8202P tab (I2C 0x48) to G8202L tab (I2C 0x72)
- I2C Test view still shows 0x48
- I2C communication fails for G8202L

**Solutions**:

1. **Verify I2C Protocol Selected**
   - Check that current protocol is I2C (not UART)
   - I2C address sync only works when I2C protocol active
   - Switch to I2C protocol if needed

2. **Check Console Logs**
   - Look for "Switched to tab" messages
   - Verify log shows I2C address update
   - Example: `[MultiChipView] Switched to tab: G8202L (I2C Address: 0x72)`

3. **Manual I2C Address Update**
   - Open I2C Test view
   - Manually set I2C address to match selected chip
   - G8202P: 0x48, G8202L: 0x72, G8200: 0x48 or 0x72

---

## Diagnostic Checklists (GXXXX Multi-Chip View)

### Pre-Entry Checklist (Before Entering BackDoor Mode)

- [ ] I2C communication is active and verified
- [ ] Correct chip tab is selected
- [ ] Chip-specific I2C address is correct
- [ ] Hardware connection is stable
- [ ] Status bar shows "User Mode" or "General"
- [ ] Console Window is open for monitoring
- [ ] (G8202L only) MCU service connected, EN_PWR GPIO accessible
- [ ] Know which chip requires unlock
- [ ] Have chip-specific unlock sequence ready

### Post-Entry Checklist (After Entering BackDoor Mode)

- [ ] Status bar shows "BackDoor" in **blue**
- [ ] Correct chip tab shows backdoor peripheral group
- [ ] Expected backdoor registers visible in that chip's tab
- [ ] Can read backdoor registers on that chip
- [ ] Can write to backdoor registers (if needed) on that chip
- [ ] Other chip tabs unchanged (if not unlocked)
- [ ] (G8202L only) EN_PWR returned to Low after unlock
- [ ] No error messages in console for that chip

### Post-Exit Checklist (After Exiting BackDoor Mode)

- [ ] Status bar shows "General" in **green** (if all chips exited)
- [ ] Each exited chip's backdoor peripheral group disappeared
- [ ] Backdoor registers not visible on exited chips
- [ ] General registers still accessible on all chips
- [ ] Chip-specific I2C addresses correct
- [ ] (G8200) I2C address returned to 0x48
- [ ] (G8202L) EN_PWR GPIO is Low (5V mode)
- [ ] No error messages in console
- [ ] Chip functionality verified in User Mode per chip

---

# Related Documentation

## GXXXX Multi-Chip View Documentation

- **[GXXXX_USER_OPERATION_GUIDE.md](GXXXX_USER_OPERATION_GUIDE.md)** - Complete multi-chip operation walkthrough
- **[GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md](GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md)** - Architecture and implementation
- **[GXXXX_QUICK_REFERENCE.md](GXXXX_QUICK_REFERENCE.md)** - Code patterns and quick lookup

## BackDoor Mode Technical Documentation

- **[GXXXX_BackDoorMode_Complete_Documentation.md](GXXXX_BackDoorMode_Complete_Documentation.md)** - Detailed technical documentation

## Project Documentation

- **[CLAUDE.md](../../CLAUDE.md)** - Project architecture and development guidelines
- **[README.md](../../README.md)** - Project overview and getting started

## Technical Guides

- **[CHIP_DEFINITION_GUIDE.md](../CHIP_DEFINITION_GUIDE.md)** - Chip JSON schema and tag usage
- **[TROUBLESHOOTING_GUIDE.md](../TROUBLESHOOTING_GUIDE.md)** - Comprehensive troubleshooting

---

## Version History

| Date | Version | Changes |
|------|---------|---------|
| 2026-02-03 | 4.0 | **User Mode shows only available features, BackDoor Mode shows what's newly unlocked** |
| 2026-02-03 | 3.0 | Focused on GXXXX family multi-chip view only |
| 2026-02-03 | 2.0 | Reorganized into standalone sections |
| 2026-02-03 | 1.0 | Initial document creation |

---

**Document Scope**: This guide is exclusively for **GXXXX family multi-chip view operations**, comparing User Mode and BackDoor Mode.

**Last Updated**: 2026-02-03
**Maintainer**: Development Team
