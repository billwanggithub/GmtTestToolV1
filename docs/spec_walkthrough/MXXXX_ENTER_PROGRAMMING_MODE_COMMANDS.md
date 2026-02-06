# MXXXX Enter Programming Mode - Command Sequences

## 1. PGM Entry (`MxxxxProtocolService.cs:64-91`)

The command sent to the USB HID transport is:

```
M8XXX:pgm:<mode>:<baud>:<high>:<low>:<retry>:<to>:<freq>:<duty>:<dur>:<exit>
```

**Note**: Line 80 uses the **integer** `mode` (0/1/2), **not** the string (`legacy`/`modern`/`cascade`). The `modeStr` variable on line 72-78 is only used for the log message on line 84, never in the actual command.

**Mode mapping** (used only for logging):

| Integer | String (log only) |
|---------|-------------------|
| 0 | legacy |
| 1 | modern |
| 2 | cascade |

**Response**: Expects `ACK` (success) or anything else = failure.

## 2. Default Parameter Values

### PGM Entry Parameters (`MxxxxConfiguration.cs:13-53`)

| Parameter | Config Default | ViewModel Default | Description |
|-----------|---------------|-------------------|-------------|
| `baud` | **115200** | 9600 | BaudRate |
| `high` | **100** ms | 1 | HighTimeMs |
| `low` | **100** ms | 20 | LowTimeMs |
| `retry` | 3 | 3 | RetryCount |
| `to` | 1000 ms | 1000 | RxTimeout |
| `freq` | 1000 Hz | 1000 | PwmFreqHz |
| `duty` | **50** % | 5 | PwmDutyPercent |
| `dur` | **1000** ms | 100 | PwmDurationMs |
| `exit` | 0 | 0 | ExitOnError |

The ViewModel loads from `_mxxxConfigService.CurrentConfig` at construction (`ProgrammingModeViewModel.cs:246-271`), so the **config file values** are the actual runtime defaults.

### WDT & Polling Parameters (`MxxxxConfiguration.cs:60-81`)

| Parameter | Config Default | ViewModel Default | Description |
|-----------|---------------|-------------------|-------------|
| `WatchdogTimerValue` | 10 | 10 | WDT value (unit: 125ms, written to 0x84). 10 = 1250ms |
| `IsPgmModeVerbose` | false | false | Enable verbose logging for A4/register polling |
| `RegisterPollingEnabled` | true | true | Enable register polling with CRC in PGM loop |
| `RegisterPollingIntervalMs` | 1000 ms | 1000 | Interval between WDT reset + polling cycles |
| `RpmRatio` | 1.0 | 1.0 | RPM multiplier (finalRPM = rawRPM x ratio) |

## 3. WDT Setup (`MxxxxProtocolService.cs:456-481`)

After PGM entry succeeds, WDT is set up. `SetWatchdogTimerAsync()` performs both steps internally:

**Step 1** - Write timer value to register 0x84 via A0 command (line 466):

```
UART:setb:3
A084{timerValue:X2}
```

(e.g., `A0840A` for timer value 10 = 1250ms. Unit is 125ms per step.)

**Step 2** - Send A4 to confirm WDT setup (line 473, uses `SendRawUartByteAsyncCore` to avoid reentrant lock deadlock):

```
UART:setb:1
A4
```

## 3.5. Write GUI Values to Non-Backdoor Registers (NEW)

After WDT setup and before disabling auto-reload, write the current GUI register values to the chip using the A1 batch write command. This ensures the chip starts the PGM loop with the same values the user sees in the register tree.

**Data collection:**

1. Iterate `RegisterTree` in `RegisterViewViewModel`
2. Collect all peripherals where `tag` does NOT contain `"backdoor"` (same logic as `GetNonBackdoorRegisters()`)
3. For each non-backdoor peripheral, gather registers sorted by address offset
4. Build a contiguous `byte[]` from each register's current `Register.Value`

**Command - A1 batch write:**

```
UART:setb:{3 + registerCount}
A1{baseAddress:X2}{registerCount:X2}{data[0]:X2}{data[1]:X2}...{data[N-1]:X2}
```

Example: 20 non-backdoor registers starting at 0x00 with values `[0x5A, 0x3C, ...]`:
```
UART:setb:23
A100145A3C...
```
(A1 = command, 00 = base address, 14 = 20 registers in hex, followed by 20 data bytes)

**Implementation flow:**

```
InitializeWatchdogTimerAsync()
  ↓ (WDT set up, A4 confirmed)
WriteGuiValuesToChipAsync()                          ← NEW
  ├─ Collect non-backdoor register values from GUI
  │   RegisterViewViewModel.GetNonBackdoorRegisterValues()  ← NEW method
  │   → returns (byte baseAddress, byte[] values)
  ├─ Send A1 command via MxxxxProtocolService.WriteMultipleBytesAsync()
  │   → M8XXX:awrite:{addr}:{len}:{hex}
  │   OR via UartOverHidService.WriteMultipleRegistersWithLengthAsync()
  │   → UART:setb:{3+N}  A1{addr}{len}{data...}
  └─ Log result (respecting ShouldHideRegisterDetails)
  ↓
SetAutoReloadOffAsync()
```

**Key interfaces:**

| Component | Role |
|-----------|------|
| `RegisterViewViewModel.GetNonBackdoorRegisterValues()` | New method: collects `(baseAddress, byte[])` from non-backdoor registers in GUI |
| `MxxxxProtocolService.WriteMultipleBytesAsync(addr, data)` | Existing: sends `M8XXX:awrite` → A1 command |
| `MxxxxOperationService.InitializeWatchdogTimerAsync()` | Modified: calls write after WDT, before auto-reload off |

**Error handling:**
- If write fails, log warning but do NOT abort PGM entry (WDT is already active)
- If no non-backdoor registers found, skip silently

## 3.6. Auto Reload Off (`MxxxxProtocolService.cs:488-505`)

After writing GUI values, disable auto-reload by writing 0x01 to register 0x86 (line 495):

```
UART:setb:3
A08601
```

This must happen **before** the periodic WDT A4 reset loop starts.

## 4. Periodic WDT Reset and Register Polling

Two implementations exist:

### 4a. Simple Loop (`ProgrammingModeViewModel.cs:146-174`)

A background loop sends A4 every **500ms**:

```
UART:setb:1
A4
```

- Verbose mode controlled by `IsPgmModeVerbose` (line 157)
- Silent flag suppresses transport-level logging when verbose is off (line 155)

### 4b. Enhanced Loop (`MxxxxOperationService.cs:267-397`)

A unified watchdog + register polling loop with dynamic configuration:

**Each cycle:**

1. **Send A4** (WDT reset, mandatory) - line 320
2. **Wait 10ms** for A4 to complete - line 334
3. **Clear UART RX buffer** to avoid stale data - line 337
4. **Read registers via A3** (optional, if `RegisterPollingEnabled` = true) - lines 340-368:
   ```
   UART:setb:3
   A3{baseAddress:X2}{registerCount:X2}
   ```
   Response is used to compute CRC-16-CCITT, raised via `RegisterCrcUpdated` event.
5. **Update non-backdoor register values to GUI** (NEW) - after A3 data is received:
   - Raise a new `RegisterDataUpdated` event carrying the raw `byte[]` from step 4
   - `ProgrammingModeViewModel` subscribes and forwards to `RegisterViewViewModel`
   - `RegisterViewViewModel` maps each byte to its corresponding `RegisterItemViewModel`:
     1. Iterate `RegisterTree` → find all peripherals where `tag` does NOT contain `"backdoor"` (case-insensitive)
     2. For each non-backdoor peripheral, match `byte[i]` to registers by sequential address offset from `baseAddress`
     3. Call `register.SetValueFromHardware(byteValue)` to update value **without** triggering AutoWrite
     4. Call `registerItem.CheckValueChange()` to update the change indicator (red highlight)
   - Logging respects `ShouldHideRegisterDetails()`: MXXXX + User Mode logs only register names, other modes log full address + value
   - Runs on UI thread via `Dispatcher` to safely update bound properties
6. **Wait `RegisterPollingIntervalMs`** (dynamic, read from config each cycle) - line 371

**Step 5 detail - Data mapping:**

```
A3 response byte[] (length = registerCount from "General" peripheral):
  byte[0] → register at baseAddress + 0x00
  byte[1] → register at baseAddress + 0x01
  byte[2] → register at baseAddress + 0x02
  ...
  byte[N-1] → register at baseAddress + (N-1)

Non-backdoor filtering:
  RegisterTree
    ├─ Peripheral (tag="General")  ← ✅ include: update these registers
    ├─ Peripheral (tag="Config")   ← ✅ include: update if address range overlaps
    ├─ Peripheral (tag="backdoor") ← ❌ skip: never update
    └─ ...
```

**Step 5 detail - Key interfaces:**

| Component | Role |
|-----------|------|
| `IMxxxxOperationService.RegisterDataUpdated` | New event: `EventHandler<byte[]>` carrying raw A3 bytes |
| `ProgrammingModeViewModel` | Subscribes to event, dispatches to RegisterViewViewModel |
| `RegisterViewViewModel.UpdateRegistersFromPolledData(byte[], int baseAddress)` | New method: maps bytes → RegisterItemViewModels |
| `RegisterModel.SetValueFromHardware(uint)` | Existing: updates value without triggering AutoWrite |
| `RegisterItemViewModel.CheckValueChange()` | Existing: updates red/green change indicator |

**Features:**
- **Dynamic config updates**: Polling interval, verbose mode, and register polling toggle are read from `_configService.CurrentConfig` every cycle (lines 301-303), so changes take effect without restart
- **Config change logging**: Logs when any config value changes between cycles (lines 306-315)
- **A3 timeout exit**: If `ReadMultipleBytesAsync` returns null (1s timeout), the loop calls `ForceExitAsync()` to auto-exit PGM mode (lines 357-362)
- **Failure detection**: After 3 consecutive cycle failures, auto-exits PGM mode via `ForceExitAsync()` (lines 550-558)
- **GUI sync**: Non-backdoor register values are updated in the register tree every polling cycle, keeping the UI in sync with hardware state

## 5. Exit PGM - Two Options

Both options stop the WDT loop and prompt for auto-reload reset first.

**Option A** - Simple A5 exit (`ProgrammingModeViewModel.cs:96-103`):

```
UART:setb:1
A5
```

**Option B** - Exit + PWM re-init (`MxxxxProtocolService.cs:93-114`):

```
UART:setb:1
A5
PWM:init:0:0:0:{freq}
```

Where `freq` comes from `MCU Timer 0`'s current frequency (default 1000 Hz).

**Auto-Reload Reset Prompt** (`ProgrammingModeViewModel.cs:195-211`):

On non-User Mode (BackDoor/Engineering), a dialog prompts whether to reset auto-reload (0x86 = 0x00) before sending the exit command. In User Mode, no prompt is shown.

**Force Exit** (`MxxxxOperationService.cs:561-579`):

On communication failure (A3 timeout or 3 consecutive failures), the system automatically:
1. Cancels the polling loop
2. Sends A5 + PWM init via `ExitModeAndInitPwmAsync()`
3. Shows a warning dialog on the UI thread

## 6. Complete Flow

```
1. Enter PGM:        M8XXX:pgm:0:115200:100:100:3:1000:1000:50:1000:0  → ACK
2. Set WDT:          UART:setb:3  A0840A                                → (no response)
3. Confirm WDT:      UART:setb:1  A4                                    → (no response)
4. Write GUI values:  UART:setb:{3+N}  A1{addr}{N:X2}{data...}          → (no response)
   → Collect non-backdoor register values from RegisterTree, send via A1
5. Auto-reload off:  UART:setb:3  A08601                                → (no response)
6. Keep-alive loop (every RegisterPollingIntervalMs):
   6a. WDT reset:    UART:setb:1  A4                                    → (no response)
   6b. Clear RX buffer
   6c. [Optional]    UART:setb:3  A3{addr}{len}                         → register data
       → Compute CRC-16-CCITT on response
   6d. [If 6c]       Update non-backdoor registers in GUI               → SetValueFromHardware()
       → Map byte[] to RegisterTree, skip tag="backdoor" peripherals
7. (Non-User Mode)   UART:setb:3  A08600  ← optional, prompted via dialog
8. Exit PGM:         UART:setb:1  A5  PWM:init:0:0:0:1000
```

## 7. JSON Chip Definition (`PgmOptions`)

```json
{ "pattern": "legacy", "cascadable": false }
```

- `pattern`: determines mode integer (legacy=0, modern=1, cascade=2)
- `cascadable`: stored but only used by `MxxxxSpecificStrategy` for info
- Default pattern is `"legacy"` (`JsonModels.cs:75`)

## 8. Reentrant Lock Safety

`MxxxxProtocolService` uses `SemaphoreSlim` for thread safety. Two versions of the raw byte send method exist:

- **`SendRawUartByteAsync()`** (line 565): Public, acquires lock
- **`SendRawUartByteAsyncCore()`** (line 550): Private, no lock — used by `SetWatchdogTimerAsync()` (line 473) which already holds the lock

This "Core" pattern prevents deadlock when `SetWatchdogTimerAsync` needs to send A4 after writing to 0x84 within a single locked section.

See: `docs/DEADLOCK_FIX_SENDRAWUARTBYTEASYNC.md`
