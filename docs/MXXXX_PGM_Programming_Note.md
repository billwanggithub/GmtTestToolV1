# MXXXX Chip Identification via PGM Mode

## Overview

The "Verify Chip" function identifies the connected MXXXX chip via hardware. It is available in **all modes** (User, Engineering, BackDoor). The app enters PGM mode, reads 2 bytes from register `0x80` via the A3 command, and decodes them into a chip name (e.g., `M8322CA`).

## Identification Flow

```
1. EN_PWR high  (GPIO:set:1:2:1)
2. EN_HV high   (GPIO:set:1:0:1)
3. Delay 100ms  (wait for power stabilization)
4. Enter PGM mode (legacy pattern)
5. Set WDT timer (write to 0x84)
6. Read chip ID: A3 command → read 2 bytes from 0x80
7. Decode bytes → chip name
8. Read eFuse burn status: A3 command → read 1 byte from 0x8E
9. Decode burn status → bank0/bank1 status + VCC voltage
10. Exit PGM mode
11. EN_PWR low   (GPIO:set:1:2:0)
12. EN_HV low   (GPIO:set:1:0:0)
13. Auto-select detected chip in UI
```

### Power Sequence

Power pins must be enabled **before** PGM entry and disabled **after** PGM exit:

| Pin | Port | Pin# | GPIO Command | Purpose |
|-----|------|------|-------------|---------|
| EN_PWR | B | 2 | `GPIO:set:1:2:{0\|1}` | Chip power enable |
| EN_HV | B | 0 | `GPIO:set:1:0:{0\|1}` | High-voltage enable |

**Safety**: If any step fails (exception or early return), the `finally` block ensures both EN_PWR and EN_HV are set low.

## A3 Command Format

```
UART:setb:3\nA3{Addr:X2}{Length:X2}\n
```

For chip ID: `UART:setb:3\nA38002\n` (read 2 bytes from address `0x80`)

## Chip ID Decode Logic

Two bytes are returned: `byte[0]` = chip ID, `byte[1]` = version info.

### Byte 0: Chip Base Name

| Value | Chip   |
|-------|--------|
| 0x00  | (invalid) |
| 0x01  | M8420  |
| 0x02  | M8322  |
| 0x03  | M8421  |
| 0x04  | M8323  |
| 0x05  | M8160  |
| 0x06  | M8123  |
| 0x07  | M8314  |

### Byte 1: Version Suffix

The version byte encodes two characters:

- **Bits [7:5]** → first version letter (ver0)
- **Bits [4:2]** → second version letter (ver1)
- **Bits [1:0]** → unused

| Bits Value | Letter |
|------------|--------|
| 0 (000)    | A      |
| 1 (001)    | B      |
| 2 (010)    | C      |
| 3 (011)    | D      |
| 4 (100)    | E      |
| 5 (101)    | F      |
| 6 (110)    | G      |
| 7 (111)    | H      |

**Formula**: `chipName = ChipMap[byte0] + VersionMap[(byte1 >> 5) & 0x07] + VersionMap[(byte1 >> 2) & 0x07]`

### Decode Examples

| byte[0] | byte[1] | Bits [7:5] | Bits [4:2] | Result    |
|---------|---------|------------|------------|-----------|
| 0x02    | 0x40    | 010 = C    | 000 = A    | M8322CA   |
| 0x02    | 0x24    | 001 = B    | 001 = B    | M8322BB   |
| 0x02    | 0x28    | 001 = B    | 010 = C    | M8322BC   |
| 0x03    | 0x04    | 000 = A    | 001 = A    | M8421AA   |
| 0x03    | 0x20    | 001 = B    | 000 = A    | M8421BA   |
| 0x07    | 0x04    | 000 = A    | 001 = A    | M8314AA   |
| 0x05    | 0x04    | 000 = A    | 001 = A    | M8160AA   |

## eFuse Burn Status (Register 0x8E)

After reading the chip ID, the identification process also reads register `0x8E` (1 byte) to check the eFuse burn status and VCC voltage.

**A3 command**: `UART:setb:3\nA38E01\n` (read 1 byte from address `0x8E`)

### Register 0x8E Bit Layout

| Bits | Name | Description |
|------|------|-------------|
| [7:6] | VCC_VOLTAGE | VCC voltage level indicator |
| [5] | BANK1_STATUS | Bank 1 eFuse burn status: `1` = burned, `0` = empty |
| [4] | BANK0_STATUS | Bank 0 eFuse burn status: `1` = burned, `0` = empty |
| [3:0] | (reserved) | — |

### Bank Burn Status

| Bit | Value | Meaning |
|-----|-------|---------|
| bit4 (BANK0_STATUS) | 0 | Bank 0 is **empty** (not burned) |
| bit4 (BANK0_STATUS) | 1 | Bank 0 is **burned** |
| bit5 (BANK1_STATUS) | 0 | Bank 1 is **empty** (not burned) |
| bit5 (BANK1_STATUS) | 1 | Bank 1 is **burned** |

### VCC Voltage (Bits [7:6])

Bits [7:6] of register `0x8E` indicate the VCC voltage level. **`0x00` = normal, non-zero = voltage too low.** This must be checked before eFuse burn operations.

### eFuse Burn Pre-condition Check

⚠️ **Before executing eFuse burn commands (A7/A8), the VCC voltage bits `reg0x8E[7:6]` MUST be `0x00`.** If non-zero, the voltage is too low and the burn process must be aborted.

```
Pre-burn check:
  1. Read register 0x8E
  2. Check bits [7:6] (VCC voltage)
  3. If (reg0x8E & 0xC0) != 0x00 → ABORT burn (VCC voltage too low)
  4. If (reg0x8E & 0xC0) == 0x00 → proceed with A7/A8 burn command
```

### Decode Examples

| reg0x8E | Bits [7:6] | Bit 5 | Bit 4 | VCC OK? | Bank 1 | Bank 0 |
|---------|-----------|-------|-------|---------|--------|--------|
| 0x00    | 00        | 0     | 0     | YES     | empty  | empty  |
| 0x10    | 00        | 0     | 1     | YES     | empty  | burned |
| 0x30    | 00        | 1     | 1     | YES     | burned | burned |
| 0xC0    | 11        | 0     | 0     | NO      | empty  | empty  |
| 0xD0    | 11        | 0     | 1     | NO      | empty  | burned |
| 0xF0    | 11        | 1     | 1     | NO      | burned | burned |

## Implementation Reference

| Item | Location |
|------|----------|
| Chip ID decode logic | `Services/Hardware/MxxxxProtocolService.cs` → `DecodeChipId()` |
| Chip ID interface | `Services/Interfaces/IMxxxxProtocolService.cs` → `ReadChipIdentificationAsync()` |
| eFuse burn status | `Services/Hardware/MxxxxProtocolService.cs` → `ReadEfuseBurnStatusAsync()` |
| eFuse burn pre-check | `Services/Hardware/MxxxxProtocolService.cs` → `ProgramEfuseAsync()` |
| UI command | `ViewModels/Families/MxxxxViewModel.cs` → `VerifyChipAsync()` |
| GPIO control | `Services/Interfaces/IMcuService.cs` → `SetGpioPinAsync()` |
| XAML button | `Views/Families/MxxxxView.xaml` → Verify Chip button |
| Original V0 source | `MxxxxViewModel.ChipOperation.cs` (lines 1337-1370) |

## Chip Selection: User Mode vs Non-User Mode

MXXXX chip selection behavior differs significantly between User Mode and Engineering/BackDoor Mode.

### Startup Chip Selection

| Step | User Mode | Engineering / BackDoor Mode |
|------|-----------|---------------------------|
| **1. ChipStateService init** | `CurrentChipName = null` (skipped) | appsettings.json → Registry → null |
| **2. AutoSelectChipAsync** | Skipped entirely (`SelectedChip = null`) | Priority 1: `appsettings.json` chipName |
| | Waits for Verify Chip | Priority 2: Registry `LastSelectedChip` |
| | | Priority 3: null (manual selection) |

**Why User Mode skips auto-select**: The exact chip model must be confirmed by hardware identification. Selecting a wrong chip could load incorrect register definitions.

### Chip Selection Flow

```
User Mode:
  App starts → no chip selected → user clicks "Verify Chip"
    → hardware identifies chip → auto-select detected chip
    → registers load

Engineering / BackDoor Mode:
  App starts → auto-select from config/registry → registers load
  (Verify Chip is still available for re-identification)
```

### Persistence

| Action | User Mode | Engineering / BackDoor Mode |
|--------|-----------|---------------------------|
| **Save to Registry** | Not saved | Saved on every chip switch |
| **Read from Registry** | Not read at startup | Read as Priority 2 fallback |
| **appsettings.json** | Ignored for MXXXX at startup | Used as Priority 1 |

Code reference: `ChipFamilyViewModelBase.OnSelectedChipChanged()` only calls `SaveLastSelectedChipToRegistry()` when `CurrentMode != UserMode`.

### Display Differences

| | User Mode | Engineering / BackDoor Mode |
|---|-----------|---------------------------|
| **Detected chip name** | Base name only (e.g., "M8322") | Full name (e.g., "M8322CA") |
| **Chip ComboBox** | Shows full name after selection | Shows full name |
| **Log privacy** | Register addresses/values hidden | Full details shown |

### Verify Chip Button

The "Verify Chip" button is available in **all modes** — both in the left sidebar and in the placeholder area (when no chip is selected).

| | User Mode | Engineering / BackDoor Mode |
|---|---|---|
| **Verify Chip button** | Available (primary selection method) | Available (optional re-identification) |
| **Unsupported chip** | "This Chip is not supported!!" | "This Chip is not supported!!" |
| **Placeholder buttons** | Verify Chip + Select Chip Model | Verify Chip + Select Chip Model |
