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

## 2. Default Parameter Values (`MxxxxConfiguration.cs`)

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

The ViewModel loads from `_mxxxConfigService.CurrentConfig` at construction, so the **config file values** are the actual runtime defaults.

## 3. WDT Setup (`MxxxxProtocolService.cs:456-481`)

After PGM entry succeeds, WDT is set up in two steps:

**Step 1** - Write timer value to register 0x84 via A0 command:

```
UART:setb:3
A084{timerValue:X2}
```

(e.g., `A0840A` for timer value 10 = 1250ms)

**Step 2** - Send A4 to confirm WDT setup:

```
UART:setb:1
A4
```

## 3.5. Auto Reload Off (`MxxxxProtocolService.cs:483-499`)

After WDT setup, disable auto-reload by writing 0x01 to register 0x86:

```
UART:setb:3
A08601
```

This must happen **before** the periodic WDT A4 reset loop starts.

## 4. Periodic WDT Reset and Polling Registers (`ProgrammingModeViewModel.cs:137-165`)

A background loop sends A4 and polling registers between `registerPollingIntervalMs` interval:

```
UART:setb:1
A4
```

This keeps the chip alive in programming mode.

## 5. Exit PGM - Two Options

**Option A** - Simple A5 exit (`ProgrammingModeViewModel.cs:92-99`):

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

On non-User Mode (BackDoor/Engineering), a dialog prompts whether to reset auto-reload (0x86 = 0x00) before sending the exit command. In User Mode, no prompt is shown.

## 6. Complete Flow

```
1. Enter PGM:       M8XXX:pgm:0:115200:100:100:3:1000:1000:50:1000:0  → ACK
2. Set WDT:         UART:setb:3  A0840A                                → (no response)
3. Confirm WDT:     UART:setb:1  A4                                    → (no response)
4. Auto-reload off: UART:setb:3  A08601                                → (no response)
5. Keep alive & polling registers:  UART:setb:1  A4  (every 500ms loop)
7. (Non-User Mode)  UART:setb:3  A08600  ← optional, prompted via dialog
8. Exit PGM:        UART:setb:1  A5  PWM:init:0:0:0:1000
```

## 7. JSON Chip Definition (`PgmOptions`)

```json
{ "pattern": "legacy", "cascadable": false }
```

- `pattern`: determines mode integer (legacy=0, modern=1, cascade=2)
- `cascadable`: stored but only used by `MxxxxSpecificStrategy` for info
- Default pattern is `"legacy"` (`JsonModels.cs:75`)
