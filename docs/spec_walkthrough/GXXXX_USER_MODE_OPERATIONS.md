# GXXXX Multi-Chip User Mode Operations

**Version**: 1.0
**Last Updated**: 2026-02-03
**Target Audience**: Operators, Production Engineers, QC Personnel
**Scope**: GXXXX Family Multi-Chip View - User Mode Only

---

## 📑 Table of Contents

1. [Overview](#overview)
2. [User Mode Features](#user-mode-features)
   - [Register Operations](#register-operations)
   - [Test Functions](#test-functions)
   - [Available Menus](#available-menus)
   - [Register Access](#register-access)
3. [Multi-Chip View](#multi-chip-view)
   - [Configuration](#configuration)
   - [View Structure](#view-structure)
   - [Register Window Synchronization](#register-window-synchronization)
   - [Tab Switching Behavior](#tab-switching-behavior)
4. [Use Cases](#use-cases)
5. [Best Practices](#best-practices)
6. [Troubleshooting](#troubleshooting)
7. [Quick Reference](#quick-reference)
8. [Related Documentation](#related-documentation)

---

## Overview

### What is User Mode?

**User Mode** is the standard operating mode for production environments and routine testing operations. It provides safe, controlled access to chip registers and testing functions.

**Mode Indicator**: Status bar shows "User Mode" or "General" in normal text color

**Characteristics**:
- ✅ Safe for production use
- ✅ Access to general-purpose registers
- ✅ Basic test functionality (I2C Test, GPIO Test)
- ✅ Multi-chip view fully functional
- ✅ Prevents accidental modification of critical chip configuration
- ✅ Default mode on application startup

### Supported GXXXX Chips

- G8200
- G8202L
- G8202P
- Any other chips defined in `chips/GXXXX.json`

### Multi-Chip View

GXXXX family supports displaying multiple chips simultaneously in a tabbed interface, with each chip having independent register sets and synchronized views.

**Benefits**:
- Test multiple chip variants without reconfiguration
- Side-by-side comparison of chip states
- Independent register views per chip
- Real-time synchronization between tabs and windows

---

## User Mode Features

### Register Operations

What you can do with registers in User Mode:

- ✅ **Read general-purpose registers** - View current chip state
- ✅ **Write to read-write registers** - Modify configurable parameters
- ✅ **View register bit fields** - See individual field values
- ✅ **Monitor register value changes** - Track register modifications
- ✅ **Export/import register configurations** - Save and load chip configurations
- ✅ **Multi-chip register view** - Each chip in separate tab
- ✅ **Register window synchronization** - Tab ↔ Window real-time sync

### Test Functions

Available test menus in User Mode:

#### I2C Test

Test I2C communication with chips:
- Verify device connectivity
- Read/write individual registers via I2C
- Test different I2C clock speeds
- Monitor communication status

#### GPIO Test

Control and monitor GPIO pins:
- Set pin directions (input/output)
- Read pin states
- Write pin values
- Test hardware connections

### Available Menus

Main menu structure in User Mode:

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

### Register Access

#### Register Tree Structure

Example for single chip:

```
📁 Peripheral: General
  ├─ 📄 TMST (0x00) - Temperature Sensor
  ├─ 📄 VPOS (0x01) - Positive Voltage Control
  ├─ 📄 VNEG (0x02) - Negative Voltage Control
  ├─ 📄 VCOM (0x03) - Common Voltage
  └─ 📄 ... (other general registers)
```

#### Register Visibility by Chip

##### G8200 Chip

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00 | TMST | Read-Only | Temperature Sensor |
| 0x01 | VPOS | Read-Write | Positive Voltage Control |
| 0x02 | VNEG | Read-Write | Negative Voltage Control |
| 0x03 | VCOM | Read-Write | Common Voltage |
| ... | ... | ... | ... |

**Total Visible**: ~15 general registers

##### G8202L Chip

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00-0x7F | General Registers | Various | Standard chip configuration |

**Total Visible**: ~128 general registers

##### G8202P Chip

| Register Address | Name | Access | Description |
|-----------------|------|--------|-------------|
| 0x00-0xEF | General Registers | Various | Standard chip configuration |

**Total Visible**: ~240 general registers

---

## Multi-Chip View

### Configuration

Enable multi-chip mode in `appsettings.json`:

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

### View Structure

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

### Register Window Synchronization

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

## Use Cases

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

## Best Practices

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

### Don'ts ❌

1. **Don't Attempt Unauthorized Operations**
   - Don't try to access features beyond User Mode capabilities
   - Don't experiment with unknown configurations
   - Follow established procedures

2. **Don't Confuse Multi-Chip State**
   - Don't assume all chips have same register values
   - Don't apply configuration from one chip to another blindly
   - Don't forget which chip tab is currently active
   - Don't ignore chip-specific I2C addresses

3. **Don't Skip Verification**
   - Don't skip I2C communication tests before operations
   - Don't proceed if chips show unexpected behavior
   - Don't ignore error messages or warnings

---

## Troubleshooting

### Issue: Cannot Communicate with Specific Chip

**Symptoms**:
- Select chip tab (e.g., G8202P)
- Try to read registers
- Communication fails or times out

**Solutions**:

1. **Verify I2C Address**
   - G8200: 0x48 (default)
   - G8202P: 0x48
   - G8202L: 0x72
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
   - Open Console Window (View → Console)
   - Look for chip-specific communication errors
   - Check for I2C NACK or timeout messages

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
   - G8202P: 0x48, G8202L: 0x72, G8200: 0x48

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

### Issue: Configuration Not Loading

**Symptoms**:
- Multi-chip view not showing configured chips
- Only single chip view appears
- Configuration changes not taking effect

**Solutions**:

1. **Verify appsettings.json Format**
   ```json
   {
     "chipFamily": "GXXXX",
     "multiChipView": {
       "enabled": true,
       "chipNames": ["G8202P", "G8202L"]
     }
   }
   ```

2. **Check File Location**
   - Ensure `appsettings.json` is in application root directory
   - Verify file is not marked as read-only

3. **Restart Application**
   - Configuration is loaded at startup
   - Changes require application restart

4. **Check Console for Errors**
   - Look for JSON parsing errors
   - Verify chip names match available definitions

### Diagnostic Checklist

Before starting operations, verify:

- [ ] I2C communication is active and verified
- [ ] Correct chip tab is selected
- [ ] Chip-specific I2C address is correct
- [ ] Hardware connection is stable
- [ ] Status bar shows "User Mode" or "General"
- [ ] Console Window is open for monitoring
- [ ] Know which chips are configured in multi-chip view
- [ ] Have chip-specific specifications ready

---

## Quick Reference

### Feature Availability

| Feature | User Mode |
|---------|-----------|
| **General Registers** | ✅ Read/Write |
| **I2C Test** | ✅ Available |
| **GPIO Test** | ✅ Available |
| **Multi-Chip View** | ✅ Fully functional |
| **Register Window Sync** | ✅ Tab ↔ Window |
| **Tab Switching** | ✅ Instant |
| **I2C Address Sync** | ✅ Auto-sync on tab switch |
| **Configuration Import/Export** | ✅ Available |

### Chip I2C Addresses

| Chip | I2C Address (7-bit) |
|------|-------------------|
| G8200 | 0x48 |
| G8202P | 0x48 |
| G8202L | 0x72 |

### Register Count by Chip

| Chip | General Registers |
|------|------------------|
| G8200 | ~15 |
| G8202P | ~240 |
| G8202L | ~128 |

---

## Related Documentation

### User Mode Documentation

- **[GXXXX_USER_OPERATION_GUIDE.md](GXXXX_USER_OPERATION_GUIDE.md)** - Complete multi-chip operation walkthrough
- **[GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md](GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md)** - Architecture and implementation
- **[GXXXX_QUICK_REFERENCE.md](GXXXX_QUICK_REFERENCE.md)** - Code patterns and quick lookup

### Project Documentation

- **[CLAUDE.md](../../CLAUDE.md)** - Project architecture and development guidelines
- **[README.md](../../README.md)** - Project overview and getting started

### Technical Guides

- **[CHIP_DEFINITION_GUIDE.md](../CHIP_DEFINITION_GUIDE.md)** - Chip JSON schema and tag usage
- **[TROUBLESHOOTING_GUIDE.md](../TROUBLESHOOTING_GUIDE.md)** - Comprehensive troubleshooting

---

## Version History

| Date | Version | Changes |
|------|---------|---------|
| 2026-02-03 | 1.0 | Initial User Mode focused document |

---

**Document Scope**: This guide is exclusively for **GXXXX family multi-chip view operations in User Mode** - production-safe operations only.

**Last Updated**: 2026-02-03
**Maintainer**: Development Team
