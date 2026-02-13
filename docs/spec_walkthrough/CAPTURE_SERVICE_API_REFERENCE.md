# ICaptureService API Reference & Testing Guide

Standalone capture service for MCU `CAP:xxx` text commands and measurement data events.
Provides a clean, DI-injectable API for FG signal measurement (RPM).

---

## Table of Contents

- [Architecture](#architecture)
- [Data Model: CaptureData](#data-model-capturedata)
- [API Reference](#api-reference)
  - [Events](#events)
  - [Properties](#properties)
  - [Subscription Methods](#subscription-methods)
  - [Command Methods](#command-methods)
  - [Compound Methods](#compound-methods)
- [RPM Moving Average](#rpm-moving-average)
- [DI Registration](#di-registration)
- [Programmatic Usage Examples](#programmatic-usage-examples)
- [GUI Testing (CaptureTestWindow)](#gui-testing-capturetestwindow)
  - [Opening the Window](#opening-the-window)
  - [GUI Layout](#gui-layout)
  - [Test Scenarios](#test-scenarios)
- [MCU Command Reference](#mcu-command-reference)
- [Measurement Data Flow](#measurement-data-flow)
- [RPM Calculation](#rpm-calculation)
- [Thread Safety](#thread-safety)
- [Troubleshooting](#troubleshooting)
- [File Index](#file-index)

---

## Architecture

```
ViewModel / Consumer
    |
    | inject ICaptureService
    v
CaptureService
    |
    |-- SubscribeMeasurementData() --> HidReportParser.MeasurementDataReceived
    |                                      |
    |                                      v
    |                               CaptureData event --> Consumer
    |
    |-- InitAsync / RunAsync / StopAsync / ...
    |       |
    |       | UartChannelLock (shared SemaphoreSlim)
    |       v
    |   ITransportLayer.SendCommandAsync("CAP:xxx\n")
    |       |
    v       v
  UsbHidTransport --> USB HID Device --> MCU
```

**Key design decisions:**
- **Plain text commands** - CAP commands are sent as `"CAP:xxx\n"`, no `UART:setb` wrapping
- **Shared lock** - Uses `UartChannelLock.Lock` (same `SemaphoreSlim` as `MxxxxProtocolService`) to prevent command interleaving
- **Transient DI** - Each consumer gets its own instance with independent subscription state
- **Standalone module** - No dependency on `MxxxxViewModel`; can be injected anywhere

---

## Data Model: CaptureData

`Models/CaptureData.cs`

```csharp
public record CaptureData(uint Period, uint Width, ushort BusVoltage, short ShuntVoltage, uint TimeMs)
```

### Constructor Parameters

| Parameter | Type | Description |
|-----------|------|-------------|
| `Period` | `uint` | FG period in timer ticks (1 us @ prescaler=95) |
| `Width` | `uint` | FG pulse width in timer ticks |
| `BusVoltage` | `ushort` | Supply voltage in millivolts (from `adc_config.vin_mV`; 0 if ADC monitor not running — see `ADC:init`) |
| `ShuntVoltage` | `short` | Reserved for current in milliamps (currently always 0) |
| `TimeMs` | `uint` | Timestamp with channel tag in upper nibble |

### Computed Properties

| Property | Type | Description |
|----------|------|-------------|
| `Channel` | `int` | `0` (CH0/TIM2), `1` (CH1/TIM5), or `-1` (unknown). Decoded from upper nibble: `0xA`=CH0, `0xB`=CH1 |
| `TimestampMs` | `uint` | Timestamp in ms (lower 28 bits of `TimeMs`) |
| `IsNoSignal` | `bool` | `true` if `Period == 0xFFFFFFFF` or `Period >= 1_000_000` (motor stalled / timeout) |

---

## API Reference

### Events

#### `MeasurementDataReceived`

```csharp
event EventHandler<CaptureData>? MeasurementDataReceived;
```

Fired for each measurement data block received from the MCU. Proxies the raw `HidReportParser.MeasurementDataReceived` tuple into a typed `CaptureData` record.

**Rate:** Up to ~3000 events/sec (3 measurements per HID packet, ~1000 packets/sec).

### Properties

#### `IsSubscribed`

```csharp
bool IsSubscribed { get; }
```

`true` if currently subscribed to HID measurement data events.

### Subscription Methods

#### The Problem They Solve

Measurement data originates from `HidReportParser` deep inside the transport stack:

```
MCU --> USB HID --> HidDeviceInstance.ReportParser --> MeasurementDataReceived (raw tuple)
```

To receive this data directly, you would need to:
1. Cast `ITransportLayer` to `UsbHidTransport`
2. Navigate `UsbHidTransport.CurrentDevice.ReportParser`
3. Subscribe to `ReportParser.MeasurementDataReceived`

The subscription methods encapsulate all of this behind two simple calls.

#### `SubscribeMeasurementData()`

```csharp
bool SubscribeMeasurementData();
```

Subscribe to HID measurement data from the transport layer.

- **Returns:** `true` if subscription succeeded, `false` if HID transport/parser unavailable (e.g., not connected)
- **Thread safety:** Uses Snapshot Pattern to safely swap parser subscriptions
- **Idempotent:** Automatically unsubscribes from any previous parser before subscribing

**Internal step-by-step:**

```csharp
public bool SubscribeMeasurementData()
{
    // Step 1: Navigate to the parser
    var hidTransport = _transport as UsbHidTransport;       // cast ITransportLayer
    var parser = hidTransport?.CurrentDevice?.ReportParser;  // reach the parser
    if (parser == null) return false;  // USB not connected or wrong transport type

    // Step 2: Clean up previous subscription (Snapshot pattern)
    var oldParser = _subscribedParser;     // snapshot the field
    if (oldParser != null)
        oldParser.MeasurementDataReceived -= OnRawMeasurementData;

    // Step 3: Subscribe to new parser
    parser.MeasurementDataReceived += OnRawMeasurementData;
    _subscribedParser = parser;  // remember for later unsubscribe
    return true;
}
```

**Why Step 2 matters:** If the USB device was disconnected and reconnected, `CurrentDevice` is a **new** `HidDeviceInstance` with a new `ReportParser`. The old parser reference is stale. Without cleanup, the old handler would leak (never fires, never GC'd). The snapshot pattern safely detaches from the old parser even if another thread sets `_subscribedParser = null` concurrently.

#### `UnsubscribeMeasurementData()`

```csharp
void UnsubscribeMeasurementData();
```

Unsubscribe from HID measurement data. Safe to call even if not subscribed.

**Internal step-by-step:**

```csharp
public void UnsubscribeMeasurementData()
{
    var parser = _subscribedParser;  // snapshot -- thread-safe copy
    if (parser != null)
    {
        parser.MeasurementDataReceived -= OnRawMeasurementData;
        _subscribedParser = null;
    }
}
```

**Snapshot pattern:** If another thread calls `Dispose()` at the same time, both threads might snapshot `_subscribedParser`. Both will attempt `-=`, which is safe (double-unsubscribe is a no-op in C# events). Without the snapshot, a TOCTOU race could cause `NullReferenceException`.

#### Event Proxy: Raw Tuple to Typed Record

The internal handler converts `HidReportParser`'s raw tuple into a typed `CaptureData` record:

```csharp
private void OnRawMeasurementData(object? sender,
    (uint Period, uint Width, ushort BusVoltage, short ShuntVoltage, uint TimeMs) data)
{
    var captureData = new CaptureData(data.Period, data.Width,
        data.BusVoltage, data.ShuntVoltage, data.TimeMs);
    MeasurementDataReceived?.Invoke(this, captureData);
}
```

This bridge means consumers get typed records with computed properties (`Channel`, `IsNoSignal`, `TimestampMs`) instead of raw tuples.

#### Which Methods Auto-Subscribe / Auto-Unsubscribe

| Method | Auto-Subscribe | Auto-Unsubscribe |
|--------|:--------------:|:----------------:|
| `StartCaptureAsync()` | yes | -- |
| `RunAsync()` | yes | -- |
| `StartSelfTestAsync()` | yes | -- |
| `StopSelfTestAsync()` | -- | yes |
| `StopAndUnsubscribeAsync()` | -- | yes |
| `StopAsync()` | -- | **no** (stop command only) |
| `InitAsync()` | **no** | -- |
| `SetPoleAsync()` | **no** | -- |
| `SetEdgeAsync()` | **no** | -- |
| `SetDebugAsync()` | **no** | -- |

Typical pair: `RunAsync()` + `StopAndUnsubscribeAsync()` -- no manual subscribe/unsubscribe needed.

#### When to Use Manual Subscribe/Unsubscribe

**Use case 1: Subscribe before run to catch the very first measurement**

```csharp
_capture.SubscribeMeasurementData();    // subscribe early
await _capture.InitAsync(0);            // init timer
await _capture.SetPoleAsync(0, 4);      // set poles
// ... some other setup work ...
// now start -- first measurement won't be missed
await someTransport.SendCommandAsync("CAP:run:0:0\n");
```

**Use case 2: Stop capture but keep listening for remaining queued data**

```csharp
await _capture.StopAsync(0);              // stop MCU capture, stay subscribed
await Task.Delay(100);                    // drain remaining HID packets
_capture.UnsubscribeMeasurementData();    // now unsubscribe
```

**Use case 3: Monitor without sending commands (passive listener)**

```csharp
// Another service already started capture; just listen
_capture.SubscribeMeasurementData();
// ... receive data via MeasurementDataReceived event ...
_capture.UnsubscribeMeasurementData();    // done listening
```

**Use case 4: Toggle subscription in UI for debugging**

The Capture Test GUI exposes a **Subscribe/Unsubscribe** toggle button that calls these methods directly, allowing you to observe whether data flows with or without subscription while the MCU capture is running independently.

### Command Methods

#### `InitAsync`

```csharp
Task InitAsync(int channel, int prescaler = 95, int period = 999999, int edge = -1, CancellationToken ct = default);
```

Send `CAP:init:ch:prescaler:period:edge` to initialize the capture timer.

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `channel` | `int` | (required) | `0` = TIM2 (PA15), `1` = TIM5 (PA1) |
| `prescaler` | `int` | `95` | Timer prescaler. 96 MHz / (95+1) = 1 MHz = 1 us resolution |
| `period` | `int` | `999999` | Timer auto-reload (ARR), also timeout in us |
| `edge` | `int` | `-1` | `-1` = falling edge, `0` = rising edge |

**MCU Response:** `Init Capture <ch> OK` or `Init Capture <ch> Fail`

#### `SetPoleAsync`

```csharp
Task SetPoleAsync(int channel, int poleNumber, CancellationToken ct = default);
```

Send `CAP:pole:ch:poleNumber` to set FG poles per mechanical revolution.

| Parameter | Type | Description |
|-----------|------|-------------|
| `channel` | `int` | `0` or `1` |
| `poleNumber` | `int` | Number of FG poles (e.g., `4` for a 4-pole motor) |

**MCU Response:** `pole = <value>`

#### `SetEdgeAsync`

```csharp
Task SetEdgeAsync(int channel, int edge, CancellationToken ct = default);
```

Send `CAP:edge:ch:value` for live edge polarity change (without re-init).

| Parameter | Type | Description |
|-----------|------|-------------|
| `channel` | `int` | `0` or `1` |
| `edge` | `int` | `0` = rising edge, `-1` = falling edge |

**MCU Response:** `Set ch <ch> edge= <value>`

#### `StopAsync`

```csharp
Task StopAsync(int channel, CancellationToken ct = default);
```

Send `CAP:stop:ch` to stop capture on a channel.

**MCU Response:** `Stop Capture`

#### `SetDebugAsync`

```csharp
Task SetDebugAsync(int channel, bool enabled, CancellationToken ct = default);
```

Send `CAP:debug:ch:value` to enable/disable debug trigger pin toggle (for oscilloscope observation).

| Parameter | Type | Description |
|-----------|------|-------------|
| `channel` | `int` | `0` or `1` |
| `enabled` | `bool` | `true` = enable, `false` = disable |

#### `StartSelfTestAsync`

```csharp
Task StartSelfTestAsync(CancellationToken ct = default);
```

Send `CAP:test:start`. Auto-subscribes to measurement data.

Self-test initializes CH0 with 2 poles, enables debug, starts capture, then starts PWM at 28800 Hz / 50% duty. No external motor or FG signal needed.

**MCU Response:** `First FG time = <n> us`

#### `StopSelfTestAsync`

```csharp
Task StopSelfTestAsync(CancellationToken ct = default);
```

Send `CAP:test:stop`. Auto-unsubscribes from measurement data.

### Compound Methods

#### `RunAsync`

```csharp
Task RunAsync(string runCommand, CancellationToken ct = default);
```

Subscribe to measurement data, then send a caller-built `CAP:run` command string.

1. `SubscribeMeasurementData()` (outside lock)
2. Send `runCommand` (under lock)

The caller is responsible for building the command string (e.g., `"CAP:run:0:0"` or `"CAP:run:0:0:50:100:1.0"`). The `CaptureTestViewModel.BuildRunCommand()` helper constructs this based on checked optional parameters.

#### `StartCaptureAsync`

```csharp
Task StartCaptureAsync(int channel, int poles, int edge = 0,
    int prescaler = 95, int period = 999999, CancellationToken ct = default);
```

Compound operation that executes in sequence:
1. `InitAsyncCore(channel, prescaler, period, edge)` (under lock)
2. 100 ms delay
3. `SetPoleAsyncCore(channel, poles)` (under same lock)
4. 100 ms delay
5. `RunAsync("CAP:run:0:{channel}")` (acquires its own lock + auto-subscribes)

Init + SetPole execute under a single lock acquisition for atomicity. RunAsync then acquires its own lock for the run command and subscribes to measurement data.

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `channel` | `int` | (required) | `0` = TIM2 (PA15), `1` = TIM5 (PA1) |
| `poles` | `int` | (required) | FG poles per revolution (already converted from UI value) |
| `edge` | `int` | `0` | `0` = rising edge, `-1` = falling edge |
| `prescaler` | `int` | `95` | Timer prescaler (96 MHz / 96 = 1 MHz) |
| `period` | `int` | `999999` | Timer auto-reload / timeout in us |

**Typical usage (MxxxxViewModel):**

```csharp
var edge = EdgeOptions[SelectedEdgeIndex].Value;  // 0 or -1
var poles = GetCapturePoles(ExitModeSelectedPoles);
_captureService.MeasurementDataReceived += OnMeasurementDataReceived;
await _captureService.StartCaptureAsync(0, poles, edge);
```

#### `StopAndUnsubscribeAsync`

```csharp
Task StopAndUnsubscribeAsync(int channel, CancellationToken ct = default);
```

Compound: `StopAsync(channel)` + `UnsubscribeMeasurementData()`.

---

## DI Registration

`Services/Infrastructure/ServiceCollectionExtensions.cs`

```csharp
services.AddTransient<ICaptureService, CaptureService>();
services.AddTransient<CaptureTestViewModel>();
services.AddTransient<CaptureTestWindow>();
```

**Constructor dependencies** (auto-resolved by DI):

```csharp
public CaptureService(ITransportLayer transport, ILogger logger, UartChannelLock uartChannelLock)
```

---

## Programmatic Usage Examples

### Basic: Start/Stop Capture

```csharp
public class MyViewModel : ObservableObject, IDisposable
{
    private readonly ICaptureService _capture;

    public MyViewModel(ICaptureService captureService)
    {
        _capture = captureService;
        _capture.MeasurementDataReceived += OnData;
    }

    private async Task StartCapture()
    {
        // One-call start: init + pole + subscribe + run
        await _capture.StartCaptureAsync(channel: 0, poles: 4);
    }

    private async Task StopCapture()
    {
        await _capture.StopAndUnsubscribeAsync(channel: 0);
    }

    private void OnData(object? sender, CaptureData data)
    {
        if (data.IsNoSignal) return;
        double rpm = 60_000_000.0 / data.Period;
        double voltageV = data.BusVoltage / 1000.0;
        double currentA = data.ShuntVoltage / 1000.0;
    }

    public void Dispose()
    {
        _capture.MeasurementDataReceived -= OnData;
        _capture.Dispose();
    }
}
```

### Fine-Grained Control

```csharp
// Step-by-step init (useful for parameter tuning)
await _capture.InitAsync(channel: 0, prescaler: 95, period: 999999, edge: -1);
await _capture.SetPoleAsync(channel: 0, poleNumber: 4);
_capture.SubscribeMeasurementData();

// Change edge live (no re-init needed)
await _capture.SetEdgeAsync(channel: 0, edge: 0); // switch to rising

// Enable debug pin for scope
await _capture.SetDebugAsync(channel: 0, enabled: true);

// Stop
await _capture.StopAndUnsubscribeAsync(channel: 0);
```

### Self-Test (No External Signal)

```csharp
// Internal PWM loopback test - no motor needed
await _capture.StartSelfTestAsync();

// ... observe MeasurementDataReceived events ...

await _capture.StopSelfTestAsync();
```

### With CancellationToken

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
try
{
    await _capture.StartCaptureAsync(channel: 0, poles: 4, ct: cts.Token);
}
catch (OperationCanceledException)
{
    // Timeout or cancelled
}
```

### Dual Channel

```csharp
// Two separate ICaptureService instances (Transient DI)
var captureCh0 = serviceProvider.GetRequiredService<ICaptureService>();
var captureCh1 = serviceProvider.GetRequiredService<ICaptureService>();

captureCh0.MeasurementDataReceived += (s, d) => { if (d.Channel == 0) ProcessCh0(d); };
captureCh1.MeasurementDataReceived += (s, d) => { if (d.Channel == 1) ProcessCh1(d); };

await captureCh0.StartCaptureAsync(channel: 0, poles: 4);
await captureCh1.StartCaptureAsync(channel: 1, poles: 2);
```

> **Note:** Both instances share the same `UartChannelLock` and `HidReportParser`. The `CaptureData.Channel` property distinguishes which channel produced each measurement.

---

## GUI Testing (CaptureTestWindow)

### Opening the Window

1. **Enable BackDoor or Engineering Mode** (required for menu visibility)
2. **Menu -> Peripheral -> Capture Test**

The menu item visibility is controlled by `ShowCaptureTest` (same logic as `ShowPwmTest`).

### GUI Layout

```
+-----------------------------------------------------------+
| Capture Test                                               |
+-----------------------------------------------------------+
| +-- Common ----------+  +-- Live Data -----------------+  |
| | Channel:  [0    ]   |  | RPM:      1234.5            |  |
| | Poles:    [4    ]   |  | Voltage:  12.345 V          |  |
| | MA:       [16   ]   |  | Current:  0.567 A           |  |
| +-- Init -------------+  | Period:   48000 ticks       |  |
| | Prescaler:[95   ]   |  | Width:    24000 ticks       |  |
| | Period:   [999999]  |  | Channel:  CH0              |  |
| | Edge:     [Rising]  |  | Count:    12345             |  |
| +-- Run --------------+  +-----------------------------+  |
| | Mode:     [0    ]   |                                   |
| |[x]Duty:   [0    ]   |                                   |
| |[ ]Delay:  [0    ]   |                                   |
| |[ ]Vth:    [1.0  ]   |                                   |
| +---------------------+                                   |
| [> Start] [# Stop] [Run] [Init] [Set Pole] [Set Edge]     |
| [Self Test Start] [Self Test Stop] [Subscribe/Unsubscribe] |
| Status: Start Capture ch0 OK                               |
+-----------------------------------------------------------+
```

### GUI Buttons

| Button | Action | API Call |
|--------|--------|----------|
| **Start** | Compound: init + pole + subscribe + run | `InitAsync` + `SetPoleAsync` + `RunAsync` (same as `StartCaptureAsync` flow) |
| **Stop** | Stop capture + unsubscribe | `StopAndUnsubscribeAsync(channel)` |
| **Run** | Subscribe + send CAP:run only (no init/pole) | `RunAsync(buildRunCommand())` |
| **Init** | Initialize capture timer only | `InitAsync(channel, prescaler, period, edge)` |
| **Set Pole** | Set pole number only | `SetPoleAsync(channel, poles)` |
| **Set Edge** | Change edge polarity only | `SetEdgeAsync(channel, edge)` |
| **Self Test Start** | Start internal PWM loopback | `StartSelfTestAsync()` |
| **Self Test Stop** | Stop internal loopback | `StopSelfTestAsync()` |
| **Subscribe/Unsubscribe** | Toggle HID data subscription | `SubscribeMeasurementData()` / `UnsubscribeMeasurementData()` |

### Test Scenarios

#### Scenario 1: Self-Test (No Motor Required)

1. Connect USB device
2. Open Capture Test window
3. Click **Self Test Start**
4. **Verify:** Status = "Self-test started", Subscribe button shows "Unsubscribe"
5. **Verify:** RPM updates to a non-zero value, Count increments
6. Click **Self Test Stop**
7. **Verify:** Status = "Self-test stopped", RPM = 0, Count stops incrementing

#### Scenario 2: Full Capture Run (With Motor/FG Signal)

1. Connect USB device + motor with FG output
2. Open Capture Test window
3. Set parameters: Channel=`0`, Poles=`4`, Prescaler=`95`, Period=`999999`, Edge=`-1`
4. Click **Run**
5. **Verify:** Status = "Run Capture 0 OK"
6. **Verify:** RPM shows motor speed, Voltage/Current show power data
7. **Verify:** Period/Width show raw timer values, Channel = CH0
8. Click **Stop**
9. **Verify:** Status = "Stop Capture 0", RPM = 0, Count stops

#### Scenario 3: Fine-Grained Commands

1. Click **Init** only -> Status = "Init Capture 0 OK"
2. Click **Set Pole** -> Status = "pole = 4"
3. Click **Set Edge** -> Status = "Set ch 0 edge = -1"
4. Click **Subscribe** -> Status = "Subscribed" (no data yet, no run command sent)
5. Send `CAP:run` externally or click **Run** to start data flow

#### Scenario 4: Channel 1

1. Change Channel to `1`
2. Click **Run**
3. **Verify:** Status = "Run Capture 1 OK"
4. **Verify:** Live Data Channel = CH1 (if signal on TIM5/PA1)

#### Scenario 5: Edge Switching

1. Click **Run** with Edge = `-1` (falling)
2. Observe RPM
3. Change Edge to `0` (rising)
4. Click **Set Edge** (live change, no re-init)
5. **Verify:** RPM may change slightly due to duty cycle asymmetry

#### Scenario 6: Power-Up Mode (mode=1)

1. Set Mode = `1`, Vth = `1.0`
2. Click **Run**
3. MCU waits up to 5000 ms for supply voltage to exceed Vth before starting capture

#### Scenario 7: Subscribe/Unsubscribe Toggle

1. Click **Subscribe** -> Status = "Subscribed", button changes to "Unsubscribe"
2. Click **Unsubscribe** -> Status = "Unsubscribed", button changes to "Subscribe"
3. **Verify:** No data received while unsubscribed even if capture is running

#### Scenario 8: Error Handling

1. Disconnect USB device
2. Click **Run**
3. **Verify:** Status shows error message (e.g., "Run failed: ...")
4. Click **Subscribe** -> Status = "Subscribe failed (HID unavailable)"

#### Scenario 9: Window Lifecycle

1. Open Capture Test, click **Run**, verify data flowing
2. Close window
3. Re-open Capture Test
4. **Verify:** Fresh state (new Transient instance), no stale subscriptions

---

## MCU Command Reference

Commands are plain text terminated with `\n`. No `UART:setb` wrapping.

| Command | Wire Format | MCU Response |
|---------|-------------|--------------|
| Init | `CAP:init:0:95:999999:-1\n` | `Init Capture 0 OK` |
| Pole | `CAP:pole:0:4\n` | `pole = 4` |
| Edge | `CAP:edge:0:-1\n` | `Set ch 0 edge= -1` |
| Run | `CAP:run:0:0:0:0:1.0\n` | `Run Capture 0 OK` |
| Stop | `CAP:stop:0\n` | `Stop Capture` |
| Debug | `CAP:debug:0:1\n` | (none) |
| Test Start | `CAP:test:start\n` | `First FG time = <n> us` |
| Test Stop | `CAP:test:stop\n` | (none) |

---

## Measurement Data Flow

```
Timer ISR (TIM2/TIM5)
    | xStreamBufferSendFromISR()
    v
captureStreamHandler (128-byte FreeRTOS StreamBuffer)
    | xStreamBufferReceive()
    v
CaptureTask -> PopCaptureData()
    | UsbHidPrintsH(10, 0xAA, 0x00, buffer, length)
    v
USB HID Report (64 bytes, header 0xAA)
    | HidReportParser.ParseMeasurementData()
    v
HidReportParser.MeasurementDataReceived event (raw tuple)
    | CaptureService.OnRawMeasurementData()
    v
ICaptureService.MeasurementDataReceived event (CaptureData record)
    | Consumer handler
    v
RPM / Voltage / Current display
```

### HID Report Structure (16 bytes per measurement block)

| Offset | Size | Field | Description |
|--------|------|-------|-------------|
| 0-3 | uint32 | Period | FG period in timer ticks |
| 4-7 | uint32 | Width | FG pulse width in timer ticks |
| 8-9 | uint16 | BusVoltage | Supply voltage in mV, **big-endian** (from ADC; 0 if ADC monitor not running). Host must byte-swap before reading. |
| 10-11 | int16 | ShuntVoltage | Reserved for current in mA (currently always 0) |
| 12-15 | uint32 | TimeMs | Timestamp (lower 28 bits) + channel tag (upper 4 bits) |

Up to 3 measurement blocks per HID packet.

---

## RPM Calculation

With default prescaler = 95:

```
tick_time = (prescaler + 1) / 96_000_000 = 96 / 96_000_000 = 1 us
frequency = 1 / (period * tick_time) = 1_000_000 / period  [Hz]
RPM = frequency * 60 = 60_000_000 / period
```

For multi-pole motors, the FG signal has multiple pulses per revolution.
The MCU firmware accumulates `poleNumber` edges before reporting, so the reported period already represents one full mechanical revolution.

**In CaptureTestViewModel:**

```csharp
double rpm = 60.0 * 1_000_000 / data.Period;
```

**No-signal detection:**

```csharp
if (data.IsNoSignal)   // Period == 0xFFFFFFFF || Period >= 1_000_000
{
    _rpmBuffer.Clear();
    CurrentRpm = 0;    // Motor stalled or timer overflow
}
```

---

## RPM Moving Average

Both `CaptureTestViewModel` and `MxxxxViewModel` apply a configurable moving average filter to smooth RPM readings.

### Configuration

| Property | Type | Default | UI Control |
|----------|------|---------|------------|
| `MovingAverageSize` | `int` | `16` | TextBox with `UpdateSourceTrigger=LostFocus` |

- **CaptureTest**: "MA:" field in Common params group
- **MXXXX View**: "MA:" field below Edge dropdown in Offline Mode capture settings

### Implementation

```csharp
// Fields
[ObservableProperty]
private int _movingAverageSize = 16;
private readonly Queue<double> _rpmBuffer = new();

// In OnMeasurementDataReceived:
double rpm = 60.0 * 1_000_000 / data.Period;

_rpmBuffer.Enqueue(rpm);
while (_rpmBuffer.Count > MovingAverageSize)
    _rpmBuffer.Dequeue();

double avg = 0;
foreach (var v in _rpmBuffer) avg += v;
avg /= _rpmBuffer.Count;
CurrentRpm = Math.Round(avg, 1);
```

### Behavior

- **Window fills gradually**: First sample shows instant RPM, then smoothing increases as buffer fills
- **No-signal clears buffer**: When `data.IsNoSignal`, the buffer is cleared and RPM set to 0
- **Stop clears buffer**: Stopping capture or disabling RPM clears the buffer
- **Size change trims buffer**: Reducing `MovingAverageSize` immediately trims excess samples from the buffer
- **Minimum size**: Clamped to 1 (effectively disables averaging)

---

## Thread Safety

### Lock Strategy

- All command methods (`InitAsync`, `SetPoleAsync`, `RunAsync`, etc.) acquire `UartChannelLock.Lock` before sending commands
- The lock is shared with `MxxxxProtocolService` and `UartOverHidService` to prevent command interleaving on the same USB HID pipe
- "Core" pattern separates locked and unlocked implementations to prevent `SemaphoreSlim` re-entrant deadlocks

### Subscription Safety

- Uses **Snapshot Pattern** for `_subscribedParser` field to prevent TOCTOU race conditions
- `UnsubscribeMeasurementData()` snapshots the parser reference before operating on it
- Safe to call from any thread

### Dispose Pattern

- `Dispose()` unsubscribes from measurement data to prevent leaks
- `CaptureTestViewModel.Dispose()` also removes its event handler and disposes the service

---

## Troubleshooting

| Symptom | Cause | Fix |
|---------|-------|-----|
| Subscribe button shows "Subscribe failed" | USB not connected or HID parser unavailable | Connect USB device first |
| Run succeeds but no RPM data | No FG signal / motor not running | Use Self Test for loopback test |
| RPM shows 0 with motor running | Timer overflow (period >= 1M) | Reduce prescaler or check FG wiring |
| RPM value is wrong | Wrong pole count | Set Poles to match motor FG output |
| RPM display is jittery | Moving average window too small | Increase MA value (default 16) |
| Commands fail with timeout | Another service holding UartChannelLock | Check for deadlocks in Console log |
| Measurement count not incrementing | Not subscribed | Click Subscribe or use Run (auto-subscribes) |
| Voltage always shows 0 | ADC monitor task not running | Send `ADC:init` before starting capture |
| Data from wrong channel | Channel tag mismatch | Check `CaptureData.Channel` property |
| Multiple windows cause duplicate events | Each Transient instance subscribes independently | Normal behavior; close unused windows |

---

## File Index

| File | Purpose |
|------|---------|
| `Models/CaptureData.cs` | Typed measurement data record |
| `Services/Interfaces/ICaptureService.cs` | Service interface |
| `Services/Hardware/CaptureService.cs` | Service implementation |
| `ViewModels/CaptureTestViewModel.cs` | Test GUI ViewModel |
| `Views/CaptureTestWindow.xaml` / `.cs` | Test window (thin shell) |
| `Views/CaptureTestUserControl.xaml` / `.cs` | Test GUI layout |
| `Services/Infrastructure/ServiceCollectionExtensions.cs` | DI registration |
| `ViewModels/Families/MxxxxViewModel.cs` | MXXXX Offline Mode RPM capture (uses ICaptureService) |
| `ViewModels/MainViewModel.cs` | Menu command + window management |
| `Views/Families/MxxxxView.xaml` | MXXXX view with RPM display + MA input |
| `Views/MainWindow.xaml` | Menu item |
| `docs/spec_walkthrough/MCU_CaptureFunction Commands.md` | MCU firmware command spec |
