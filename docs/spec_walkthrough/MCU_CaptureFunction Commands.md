# CaptureFunction Parser Commands

Command prefix: `CAP`
Source: `MotorTestTool/Functions/CaptureFunction.c` - `ParseCaptureCommand()`

## Commands Overview

| Command | Syntax | Description |
|---------|--------|-------------|
| `init`  | `CAP:init:ch[:prescaler[:period[:edge]]]` | Initialize capture timer |
| `pole`  | `CAP:pole:ch:poleNumber` | Set pole number for a channel |
| `edge`  | `CAP:edge:ch:value` | Set capture edge polarity |
| `run`   | `CAP:run[:mode[:ch[:duty[:delay[:vth]]]]]` | Start capture with PWM |
| `stop`  | `CAP:stop:ch` | Stop capture |
| `debug` | `CAP:debug:ch:value` | Enable/disable debug trigger |
| `test`  | `CAP:test:start` / `CAP:test:stop` | Built-in self-test |

---

## Command Details

### `CAP:init` - Initialize Capture Timer

```
CAP:init:ch[:prescaler[:period[:edge]]]
```

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `ch` | uint8 | (required) | Channel: `0` = TIM2 (PA15), `1` = TIM5 (PA1) |
| `prescaler` | uint32 | `95` | Timer prescaler (96 MHz / (95+1) = 1 MHz => 1 us resolution) |
| `period` | uint32 | `999999` | Timer auto-reload value (ARR), also used as timeout in us |
| `edge` | int8 | `-1` | `-1` = falling edge, `0` = rising edge |

- Resets callback pointers to `CaptureCallbackMotor` and `UpdateCallbackMotor`.
- Configures TIM2/TIM5 in input capture slave-reset mode.
- Response: `Init Capture <ch> OK` or `Init Capture <ch> Fail`

### `CAP:pole` - Set Pole Number

```
CAP:pole:ch:poleNumber
```

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `ch` | uint8 | (required) | Channel: `0` or `1` |
| `poleNumber` | uint8 | `4` (initial) | Number of FG poles per mechanical revolution |

- The capture ISR accumulates FG periods over `poleNumber` edges to calculate one full mechanical revolution period.
- Response: `pole = <value>`

### `CAP:edge` - Set Capture Edge

```
CAP:edge:ch:value
```

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `ch` | uint8 | (required) | Channel: `0` or `1` |
| `value` | int8 | (required) | `0` = rising edge, `-1` = falling edge |

- Modifies CCER register directly (live edge change without re-init).
- Response: `Set ch <ch> edge= <value>`

### `CAP:run` - Start Capture with PWM

```
CAP:run[:mode[:ch[:duty[:delay[:vth]]]]]
```

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `mode` | uint8 | `0` | `0` = PWM on/off, `1` = power-up mode (waits for voltage threshold) |
| `ch` | uint8 | `0` | Capture channel: `0` = TIM2, `1` = TIM5 |
| `duty` | float | previous | PWM duty cycle (0~100%). Values >100 or <0 are ignored |
| `delay` | uint16 | `0` | Delay in ms after PWM start before capture begins |
| `vth` | float | `1.0` | Voltage threshold (V) for power-up mode (mode=1 only) |

**Behavior:**
1. Sets trigger pin HIGH.
2. Starts PWM on both channels with specified duty.
3. If `mode=1`: waits up to 5000 ms for supply voltage to exceed `vth`.
4. Waits `delay` ms.
5. Clears capture state and starts input capture.
6. Sets trigger pin LOW.

- Response: `Run Capture <ch> OK`

### `CAP:stop` - Stop Capture

```
CAP:stop:ch
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `ch` | uint8 | Channel to stop: `0` or `1` |

- Stops capture interrupts (CH1, CH2, and update).
- Response: `Stop Capture`

### `CAP:debug` - Enable/Disable Debug

```
CAP:debug:ch:value
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `ch` | uint8 | Channel: `0` or `1` |
| `value` | uint8 | `0` = disable, `1` = enable |

- When enabled, the trigger pin toggles on capture/update events for oscilloscope observation.

### `CAP:test` - Built-in Self-Test

```
CAP:test:start    # Start self-test
CAP:test:stop     # Stop self-test
```

**`start`**: Initializes CH0 with 2 poles, enables debug, starts capture, then starts PWM at 28800 Hz / 50% duty. Reports `First FG time`.

**`stop`**: Stops PWM (duty=0) and stops both capture channels.

---

## Measurement Data Flow to USB HID

### Architecture

```
Timer ISR (TIM2/TIM5)
    |
    | xStreamBufferSendFromISR()
    v
captureStreamHandler (128-byte FreeRTOS StreamBuffer)
    |
    | xStreamBufferReceive()
    v
CaptureTask -> PopCaptureData()
    |
    | UsbHidPrintsH(10, 0xAA, 0x00, buffer, length)
    v
USB HID (64-byte reports)
```

### Data Sources (ISR Context)

Two ISR callbacks produce capture data and send it to the stream buffer:

#### `CaptureCallbackMotor` (Input Capture ISR)

Triggered on FG signal edges (CH1 / CH2):

- **First capture** (`isFisrtCaptured == 0`): Records the initial FG period and sends immediately.
- **Subsequent captures**: Accumulates period across both edges (rising + falling). When `poleCounter` reaches `poleNumber`, one full mechanical revolution is complete - sends the accumulated period.

#### `UpdateCallbackMotor` (Timer Overflow ISR)

Triggered when the timer overflows (motor stalled or very low RPM):

- Records the full ARR period as the measurement.
- Checks FG pin level to determine pulse width (HIGH = full period, LOW = 0).

### Data Structure: `CaptureData_Type` (16 bytes, packed)

```c
typedef struct __attribute__((packed)) {
    uint32_t period;    // [0..3]  FG period in timer ticks (1 us @ prescaler=95)
    uint32_t width;     // [4..7]  FG pulse width in timer ticks
    uint16_t mV;        // [8..9]  Supply voltage in millivolts
    uint16_t mA;        // [10..11] Current in milliamps
    uint32_t time_ms;   // [12..15] Timestamp with channel tag in upper nibble
} CaptureData_Type;    // Total: 16 bytes
```

**`time_ms` upper nibble encoding:**

| Nibble | Channel |
|--------|---------|
| `0xA`  | CH0 (TIM2) |
| `0xB`  | CH1 (TIM5) |

### USB HID Packet Format

`PopCaptureData()` reads up to 3 measurements (48 bytes) from the stream buffer and sends them via `UsbHidPrintsH()`.

**HID Report (64 bytes):**

```
Byte [0]    : Header   = 0xAA (capture data identifier)
Byte [1]    : Length    = payload length (max 61 bytes)
Byte [2]    : Type     = 0x00
Byte [3..63]: Payload  = CaptureData_Type structs (up to 3 per packet)
```

**Payload layout (up to 3 measurements per packet):**

```
Byte [3..6]   : period[0]    (uint32, LE)
Byte [7..10]  : width[0]     (uint32, LE)
Byte [11..12] : mV[0]        (uint16, LE)
Byte [13..14] : mA[0]        (uint16, LE)
Byte [15..18] : time_ms[0]   (uint32, LE, upper nibble = channel)
Byte [19..34] : measurement[1] (same layout)
Byte [35..50] : measurement[2] (same layout)
Byte [51..63] : zero-padded
```

### Timing Characteristics

- **Stream buffer**: 128 bytes = up to 8 queued measurements
- **Pop rate**: `PopCaptureData` blocks for up to 1 ms (`pdMS_TO_TICKS(1)`) waiting for data
- **HID send timeout**: 10 ticks
- **HID polling interval**: 1 ms (Full Speed USB)
- **Max throughput**: ~3 measurements per HID packet, ~1000 packets/sec = ~3000 measurements/sec

### RPM Calculation (Host Side)

The host application calculates RPM from the received data:

```
frequency = 1 / (period * tick_time)
RPM = frequency * 60 / poleNumber

Where:
  tick_time = (prescaler + 1) / timer_clock
            = 96 / 96,000,000 = 1 us  (default prescaler=95)
  period    = captured period value (in timer ticks)
```

### CDC Responses

In addition to HID measurement data, text responses are sent via USB CDC (virtual COM port) for command acknowledgement:

| Response | Meaning |
|----------|---------|
| `Init Capture <ch> OK` | Timer initialized successfully |
| `Init Capture <ch> Fail` | Invalid channel number |
| `pole = <n>` | Pole number set |
| `Set ch <ch> edge= <n>` | Edge polarity changed |
| `Run Capture <ch> OK` | Capture started |
| `Stop Capture` | Capture stopped |
| `First FG time = <n> us` | Self-test first FG time measurement |
