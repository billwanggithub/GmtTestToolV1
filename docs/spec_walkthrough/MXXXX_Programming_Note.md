# MXXXX Programming Note

## Table of Contents

- [Overview](#overview)
- [Power Sequence](#power-sequence)
- [Chip Identification (Verify Chip)](#chip-identification-verify-chip)
  - [A3 Read Command](#a3-read-command)
  - [Chip ID Decode (Register 0x80)](#chip-id-decode-register-0x80)
  - [eFuse Burn Status (Register 0x8E)](#efuse-burn-status-register-0x8e)
- [Operation Modes](#operation-modes)
  - [State Machine](#state-machine)
  - [UI Visibility by Mode](#ui-visibility-by-mode)
  - [Mode Switching Internals](#mode-switching-internals)
  - [Programming Mode](#programming-mode)
  - [Online Mode](#online-mode)
  - [Offline Mode](#offline-mode)
- [PGM Entry Protocol](#pgm-entry-protocol)
  - [M8XXX:pgm Command](#m8xxxpgm-command)
  - [WDT Timer (Register 0x84)](#wdt-timer-register-0x84)
  - [GUI Register Sync (A1 Batch Write)](#gui-register-sync-a1-batch-write)
  - [Auto-Reload (Register 0x86)](#auto-reload-register-0x86)
  - [Background Polling Loop](#background-polling-loop)
  - [Exit PGM](#exit-pgm)
- [Chip Selection Behavior](#chip-selection-behavior)
- [eFuse Burn Group](#efuse-burn-group)
  - [Write Enable Register (0x85)](#write-enable-register-0x85)
  - [Burn Process Sequence](#burn-process-sequence)
  - [Polling Pause/Resume](#polling-pauseresume)
- [Implementation Reference](#implementation-reference)

---

## Overview

This document covers the MXXXX chip family's hardware interaction protocol, including chip identification, PGM mode entry/exit, operation mode management, and register communication.

All UART commands use the `UART:setb` framing protocol over USB HID. GPIO power control (EN_PWR, EN_HV) brackets every hardware operation.

---

## Power Sequence

Power pins must be enabled **before** PGM entry and disabled **after** PGM exit.

| Pin | Port | Pin# | GPIO Command | Purpose |
|-----|------|------|-------------|---------|
| EN_PWR | B | 2 | `GPIO:set:1:2:{0\|1}` | Chip power enable |
| EN_HV | B | 0 | `GPIO:set:1:0:{0\|1}` | High-voltage enable |

**Power-on order**: EN_PWR high → EN_HV high → delay 100ms → proceed.

**Power-off order**: EN_HV low → EN_PWR low.

**Safety**: All operations wrap power control in a `finally` block — if any step fails, both pins are set low.

---

## Chip Identification (Verify Chip)

The "Verify Chip" function identifies the connected chip via hardware. Available in **all modes** (User, Engineering, BackDoor), but the button is only visible in **Offline** mode (see [UI Visibility by Mode](#ui-visibility-by-mode)).

```
1. Power on (see Power Sequence)
2. Enter PGM mode (legacy pattern)
3. Set WDT timer (write to 0x84)
4. Read chip ID: A3 → 2 bytes from 0x80 → decode to chip name
5. Read eFuse burn status: A3 → 1 byte from 0x8E → decode bank/VCC status
6. Exit PGM mode
7. Power off
8. Auto-select detected chip in UI
```

### A3 Read Command

```
UART:setb:3\nA3{Addr:X2}{Length:X2}\n
```

| Use Case | Command | Description |
|----------|---------|-------------|
| Chip ID | `UART:setb:3\nA38002\n` | Read 2 bytes from `0x80` |
| eFuse status | `UART:setb:3\nA38E01\n` | Read 1 byte from `0x8E` |
| RPM data | `UART:setb:3\nA38802\n` | Read 2 bytes from `0x88` |

### Chip ID Decode (Register 0x80)

Two bytes are returned: `byte[0]` = chip ID, `byte[1]` = version info.

**Formula**: `chipName = ChipMap[byte0] + VersionMap[(byte1 >> 5) & 0x07] + VersionMap[(byte1 >> 2) & 0x07]`

#### Byte 0 — Chip Base Name

| Value | Chip |
|-------|------|
| 0x00 | (invalid) |
| 0x01 | M8420 |
| 0x02 | M8322 |
| 0x03 | M8421 |
| 0x04 | M8323 |
| 0x05 | M8160 |
| 0x06 | M8123 |
| 0x07 | M8314 |

#### Byte 1 — Version Suffix

Encodes two version letters from 3-bit fields:

- **Bits [7:5]** → first letter (ver0)
- **Bits [4:2]** → second letter (ver1)
- **Bits [1:0]** → unused

| Value | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|-------|---|---|---|---|---|---|---|---|
| Letter | A | B | C | D | E | F | G | H |

#### Decode Examples

| byte[0] | byte[1] | [7:5] | [4:2] | Result |
|---------|---------|-------|-------|--------|
| 0x02 | 0x40 | 010=C | 000=A | M8322CA |
| 0x02 | 0x24 | 001=B | 001=B | M8322BB |
| 0x02 | 0x28 | 001=B | 010=C | M8322BC |
| 0x03 | 0x04 | 000=A | 001=A | M8421AA |
| 0x03 | 0x20 | 001=B | 000=A | M8421BA |
| 0x07 | 0x04 | 000=A | 001=A | M8314AA |
| 0x05 | 0x04 | 000=A | 001=A | M8160AA |

### eFuse Burn Status (Register 0x8E)

#### Bit Layout

| Bits | Name | Description |
|------|------|-------------|
| [7:6] | VCC_VOLTAGE | `0x00` = normal, non-zero = voltage too low |
| [5] | BANK1_STATUS | `1` = burned, `0` = empty |
| [4] | BANK0_STATUS | `1` = burned, `0` = empty |
| [3:0] | (reserved) | -- |

**Note**: `ProgramEfuseAsync()` does NOT perform its own VCC check — this is the caller's responsibility. See [Burn Process Sequence](#burn-process-sequence) for the full pre-check flow.

#### Decode Examples

| reg0x8E | VCC [7:6] | Bank 1 [5] | Bank 0 [4] | VCC OK? |
|---------|-----------|------------|------------|---------|
| 0x00 | 00 | empty | empty | YES |
| 0x10 | 00 | empty | burned | YES |
| 0x30 | 00 | burned | burned | YES |
| 0xC0 | 11 | empty | empty | NO |
| 0xD0 | 11 | empty | burned | NO |
| 0xF0 | 11 | burned | burned | NO |

---

## Operation Modes

The MXXXX UI provides three mode buttons: **Programming**, **Online**, and **Offline**. Each button is disabled when the chip is already in that mode or when a switch is in progress.

```
XAML (MxxxxView.xaml):
  [Online]        → EnterMxxxxOnlineCommand
  [Programming]   → EnterMxxxxProgrammingCommand
  [Offline]       → OfflineMxxxxModeCommand  (red button)
```

### State Machine

```
             ┌──────────────┐
             │   Offline    │ ← initial state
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
             │   Offline    │
             └──────────────┘
```

| Transition | Steps |
|-----------|-------|
| Offline → Programming | Power on → PGM pattern → WDT + register polling |
| Offline → Online | Power on → PGM pattern → RPM polling + logging |
| Programming → Offline | Stop polling → A5 exit + PWM re-init → power off |
| Online → Offline | Stop RPM polling → A5 exit + PWM re-init → power off |
| Programming ↔ Online | StopAllTasks → Offline → re-enter as target mode |

**Note**: Switching between Programming and Online goes through Offline first. The PGM pattern is only re-sent when transitioning from Offline state.

### UI Visibility by Mode

| Element | Offline | Programming | Online |
|---------|------|-------------|--------|
| Bank 0/1 status group | Visible | Hidden | Hidden |
| Register CRC display (MainWindow) | Visible | Visible | Hidden |
| eFuse Burn group | Hidden | Visible | Hidden |
| Verify Chip button | Visible | Hidden | Hidden |

Controlled by computed properties on `MxxxxViewModel`: `ShowBankStatus` (true when Offline), `ShowCrcDisplay` (true when not Online). CRC visibility is forwarded through `MainViewModel.ShowCrcDisplay`.

### Mode Switching Internals

All buttons call `HandleModeSwitchAsync(targetMode)` → `MxxxxOperationService.SetModeAsync()`:

```
1. Guard: if already in targetMode or switching → return false
2. StopAllTasks() — cancel CTS, close log, stop stopwatch
3. Hardware transition:
   - If target = Offline  → optional auto-reload reset + ExitModeAndInitPwmAsync() + power off
   - If current = Offline → power on + ExecuteProgrammingPatternAsync() (send M8XXX:pgm)
4. Update _currentMode, reset failure counter
5. StartModeTasks(targetMode) — launch mode-specific background tasks
6. Fire ModeChanged event
```

### Programming Mode

**Purpose**: Register read/write with WDT-protected operation.

After PGM entry (see [PGM Entry Protocol](#pgm-entry-protocol)):
1. Initialize WDT timer (write to `0x84`)
2. Read chip ID (A3 from `0x80`) — abort on mismatch
3. Write GUI register values to chip (A1 batch write)
4. Set auto-reload off (write `0x01` to `0x86`)
5. Start background WDT + register polling loop (A4 + A3 every ~1000ms)

### Online Mode

**Purpose**: Real-time RPM data collection and plotting.

After PGM entry (see [PGM Entry Protocol](#pgm-entry-protocol)):
1. Initialize CSV log (`logs/Mxxxx_RPM_yyyyMMdd_HHmmss.csv`)
2. Start elapsed-time stopwatch
3. Show plot window, add "RPM" signal
4. Start RPM polling loop (every `ReadInterval` ms, default 50ms):
   - a. Read 2 bytes from `0x88–0x89` (Big-Endian) via A3
   - b. Calculate RPM: `raw * RpmRatio`
   - c. Push data point to plot
   - d. Write row to CSV (`Timestamp(ms),RawData,RPM`)

**Error handling**: 3 consecutive read failures → auto-exit with warning dialog.

### Offline Mode

**Purpose**: Return to idle state. Displayed as a red button.

1. Stop all background tasks (cancel CancellationTokenSource)
2. Close log file (if Online mode was active)
3. *(Non-User Mode only)* Prompt: "Reset auto-reload bit (0x86 = 0x00)?"
4. If confirmed: `A0` write `0x00` to `0x86`
5. Exit PGM and power off (see [Exit PGM](#exit-pgm))

**Force exit**: Triggered on 3 consecutive polling failures or A3 read timeout. Auto-reload prompt is skipped.

---

## PGM Entry Protocol

Detailed protocol for entering PGM mode and starting the background polling loop.

### Call Chain

```
MxxxxViewModel.EnterMxxxxProgramming()
  → MxxxxOperationService.SetModeAsync(Programming)
    → EN_PWR high → EN_HV high
    → MxxxxSpecificStrategy.ExecuteProgrammingPatternAsync()
      → MxxxxProtocolService.EnterProgrammingModeAsync()  ← sends M8XXX:pgm
    → StartModeTasks(Programming)
      → InitializeWatchdogTimerAsync()  ← WDT + chip ID verify + A1 write + auto-reload off
      → WatchdogAndRegisterPollingLoop()  ← periodic A4 + A3
```

### M8XXX:pgm Command

Sent to the MCU, which executes the hardware GPIO/PWM pattern on the target chip:

```
M8XXX:pgm:<mode>:<baud>:<high>:<low>:<retry>:<to>:<freq>:<duty>:<dur>:<exit>
```

| Parameter | Default | Description | Unit |
|-----------|---------|-------------|------|
| `mode` | 0 | Pattern type: 0=legacy, 1=modern, 2=cascade | -- |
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

**Pattern source**: `PgmOptions.Pattern` from chip JSON is now a type-safe enum (`PgmPattern.Legacy`, `PgmPattern.Modern`, `PgmPattern.Cascade`) that maps directly to mode integers (0, 1, 2). JSON serialization uses lowercase strings: `"legacy"→0`, `"modern"→1`, `"cascade"→2`.

### WDT Timer (Register 0x84)

```
A0 command: UART:setb:3\nA084{timerValue:X2}\n
```

- **Default value**: 10 (units of 125ms) = **1250ms total**
- After writing, an A4 command confirms the WDT setup

### GUI Register Sync (A1 Batch Write)

All non-backdoor register values from the GUI are written to the chip:

```
A1 command: UART:setb:{3+N}\nA1{baseAddr:X2}{count:X2}{data[0]:X2}...{data[N-1]:X2}\n
```

This ensures the chip starts with the same values the user sees in the register tree.

### Auto-Reload (Register 0x86)

After writing GUI values, auto-reload is disabled. Must happen **before** the WDT polling loop starts.

| Action | Command | When |
|--------|---------|------|
| Disable | `UART:setb:3\nA08601\n` | After A1 batch write, before polling |
| Re-enable (optional) | `UART:setb:3\nA08600\n` | On exit, if user confirms (Non-User Mode only) |

### Background Polling Loop

Runs every `RegisterPollingIntervalMs` (default 1000ms):

| Step | Command | Purpose |
|------|---------|---------|
| 1 | A4 | WDT reset (mandatory — prevents chip timeout) |
| 2 | -- | Wait 10ms for A4 to complete |
| 3 | -- | Clear UART RX buffer (consume A4 response) |
| 4 | A3 | Read "General" peripheral registers (optional, if `RegisterPollingEnabled`) |
| 5 | -- | Calculate CRC-16-CCITT, raise `RegisterCrcUpdated` event |
| 6 | -- | Update GUI register values via `RegisterDataUpdated` event |

**Atomic operation**: Steps 1-4 run under a single `SemaphoreSlim` lock to prevent AutoWrite/AutoVerify (A0/A2) from interleaving.

**Error handling**: 3 consecutive failures → auto-exit PGM mode with warning dialog.

**Dynamic config**: `RegisterPollingIntervalMs`, `IsPgmModeVerbose`, and `RegisterPollingEnabled` are read every cycle and take effect immediately.

### Exit PGM

```
1. Send A5 exit + re-init PWM: UART:setb:1\nA5\nPWM:init:0:0:0:{freq}\n
2. EN_PWR low  (GPIO:set:1:2:0)
3. EN_HV low   (GPIO:set:1:0:0)
```

Where `freq` = current "MCU Timer 0" frequency (default 1000 Hz).

**Safety**: If any step fails during entry, the exit path ensures both EN_PWR and EN_HV are set low.

---

## Chip Selection Behavior

MXXXX chip selection differs between User Mode and Engineering/BackDoor Mode.

### Startup

| Priority | Condition | User Mode | Engineering / BackDoor Mode |
|----------|-----------|-----------|---------------------------|
| **1** | `appsettings.json` has `chipName` set | **Use that chip** | **Use that chip** |
| **Guard** | MXXXX + User Mode + `chipName` empty | Skip auto-select, wait for Verify Chip | *(N/A)* |
| **2** | `chipName` empty + non-User Mode | *(N/A)* | Load from Registry |
| **3** | No chip found from above | `SelectedChip = null` | `SelectedChip = null` |

**Key rule**: When `chipName` is specified in `appsettings.json`, it is used as the selected chip in **all modes** (User, BackDoor, Engineering). User Mode only skips auto-select when `chipName` is empty.

**Why User Mode skips auto-select (when chipName is empty)**: The exact chip model must be confirmed by hardware. Selecting a wrong chip loads incorrect register definitions.

### Flow

```
User Mode (chipName specified):
  App starts → auto-select from appsettings.json → registers load
  (Verify Chip still available for re-identification)

User Mode (chipName empty):
  App starts → no chip selected → Verify Chip → hardware ID → auto-select → registers load

Engineering / BackDoor Mode:
  App starts → auto-select from config/registry → registers load
  (Verify Chip still available for re-identification)
```

### Persistence

| Action | User Mode | Engineering / BackDoor Mode |
|--------|-----------|---------------------------|
| Save to Registry | Not saved | Saved on every chip switch |
| Read from Registry | Not read at startup | Read as Priority 2 fallback |
| appsettings.json | **Used as Priority 1** | Used as Priority 1 |

Code: `ChipFamilyViewModelBase.OnSelectedChipChanged()` only calls `SaveLastSelectedChipToRegistry()` when `CurrentMode != UserMode`.

### Display Differences

| | User Mode | Engineering / BackDoor |
|---|-----------|----------------------|
| Detected chip name | Base name only (e.g., "M8322") | Full name (e.g., "M8322CA") |
| Log privacy | Register addresses/values hidden | Full details shown |
| Verify Chip button | Primary selection method | Optional re-identification |

---

## eFuse Burn Group

The eFuse Burn Group is a UI panel in the MXXXX navigation sidebar, visible only in **Programming** mode (see [UI Visibility by Mode](#ui-visibility-by-mode)). It provides two burn operations:

- **Burn 1 Byte** — burns the currently selected register using the A7 command
- **Burn Bytes** — burns multiple bytes from a start address using the A8 command

### Write Enable Register (0x85)

Before any eFuse burn, register `0x85` must be set to `0x01` to enable writing. After burn (or on abort), it must be set back to `0x00`.

```
Enable:  UART:setb:3\nA08501\n
Disable: UART:setb:3\nA08500\n
```

### Burn Process Sequence

```
1. User confirmation dialog (irreversible warning)
2. Pause WDT+Register polling loop (SemaphoreSlim gate)
   - Suppress auto write (IsSuppressingAutoWrite = true)
   - Disable auto verify (AutoVerify = false)
3. Pre-check VCC voltage: read 0x8E → abort if bits[7:6] != 0
4. Set write enable: write 0x01 to 0x85
5. Execute A7 (1 byte) or A8 (multiple bytes)
6. Delay 100ms (burn settle)
7. Disable write enable: write 0x00 to 0x85
8. Post-check VCC voltage: read 0x8E → notify if bits[7:6] != 0
9. Resume WDT+Register polling loop
   - Restore auto write (IsSuppressingAutoWrite = false)
   - Restore auto verify (AutoVerify = saved value)
```

### Polling Pause/Resume

The WDT polling loop uses a `SemaphoreSlim` gate (`_pollingPause`). When `PausePollingAsync()` is called, the semaphore is acquired, blocking the polling loop at the start of the next cycle. `ResumePolling()` releases it.

This avoids cancelling/restarting the entire polling loop (which would require re-initializing WDT, chip ID verify, GUI write, etc.).

---

## Implementation Reference

### Chip Identification

| Item | Location |
|------|----------|
| Chip ID decode | `Services/Hardware/MxxxxProtocolService.cs` → `DecodeChipId()` |
| Chip ID read | `Services/Interfaces/IMxxxxProtocolService.cs` → `ReadChipIdentificationAsync()` |
| eFuse burn status | `Services/Hardware/MxxxxProtocolService.cs` → `ReadEfuseBurnStatusAsync()` |
| eFuse burn command | `Services/Hardware/MxxxxProtocolService.cs` → `ProgramEfuseAsync()` |
| Verify Chip UI | `ViewModels/Families/MxxxxViewModel.cs` → `VerifyChipAsync()` |
| GPIO control | `Services/Interfaces/IMcuService.cs` → `SetGpioPinAsync()` |

### Operation Modes

| Item | Location |
|------|----------|
| XAML buttons | `Views/Families/MxxxxView.xaml` (line 68-70) |
| ViewModel commands | `ViewModels/Families/MxxxxViewModel.cs` → `EnterMxxxxProgramming()`, `EnterMxxxxOnline()`, `OfflineMxxxxMode()` |
| Mode switch handler | `ViewModels/Families/MxxxxViewModel.cs` → `HandleModeSwitchAsync()` |
| Mode state machine | `Services/Hardware/MxxxxOperationService.cs` → `SetModeAsync()` |
| Task launcher | `Services/Hardware/MxxxxOperationService.cs` → `StartModeTasks()` |
| RPM polling loop | `Services/Hardware/MxxxxOperationService.cs` → `RpmPollingLoop()` |
| RPM data read | `Services/Hardware/MxxxxSpecificStrategy.cs` → `ReadRpmRawDataAsync()` |
| Force exit | `Services/Hardware/MxxxxOperationService.cs` → `ForceExitAsync()` |
| Mode enum | `Models/MxxxxOperationMode.cs` |
| UI visibility | `ViewModels/Families/MxxxxViewModel.cs` → `ShowBankStatus`, `ShowCrcDisplay` |
| CRC visibility forwarding | `ViewModels/MainViewModel.cs` → `ShowCrcDisplay` |

### PGM Entry Protocol

| Item | Location |
|------|----------|
| PGM entry command | `Services/Hardware/MxxxxProtocolService.cs` → `EnterProgrammingModeAsync()` |
| Strategy execution | `Services/Hardware/MxxxxSpecificStrategy.cs` → `ExecuteProgrammingPatternAsync()` |
| WDT initialization | `Services/Hardware/MxxxxOperationService.cs` → `InitializeWatchdogTimerAsync()` |
| GUI register write | `Services/Hardware/MxxxxOperationService.cs` → `WriteGuiValuesToChipAsync()` |
| A1 batch write | `Services/Hardware/MxxxxProtocolService.cs` → `WriteRegistersViaA1Async()` |
| Polling loop | `Services/Hardware/MxxxxOperationService.cs` → `WatchdogAndRegisterPollingLoop()` |
| Atomic WDT+Read | `Services/Hardware/MxxxxProtocolService.cs` → `ResetWdtAndReadRegistersAsync()` |
| Exit + PWM init | `Services/Hardware/MxxxxProtocolService.cs` → `ExitModeAndInitPwmAsync()` |
| Configuration model | `Models/MxxxxConfiguration.cs` |
| PGM options (JSON) | `Models/JsonModels.cs` → `PgmOptions`, `PgmPattern` enum |
| Pattern enum values | `PgmPattern.Legacy = 0`, `PgmPattern.Modern = 1`, `PgmPattern.Cascade = 2` |

### eFuse Burn Group

| Item | Location |
|------|----------|
| Burn UI (XAML) | `Views/Families/MxxxxView.xaml` → eFuse Burn Expander |
| BurnOneByte command | `ViewModels/Families/MxxxxViewModel.cs` → `BurnOneByte()` |
| BurnBytes command | `ViewModels/Families/MxxxxViewModel.cs` → `BurnBytes()` |
| Core burn logic | `ViewModels/Families/MxxxxViewModel.cs` → `ExecuteBurnAsync()` |
| Write enable (0x85) | `Services/Hardware/MxxxxProtocolService.cs` → `SetWriteEnableAsync()` |
| Polling pause/resume | `Services/Hardware/MxxxxOperationService.cs` → `PausePollingAsync()` / `ResumePolling()` |
| A7/A8 eFuse burn | `Services/Hardware/MxxxxProtocolService.cs` → `ProgramEfuseAsync()` |
| VCC voltage check | `Services/Hardware/MxxxxProtocolService.cs` → `ReadEfuseBurnStatusAsync()` |
