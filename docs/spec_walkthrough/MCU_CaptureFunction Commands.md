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
- CDC Response: `Init Capture <ch> OK` or `Init Capture <ch> Fail`

### `CAP:pole` - Set Pole Number

```
CAP:pole:ch:poleNumber
```

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `ch` | uint8 | (required) | Channel: `0` or `1` |
| `poleNumber` | uint8 | `4` (initial) | Number of FG edges per mechanical revolution |

- The capture ISR accumulates FG periods over `poleNumber` edges to calculate one full mechanical revolution period.
- CDC Response: `pole = <value>` or `Set ch <ch> pole number Fail`

#### How `poleNumber` Works

The timer is configured with CH1 and CH2 capturing opposite edges of the same FG signal (e.g., CH1 = falling, CH2 = rising). Every edge (both rising and falling) triggers `CaptureCallbackMotor` and increments `poleCounter`. When `poleCounter == poleNumber`, the ISR considers one full mechanical revolution complete and sends the accumulated period to the stream buffer.

**Edge counting logic** (`CaptureFunction.c:263-291`):

```
                poleNumber = 4 (default)

FG signal:  ────┐     ┌─────┐     ┌─────┐     ┌─────┐     ┌────
                │     │     │     │     │     │     │     │
                └─────┘     └─────┘     └─────┘     └─────┘

Edges:          F  R  F  R  F  R  F  R  F  R  F  R  F  R
poleCounter:    1  2  3  4  1  2  3  4  1  2  3  4
                         ^send          ^send          ^send

                F = falling edge (CH1)
                R = rising edge (CH2)
```

- `poleCounter` increments on **every** edge callback (both CH1 and CH2).
- `poleNumber = 4` means 4 edges = 2 complete FG cycles per measurement.
- The accumulated `period` sums both half-periods: CH1 adds `period - width`, CH2 adds `width`.
- The first capture after `CaptureStart()` is sent immediately (single-edge period) regardless of `poleNumber`, then accumulation begins.

**Relationship to motor poles:**

| Motor FG Poles | Edges per Revolution | `poleNumber` Setting |
|---------------|---------------------|---------------------|
| 1 pole pair | 2 edges | `2` |
| 2 pole pairs | 4 edges | `4` (default) |
| 3 pole pairs | 6 edges | `6` |
| 4 pole pairs | 8 edges | `8` |

**RPM formula (host side):**

```
RPM = 60,000,000 / period_us
```

Since `poleNumber` edges span exactly one mechanical revolution, the accumulated `period` already represents the full revolution time. No additional division by pole count is needed — it is already factored in by the ISR accumulation.

### `CAP:edge` - Set Capture Edge

```
CAP:edge:ch:value
```

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `ch` | uint8 | (required) | Channel: `0` or `1` |
| `value` | int8 | (required) | `0` = rising edge, `-1` = falling edge |

- Modifies CCER register directly (live edge change without re-init).
- CDC Response: `Set ch <ch> edge= <value>` or `Set ch <ch> edge Fail`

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

- CDC Response: `Run Capture <ch> OK`

### `CAP:stop` - Stop Capture

```
CAP:stop:ch
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `ch` | uint8 | Channel to stop: `0` or `1` |

- Stops capture interrupts (CH1, CH2, and update).
- CDC Response: `Stop Capture`

### `CAP:debug` - Enable/Disable Debug

```
CAP:debug:ch:value
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `ch` | uint8 | Channel: `0` or `1` |
| `value` | uint8 | `0` = disable, `1` = enable |

- When enabled, the trigger pin toggles on capture/update events for oscilloscope observation.
- CDC Response: _(none)_

### `CAP:test` - Built-in Self-Test

```
CAP:test:start    # Start self-test
CAP:test:stop     # Stop self-test
```

**`start`**: Initializes CH0 with 2 poles, enables debug, starts capture, then starts PWM at 28800 Hz / 50% duty. Reports `First FG time`.

**`stop`**: Stops PWM (duty=0) and stops both capture channels.

- CDC Response: `First FG time = <n> us` (start only, stop has no response)

---

## Two Communication Channels

The CaptureFunction uses two independent USB communication channels for different purposes:

| Channel | Protocol | Direction | Purpose |
|---------|----------|-----------|---------|
| **USB CDC** | Text (virtual COM port) | MCU -> Host | Command acknowledgement / status responses |
| **USB HID** | Binary (64-byte reports) | MCU -> Host | Real-time measurement data streaming |

CDC carries text responses from `ParseCaptureCommand()`. HID carries binary measurement data from ISR callbacks. They operate independently and never interfere with each other.

---

## CDC Response Details

### Transmission Flow

```
ParseCaptureCommand()
    |
    | UsbCdcPrintf(100, format, ...)         // CaptureFunction.c
    v
xSemaphoreTake(xCdcTxSemaphore)             // UsbFunction.c:435
    |
    | vsnprintf(cdcTxBuffer[512], ...)       // UsbFunction.c:440
    v
UsbCdcSendDataToStream()                    // UsbFunction.c:337
    |
    | if (!isCdcConnected) return 0;         // Connection guard
    | xStreamBufferSend(cdcTxStreamBufferHandle, ...)
    v
CdcTxTask (Priority 3)                      // TaskFunction.c:349
    |
    | xStreamBufferReceive(cdcTxStreamBufferHandle, txBuffer[1024], portMAX_DELAY)
    | CDC_Transmit(0, txBuffer, len)
    v
USB CDC endpoint -> Host COM port
    |
    | (TX complete ISR)
    v
CDC_TransmitCplt() -> CdcTxClpCallback()    // CallbackFunction.c:66
    |
    | isCdcTx = 0;
    | vTaskNotifyGiveFromISR(cdcTxTaskHandle)
    v
CdcTxTask wakes up for next packet
```

### Complete CDC Response Table

| Command | Condition | CDC Response | Source Line |
|---------|-----------|-------------|-------------|
| `CAP:init:ch` | ch <= 1 | `"Init Capture %d OK\n"` | :429 |
| `CAP:init:ch` | ch > 1 | `"Init Capture %d Fail\n"` | :406 |
| `CAP:pole:ch:n` | ch <= 1 | `"pole = %d\n"` | :443 |
| `CAP:pole:ch:n` | ch > 1 | `"Set ch %d pole number Fail\n"` | :439 |
| `CAP:edge:ch:val` | ch <= 1 | `"Set ch %d edge= %d\n"` | :458 |
| `CAP:edge:ch:val` | ch > 1 | `"Set ch %d edge Fail\n"` | :453 |
| `CAP:run:...` | success | `"Run Capture %d OK\n"` | :550 |
| `CAP:stop:ch` | ch <= 1 | `"Stop Capture\n"` | :564 |
| `CAP:stop:ch` | ch > 1 | `"Init debug %d Fail\n"` | :559 |
| `CAP:debug:ch:val` | any | _(no CDC response)_ | — |
| `CAP:test:start` | after 10ms | `"First FG time = %d us\n"` | :601 |
| `CAP:test:stop` | any | _(no CDC response)_ | — |

### CDC Characteristics

| Parameter | Value |
|-----------|-------|
| Timeout per call | 100 ticks |
| Formatting buffer | 512 bytes (static `cdcTxBuffer`) |
| Stream buffer | 1024 bytes (`cdcTxStreamBufferHandle`) |
| Thread safety | `xCdcTxSemaphore` mutex |
| Connection guard | `isCdcConnected` flag prevents buffer fill-up when host disconnected |
| TX notification | `ulTaskNotifyTake()` event-driven (not polling), <1us latency |

---

## HID Measurement Data Flow

### Architecture

```
Motor FG Signal -> Timer Input Capture (TIM2/TIM5)
    |
    | HAL_TIM_IC_CaptureCallback()
    v
CaptureCallbackPtr -> CaptureCallbackMotor()     // CaptureFunction.c:203
    |
    | (or on timer overflow)
    v
UpdateCallbackPtr -> UpdateCallbackMotor()        // CaptureFunction.c:305
    |
    | xStreamBufferSendFromISR(captureStreamHandler, &capture_data[i], 16)
    v
captureStreamHandler (128-byte FreeRTOS StreamBuffer, trigger level = 1)
    |
    | xStreamBufferReceive() — up to 48 bytes (3 measurements)
    v
CaptureTask (Priority 3, infinite loop)           // TaskFunction.c:476
    -> PopCaptureData(1)                           // CaptureFunction.c:369
    |
    | UsbHidPrintsH(10, 0xAA, 0x00, buffer, xReceivedBytes)
    v
UsbHidPrintsH()                                   // UsbFunction.c:138
    |
    | xSemaphoreTake(xCmdTxSemaphore)
    | report[0] = 0xAA    (capture data header)
    | report[1] = len     (payload length)
    | report[2] = 0x00    (type)
    | memcpy(report+3, data, len)
    | UsbHidSendReport(report)
    v
USB HID endpoint -> Host Application (64-byte report)
```

### Data Sources (ISR Context)

Two ISR callbacks produce capture data and send it to the stream buffer:

#### `CaptureCallbackMotor` (Input Capture ISR)

Triggered on FG signal edges (CH1 / CH2):

- **First capture** (`isFisrtCaptured == 0`, CH1 only):
  - Records the initial FG period (`CCR1+1`) and sends immediately.
  - Sets `width = 0` (no width measurement on first capture).
  - Accumulates `firstFgTime` for self-test reporting.
- **Subsequent captures**:
  - Accumulates period across both edges: CH1 adds `period - width` (low half-period), CH2 adds `width` (high half-period). This reconstructs the total elapsed time.
  - Increments `poleCounter` on every edge (both CH1 and CH2).
  - When `poleCounter == poleNumber`, one full mechanical revolution is complete — sends the accumulated period and resets the counter.

#### `UpdateCallbackMotor` (Timer Overflow ISR)

Triggered when the timer overflows (motor stalled or very low RPM):

- Records the full ARR period (`ARR+1`) as the measurement.
- Checks FG pin level to determine pulse width (HIGH = full period, LOW = 0).
- Resets `poleCounter` to 0.
- Always sends data regardless of `isFisrtCaptured` state.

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

**Field details:**

| Field | Written By | Notes |
|-------|-----------|-------|
| `period` | `CaptureCallbackMotor`, `UpdateCallbackMotor` | Accumulated FG period or ARR+1 on overflow |
| `width` | `CaptureCallbackMotor` (first=0), `UpdateCallbackMotor` | Pulse width; on overflow: full period if FG HIGH, 0 if LOW |
| `mV` | `CaptureCallbackMotor`, `UpdateCallbackMotor` | Supply voltage from `adc_config.vin_mV` (big-endian); 0 if ADC monitor task not running |
| `mA` | _(not written)_ | Reserved for current — currently always 0 |
| `time_ms` | `CaptureCallbackMotor`, `UpdateCallbackMotor` | Upper nibble encodes channel, lower 28 bits for timestamp |

> **Note:** The `mV` field is populated from `adc_config.vin_mV` (pre-computed by `AdcMonitorTask` in big-endian byte order, no float math in ISR). If `IsAdcMonitorRunning()` returns 0 (ADC task not started), `mV` is set to 0. The `mA` field remains reserved (always 0). Start the ADC monitor via `ADC:init` before capture to get voltage data. The host must byte-swap `mV` on little-endian platforms.

**`time_ms` upper nibble encoding:**

| Nibble | Value | Channel |
|--------|-------|---------|
| `0xA`  | `0xA0000000` | CH0 (TIM2, PA15) |
| `0xB`  | `0xB0000000` | CH1 (TIM5, PA1) |

### USB HID Packet Format

`PopCaptureData()` reads up to 3 measurements (48 bytes) from the stream buffer and sends them via `UsbHidPrintsH()`.

**HID Report (64 bytes):**

```
Byte [0]    : Header   = 0xAA (capture data identifier)
Byte [1]    : Length   = payload length (max 48 bytes for 3 measurements)
Byte [2]    : Type     = 0x00 (capture measurement)
Byte [3..63]: Payload  = CaptureData_Type structs (up to 3 per packet)
```

**Payload layout (up to 3 measurements per packet):**

```
Byte [3..6]   : period[0]    (uint32, LE)
Byte [7..10]  : width[0]     (uint32, LE)
Byte [11..12] : mV[0]        (uint16, BE) — supply voltage in mV (0 if ADC task not running)
Byte [13..14] : mA[0]        (uint16, LE) — reserved (always 0)
Byte [15..18] : time_ms[0]   (uint32, LE, upper nibble = channel)
Byte [19..34] : measurement[1] (same 16-byte layout)
Byte [35..50] : measurement[2] (same 16-byte layout)
Byte [51..63] : zero-padded
```

### `UsbHidPrintsH()` Transmission Details

The core HID sending function (`UsbFunction.c:138-195`):

1. **Ready check**: `IsHidReadyForTransmission()` — verifies USB device is configured and HID class data exists. Returns silently if not ready.
2. **Mutex**: `xSemaphoreTake(xCmdTxSemaphore, portMAX_DELAY)` — blocks until exclusive access.
3. **Packet construction**: Header (byte 0), length (byte 1), type (byte 2), payload (bytes 3-63).
4. **Multi-packet**: If payload > 61 bytes, splits into multiple 64-byte HID reports.
5. **Partial padding**: `memset` only zeros remaining bytes for partial packets (optimization).
6. **Per-packet timeout**: Retries with `vTaskDelay(1)` up to `ticksToWait` ticks. Aborts entire transfer on timeout.

### HID Header Comparison Across Subsystems

The firmware uses different HID headers to distinguish data sources:

| Header | Type | Source | Task |
|--------|------|--------|------|
| `0xA1` | `0x00` | Console / general text | ConsoleTask |
| `0xA3` | `0x00` | UART received data | UartTask |
| `0xAA` | `0x00` | **Capture measurement data** | CaptureTask |
| `0xB0` | `0x00` | I2C received data | I2cTask |

### Timing & Throughput Characteristics

| Parameter | Value | Source |
|-----------|-------|--------|
| Stream buffer size | 128 bytes = 8 measurements max queued | `CAPTURE_LEGNTH`, TaskFunction.c:114 |
| Stream trigger level | 1 byte (minimal latency) | TaskFunction.c:114 |
| Pop batch size | Up to 48 bytes (3 measurements) | CaptureFunction.c:374 |
| Pop timeout | 1 ms blocking wait | CaptureFunction.c:377 |
| HID send timeout | 10 ticks per report | CaptureFunction.c:378 |
| HID polling interval | 1 ms (Full Speed USB) | USB descriptor |
| CaptureTask priority | 3 (same as ConsoleTask, CdcTxTask) | TaskFunction.c:536 |
| CaptureTask stack | 384 words (1536 bytes) | TaskFunction.c:536 |
| **Max throughput** | ~3000 measurements/sec | 3 per packet x ~1000 packets/sec |

### RPM Calculation (Host Side)

The host application calculates RPM from the received data.

Since the ISR accumulates `poleNumber` edges before sending, the reported `period` already spans one full mechanical revolution. No division by pole count is needed:

```
RPM = 60 / (period * tick_time)
    = 60,000,000 / period          (when tick_time = 1 us)

Where:
  tick_time = (prescaler + 1) / timer_clock
            = 96 / 96,000,000 = 1 us  (default prescaler=95)
  period    = accumulated period value (in timer ticks) over poleNumber edges
```

If the host needs to calculate individual FG frequency instead:

```
fg_frequency = poleNumber / (period * tick_time)
             = poleNumber * 1,000,000 / period   (when tick_time = 1 us)
```

---

## Synchronization & Thread Safety

| Resource | Protection | Used By |
|----------|-----------|---------|
| `captureStreamHandler` | Lock-free stream buffer (ISR-safe) | ISR -> CaptureTask |
| `xCmdTxSemaphore` | Mutex (`portMAX_DELAY`) | `UsbHidPrintsH`, `UsbHidSendData` |
| `xCdcTxSemaphore` | Mutex (`portMAX_DELAY`) | `UsbCdcPrintf`, `UsbCdcPrints` |
| `cdcTxStreamBufferHandle` | Lock-free stream buffer | `UsbCdcSendDataToStream` -> `CdcTxTask` |
| `cdcTxTaskHandle` | Task notification | `CdcTxClpCallback` ISR -> `CdcTxTask` |
| `isCdcConnected` | Volatile flag | Connection guard in CDC send path |
| `IsHidReadyForTransmission()` | State check | HID readiness guard before every send |

---

## Design Notes

1. **Data loss risk** — The 128-byte stream buffer holds only 8 measurements. At high RPM with low pole count, the ISR could produce measurements faster than `PopCaptureData()` can consume them (limited by 1ms HID polling). If the buffer overflows, `xStreamBufferSendFromISR` silently drops data.

2. **CaptureTask tight loop** — The task calls `PopCaptureData(1)` continuously with a 1ms blocking timeout, efficiently yielding when no data is available while maintaining low latency when data arrives.

3. **Shared HID mutex** — `xCmdTxSemaphore` is shared across all HID senders (CaptureTask, ConsoleTask, UartTask, I2cTask). Heavy traffic on one channel can delay others.

4. **`mV` field from ADC** — The `mV` field is populated from `adc_config.vin_mV`, a `uint16_t` pre-computed by `AdcMonitorTask` in **big-endian** byte order (avoids float math in ISR). If the ADC monitor task is not running, `mV` is 0. The `mA` field remains reserved (always 0). The host must parse `mV` as big-endian (other fields remain little-endian).
