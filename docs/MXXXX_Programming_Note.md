# MXXXX Programming Note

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

## Operation Mode Buttons

The MXXXX UI provides three mode buttons: **Programming**, **Online**, and **Exit**. All three share a common mode-switching mechanism — each button is disabled when the chip is already in that mode or when a switch is in progress.

```
XAML (MxxxxView.xaml):
  [Online]        → EnterMxxxxOnlineCommand
  [Programming]   → EnterMxxxxProgrammingCommand
  [Exit]          → ExitMxxxxModeCommand  (red button)
```

### State Machine

```
             ┌──────────────┐
             │     Exit     │ ← initial state
             └──────┬───────┘
                    │
        ┌───────────┼───────────┐
        ▼                       ▼
┌───────────────┐       ┌──────────────┐
│  Programming  │       │    Online    │
└───────────────┘       └──────────────┘
        │                       │
        └───────────┬───────────┘
                    ▼
             ┌──────────────┐
             │     Exit     │
             └──────────────┘

Transitions:
  Exit → Programming : EN_PWR/EN_HV high → PGM pattern → WDT + register polling
  Exit → Online      : EN_PWR/EN_HV high → PGM pattern → RPM polling + logging
  Programming → Exit : stops polling → A5 exit + PWM re-init → EN_PWR/EN_HV low
  Online → Exit      : stops RPM polling → A5 exit + PWM re-init → EN_PWR/EN_HV low
  Programming → Online: StopAllTasks → Exit → re-enter as Online (no PGM pattern needed if already in PGM)
  Online → Programming: StopAllTasks → Exit → re-enter as Programming
```

**Note**: Switching between Programming and Online goes through the Exit transition first (StopAllTasks + ExitModeAndInitPwm), then enters the new mode. Direct Programming ↔ Online only re-sends the PGM pattern when transitioning from Exit state.

### Programming Button

**Purpose**: Enter PGM mode for register read/write and WDT-protected operation.

| Step | Action |
|------|--------|
| 1 | Stop all background tasks (if any running) |
| 2 | EN_PWR high (`GPIO:set:1:2:1`) |
| 3 | EN_HV high (`GPIO:set:1:0:1`) |
| 4 | Send `M8XXX:pgm:...` command → MCU executes hardware entry pattern → wait for `ACK` |
| 5 | Initialize WDT timer (write to register `0x84`) |
| 6 | Read chip ID (A3 from `0x80`) and verify it matches the currently selected chip — abort if mismatch |
| 7 | Write GUI register values to chip via A1 batch write |
| 8 | Set auto-reload off (write `0x01` to register `0x86`) |
| 9 | Start background WDT + register polling loop (A4 + A3 every ~1000ms) |

**Can execute when**: not currently switching modes AND not already in Programming mode.

See [Enter Programming Flow](#enter-programming-flow) for full technical details.

### Online Button

**Purpose**: Enter online monitoring mode for real-time RPM data collection and plotting.

| Step | Action |
|------|--------|
| 1 | Stop all background tasks (if any running) |
| 2 | EN_PWR high (`GPIO:set:1:2:1`) |
| 3 | EN_HV high (`GPIO:set:1:0:1`) |
| 4 | Send `M8XXX:pgm:...` command → MCU executes hardware entry pattern → wait for `ACK` |
| 5 | Initialize CSV log file (`logs/Mxxxx_RPM_yyyyMMdd_HHmmss.csv`) |
| 6 | Start elapsed-time stopwatch |
| 7 | Show plot window and clear existing signals |
| 8 | Add "RPM" signal to plot |
| 9 | Start RPM polling loop: |
|   | a. Read 2 bytes from registers `0x88–0x89` (Big-Endian) via A3 |
|   | b. Calculate RPM: `raw × RpmRatio` (ratio is dynamically updated each cycle) |
|   | c. Push data point to plot (`timestamp, rpm`) |
|   | d. Write row to CSV log (`timestamp, rawData, rpm`) |
|   | e. Wait `ReadInterval` ms (default 50ms) |

**Can execute when**: not currently switching modes AND not already in Online mode.

**Error handling**: 3 consecutive read failures → auto-exit with warning dialog.

**CSV format**: `Timestamp(ms),RawData,RPM`

### Exit Button

**Purpose**: Exit PGM/Online mode and return to idle state. Displayed as a red button.

| Step | Action |
|------|--------|
| 1 | Stop all background tasks (cancel CancellationTokenSource) |
| 2 | Close log file (if Online mode was active) |
| 3 | *(Non-User Mode only)* Prompt: "Reset auto-reload bit (0x86 = 0x00) before exit?" |
| 4 | If user confirms: send `A0` write `0x00` to register `0x86` |
| 5 | Send exit command: `UART:setb:1\nA5\nPWM:init:0:0:0:{freq}\n` |
| 6 | EN_PWR low (`GPIO:set:1:2:0`) |
| 7 | EN_HV low (`GPIO:set:1:0:0`) |
| 8 | Update mode state to `Exit`, fire `ModeChanged` event |

**Can execute when**: not currently switching modes AND not already in Exit mode.

**Force exit**: Also triggered automatically on 3 consecutive polling failures or A3 read timeout. In force-exit, the auto-reload prompt is skipped.

### Mode Switching Internals

All three buttons call `HandleModeSwitchAsync(targetMode)` which delegates to `MxxxxOperationService.SetModeAsync()`:

```
1. Guard: if already in targetMode or switching → return false
2. StopAllTasks()  — cancel CTS, close log, stop stopwatch
3. Hardware transition:
   - If target = Exit  → optional auto-reload reset + ExitModeAndInitPwmAsync() + EN_PWR/EN_HV low
   - If current = Exit → EN_PWR/EN_HV high + ExecuteProgrammingPatternAsync() (send M8XXX:pgm)
4. Update _currentMode, reset failure counter
5. StartModeTasks(targetMode) — launch mode-specific background tasks
6. Fire ModeChanged event
```

### Implementation Reference (Mode Buttons)

| Item | Location |
|------|----------|
| XAML buttons | `Views/Families/MxxxxView.xaml` (line 68–70) |
| ViewModel commands | `ViewModels/Families/MxxxxViewModel.cs` → `EnterMxxxxProgramming()`, `EnterMxxxxOnline()`, `ExitMxxxxMode()` |
| Mode switch handler | `ViewModels/Families/MxxxxViewModel.cs` → `HandleModeSwitchAsync()` |
| Mode state machine | `Services/Hardware/MxxxxOperationService.cs` → `SetModeAsync()` |
| Task launcher | `Services/Hardware/MxxxxOperationService.cs` → `StartModeTasks()` |
| RPM polling loop | `Services/Hardware/MxxxxOperationService.cs` → `RpmPollingLoop()` |
| RPM data read | `Services/Hardware/MxxxxSpecificStrategy.cs` → `ReadRpmRawDataAsync()` |
| Force exit | `Services/Hardware/MxxxxOperationService.cs` → `ForceExitAsync()` |
| Mode enum | `Models/MxxxxOperationMode.cs` |

---

## Enter Programming Flow

The "Enter Programming" function switches the chip into PGM mode and starts a background polling loop. A GPIO power sequence (EN_PWR, EN_HV) is performed before PGM entry and reversed on exit.

### High-Level Call Chain

```
User clicks "Enter Programming" button
  → MxxxxViewModel.EnterMxxxxProgramming()
  → MxxxxOperationService.SetModeAsync(Programming)
    → EN_PWR high (GPIO:set:1:2:1)
    → EN_HV high (GPIO:set:1:0:1)
    → MxxxxSpecificStrategy.ExecuteProgrammingPatternAsync()
      → MxxxxProtocolService.EnterProgrammingModeAsync()  ← sends M8XXX:pgm:... to MCU
    → StartModeTasks(Programming)
      → InitializeWatchdogTimerAsync()  ← WDT + chip ID verify + A1 write + auto-reload off
      → WatchdogAndRegisterPollingLoop()  ← periodic A4 + A3
```

### Step-by-Step Flow

```
1. EN_PWR high  (GPIO:set:1:2:1)
2. EN_HV high   (GPIO:set:1:0:1)
3. Send M8XXX:pgm command → MCU executes hardware pattern → ACK/NACK
4. Set WDT timer: A0 write to 0x84
5. Confirm WDT: A4 command
6. Read chip ID: A3 command → read 2 bytes from 0x80
   - Decode bytes → chip name (e.g., M8322CA)
   - Compare with currently selected chip in GUI
   - If matched → continue
   - If not matched → stop, notify user "chip version not matched", exit PGM
7. Write GUI register values to chip: A1 batch write
8. Set auto-reload off: A0 write 0x01 to 0x86
9. Start background polling loop:
   a. Send A4 (WDT reset) — mandatory every cycle
   b. Wait 10ms
   c. Clear UART RX buffer
   d. Read registers via A3 (optional, if RegisterPollingEnabled)
   e. Calculate CRC-16-CCITT, update UI
   f. Wait RegisterPollingIntervalMs (default 1000ms)
10. Loop continues until user clicks "Exit PGM" or error occurs
```

### M8XXX:pgm Command Format

The PGM entry command is sent to the MCU, which executes the hardware pattern (GPIO/PWM) on the target chip:

```
M8XXX:pgm:<mode>:<baud>:<high>:<low>:<retry>:<to>:<freq>:<duty>:<dur>:<exit>
```

| Parameter | Default | Description | Unit |
|-----------|---------|-------------|------|
| `mode` | 0 | Pattern type: 0=legacy, 1=modern, 2=cascade | — |
| `baud` | 115200 | UART baud rate | bps |
| `high` | 100 | High time duration | ms |
| `low` | 100 | Low time duration | ms |
| `retry` | 3 | Retry attempts | count |
| `to` | 1000 | Receive timeout | ms |
| `freq` | 1000 | PWM frequency | Hz |
| `duty` | 50 | PWM duty cycle | % |
| `dur` | 1000 | PWM duration | ms |
| `exit` | 0 | Exit on error flag | 0/1 |

**Example**: `M8XXX:pgm:0:115200:100:100:3:1000:1000:50:1000:0`

**Response**: `ACK` = success, anything else = failure.

**Pattern source**: The `pattern` field comes from the chip JSON definition (`PgmOptions.Pattern`). The string is mapped to an integer: `"legacy"→0`, `"modern"→1`, `"cascade"→2`.

### WDT Timer Setup (Register 0x84)

After PGM entry succeeds, the watchdog timer is configured:

```
A0 command: UART:setb:3\nA084{timerValue:X2}\n
```

- **Default value**: 10 (units of 125ms) = **1250ms total**
- After writing, an A4 command is sent to confirm the WDT setup

### GUI Register Sync (A1 Batch Write)

All non-backdoor register values currently shown in the GUI are written to the chip:

```
A1 command: UART:setb:{3+N}\nA1{baseAddr:X2}{count:X2}{data[0]:X2}...{data[N-1]:X2}\n
```

This ensures the chip starts with the same values the user sees in the register tree.

### Auto-Reload Off (Register 0x86)

After writing GUI values, auto-reload is disabled:

```
A0 command: UART:setb:3\nA08601\n
```

This must happen **before** the periodic WDT loop starts.

### Background Polling Loop

Each cycle performs (every `RegisterPollingIntervalMs`, default 1000ms):

| Step | Command | Purpose |
|------|---------|---------|
| 1 | A4 | WDT reset (mandatory — prevents chip timeout) |
| 2 | — | Wait 10ms for A4 to complete |
| 3 | — | Clear UART RX buffer (consume A4 response) |
| 4 | A3 | Read "General" peripheral registers (optional) |
| 5 | — | Calculate CRC-16-CCITT, raise `RegisterCrcUpdated` event |
| 6 | — | Update GUI register values via `RegisterDataUpdated` event |

**Atomic operation**: Steps 1–4 are performed under a single `SemaphoreSlim` lock to prevent AutoWrite/AutoVerify (A0/A2) from interleaving.

**Error handling**: 3 consecutive failures → auto-exit PGM mode with warning dialog.

**Dynamic config**: `RegisterPollingIntervalMs`, `IsPgmModeVerbose`, and `RegisterPollingEnabled` are read every cycle and take effect immediately.

### Exit PGM Mode

Four operations are performed on exit:

```
1. Send A5 exit command: UART:setb:1\nA5\n
2. Re-initialize PWM: PWM:init:0:0:0:{freq}\n
3. EN_PWR low  (GPIO:set:1:2:0)
4. EN_HV low   (GPIO:set:1:0:0)
```

Steps 1–2 are combined as a single compound command: `UART:setb:1\nA5\nPWM:init:0:0:0:{freq}\n`

Where `freq` = current "MCU Timer 0" frequency (default 1000 Hz).

**Non-User Mode only**: Before exit, a dialog prompts whether to reset the auto-reload bit (`0x86 = 0x00`). If confirmed: `UART:setb:3\nA08600\n`.

**Safety**: If any step fails during entry (exception or early return), the exit path ensures both EN_PWR and EN_HV are set low.

### Implementation Reference (Enter Programming)

| Item | Location |
|------|----------|
| UI command | `ViewModels/Families/MxxxxViewModel.cs` → `EnterMxxxxProgramming()` |
| Mode switching | `Services/Hardware/MxxxxOperationService.cs` → `SetModeAsync()` |
| PGM entry command | `Services/Hardware/MxxxxProtocolService.cs` → `EnterProgrammingModeAsync()` |
| Strategy execution | `Services/Hardware/MxxxxSpecificStrategy.cs` → `ExecuteProgrammingPatternAsync()` |
| WDT initialization | `Services/Hardware/MxxxxOperationService.cs` → `InitializeWatchdogTimerAsync()` |
| GUI register write | `Services/Hardware/MxxxxOperationService.cs` → `WriteGuiValuesToChipAsync()` |
| A1 batch write | `Services/Hardware/MxxxxProtocolService.cs` → `WriteRegistersViaA1Async()` |
| Polling loop | `Services/Hardware/MxxxxOperationService.cs` → `WatchdogAndRegisterPollingLoop()` |
| Atomic WDT+Read | `Services/Hardware/MxxxxProtocolService.cs` → `ResetWdtAndReadRegistersAsync()` |
| Exit + PWM init | `Services/Hardware/MxxxxProtocolService.cs` → `ExitModeAndInitPwmAsync()` |
| Configuration model | `Models/MxxxxConfiguration.cs` |
| PGM options (JSON) | `Models/JsonModels.cs` → `PgmOptions` |

---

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
