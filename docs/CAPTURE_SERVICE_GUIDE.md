# Capture Service Developer Guide

Standalone capture service for MCU `CAP:xxx` text commands and measurement data events.
Provides a clean, DI-injectable API for FG signal measurement (RPM).

**Consolidated from:**
- `spec_walkthrough/CAPTURE_SERVICE_API_REFERENCE.md`
- `Hardware_RPM_Capture_Flow_V0.md`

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
- [Appendix A: Legacy Architecture (Pre-DI)](#appendix-a-legacy-architecture-pre-di)
- [Appendix B: Legacy Known Issues](#appendix-b-legacy-known-issues)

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

- **Returns:** `true` if subscription succeeded, `false` if HID transport/parser unavailable
- **Thread safety:** Uses Snapshot Pattern to safely swap parser subscriptions
- **Idempotent:** Automatically unsubscribes from any previous parser before subscribing

**Internal step-by-step:**

```csharp
public bool SubscribeMeasurementData()
{
    var hidTransport = _transport as UsbHidTransport;
    var parser = hidTransport?.CurrentDevice?.ReportParser;
    if (parser == null) return false;

    var oldParser = _subscribedParser;     // snapshot
    if (oldParser != null)
        oldParser.MeasurementDataReceived -= OnRawMeasurementData;

    parser.MeasurementDataReceived += OnRawMeasurementData;
    _subscribedParser = parser;
    return true;
}
```

**Why cleanup matters:** If USB was disconnected and reconnected, `CurrentDevice` is a new instance. Without cleanup, the old handler leaks.

#### `UnsubscribeMeasurementData()`

```csharp
void UnsubscribeMeasurementData();
```

Unsubscribe from HID measurement data. Safe to call even if not subscribed. Uses Snapshot Pattern for thread safety.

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

Typical pair: `RunAsync()` + `StopAndUnsubscribeAsync()`.

#### When to Use Manual Subscribe/Unsubscribe

**Use case 1: Subscribe before run to catch the very first measurement**

```csharp
_capture.SubscribeMeasurementData();
await _capture.InitAsync(0);
await _capture.SetPoleAsync(0, 4);
await someTransport.SendCommandAsync("CAP:run:0:0\n");
```

**Use case 2: Stop capture but keep listening for remaining queued data**

```csharp
await _capture.StopAsync(0);
await Task.Delay(100);                    // drain remaining HID packets
_capture.UnsubscribeMeasurementData();
```

**Use case 3: Monitor without sending commands (passive listener)**

```csharp
_capture.SubscribeMeasurementData();
// ... receive data via MeasurementDataReceived event ...
_capture.UnsubscribeMeasurementData();
```

**Use case 4: Toggle subscription in UI for debugging**

The Capture Test GUI exposes a Subscribe/Unsubscribe toggle button for observing data flow.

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

**MCU Response:** `pole = <value>`

#### `SetEdgeAsync`

```csharp
Task SetEdgeAsync(int channel, int edge, CancellationToken ct = default);
```

Send `CAP:edge:ch:value` for live edge polarity change (without re-init).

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

Send `CAP:debug:ch:value` to enable/disable debug trigger pin toggle.

#### `StartSelfTestAsync`

```csharp
Task StartSelfTestAsync(CancellationToken ct = default);
```

Send `CAP:test:start`. Auto-subscribes to measurement data. Self-test initializes CH0 with 2 poles, enables debug, starts capture, then starts PWM at 28800 Hz / 50% duty. No external motor or FG signal needed.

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

#### `StartCaptureAsync`

```csharp
Task StartCaptureAsync(int channel, int poles, int edge = 0,
    int prescaler = 95, int period = 999999, CancellationToken ct = default);
```

Compound operation: InitAsyncCore -> 100ms delay -> SetPoleAsyncCore -> 100ms delay -> RunAsync (auto-subscribes).

Init + SetPole execute under a single lock acquisition for atomicity.

**Typical usage (MxxxxViewModel):**

```csharp
var edge = EdgeOptions[SelectedEdgeIndex].Value;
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

## RPM Moving Average

Both `CaptureTestViewModel` and `MxxxxViewModel` apply a configurable moving average filter to smooth RPM readings.

### Configuration

| Property | Type | Default | UI Control |
|----------|------|---------|------------|
| `MovingAverageSize` | `int` | `16` | TextBox with `UpdateSourceTrigger=LostFocus` |

### Implementation

```csharp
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

- **Window fills gradually**: First sample shows instant RPM, then smoothing increases
- **No-signal clears buffer**: When `data.IsNoSignal`, buffer is cleared and RPM set to 0
- **Stop clears buffer**: Stopping capture clears the buffer
- **Size change trims buffer**: Reducing `MovingAverageSize` immediately trims excess samples
- **Minimum size**: Clamped to 1 (effectively disables averaging)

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
await _capture.InitAsync(channel: 0, prescaler: 95, period: 999999, edge: -1);
await _capture.SetPoleAsync(channel: 0, poleNumber: 4);
_capture.SubscribeMeasurementData();

await _capture.SetEdgeAsync(channel: 0, edge: 0); // live edge change
await _capture.SetDebugAsync(channel: 0, enabled: true); // debug pin

await _capture.StopAndUnsubscribeAsync(channel: 0);
```

### Self-Test (No External Signal)

```csharp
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
catch (OperationCanceledException) { /* Timeout */ }
```

### Dual Channel

```csharp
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

1. Enable BackDoor or Engineering Mode
2. Menu -> Peripheral -> Capture Test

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

### Test Scenarios

#### Scenario 1: Self-Test (No Motor Required)
1. Connect USB device -> Open Capture Test -> Click **Self Test Start**
2. Verify: RPM updates, Count increments
3. Click **Self Test Stop** -> Verify: RPM = 0

#### Scenario 2: Full Capture Run (With Motor/FG Signal)
1. Connect USB + motor -> Set params -> Click **Run**
2. Verify: RPM, Voltage/Current, Period/Width
3. Click **Stop** -> Verify: RPM = 0

#### Scenario 3: Fine-Grained Commands
1. Click **Init** -> **Set Pole** -> **Set Edge** -> **Subscribe** -> **Run**

#### Scenario 4: Channel 1
1. Change Channel to `1` -> Click **Run** -> Verify CH1 data

#### Scenario 5: Edge Switching
1. Run with falling edge -> Change to rising -> Click **Set Edge** -> Observe RPM change

#### Scenario 6: Power-Up Mode (mode=1)
1. Set Mode=1, Vth=1.0 -> Click **Run** -> MCU waits for voltage threshold

#### Scenario 7: Subscribe/Unsubscribe Toggle
1. Toggle subscription -> Verify data stops/resumes

#### Scenario 8: Error Handling
1. Disconnect USB -> Click **Run** -> Verify error message

#### Scenario 9: Window Lifecycle
1. Open -> Run -> Close -> Re-open -> Verify fresh state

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
| 8-9 | uint16 | BusVoltage | Supply voltage in mV, **big-endian** (host must byte-swap) |
| 10-11 | int16 | ShuntVoltage | Reserved for current in mA (currently always 0) |
| 12-15 | uint32 | TimeMs | Timestamp (lower 28 bits) + channel tag (upper 4 bits) |

Up to 3 measurement blocks per HID packet.

### Channel Tag Encoding (TimeMs upper nibble)

| Nibble | Channel | Timer |
|--------|---------|-------|
| `0xA`  | CH0     | TIM2 (PA15) |
| `0xB`  | CH1     | TIM5 (PA1) |

---

## RPM Calculation

With default prescaler = 95:

```
tick_time = (prescaler + 1) / 96_000_000 = 96 / 96_000_000 = 1 us
frequency = 1 / (period * tick_time) = 1_000_000 / period  [Hz]
RPM = frequency * 60 = 60_000_000 / period
```

For multi-pole motors, the MCU firmware accumulates `poleNumber` edges before reporting, so the reported period already represents one full mechanical revolution.

**In CaptureTestViewModel:**

```csharp
double rpm = 60.0 * 1_000_000 / data.Period;
```

**No-signal detection:**

```csharp
if (data.IsNoSignal)   // Period == 0xFFFFFFFF || Period >= 1_000_000
{
    _rpmBuffer.Clear();
    CurrentRpm = 0;
}
```

---

## Thread Safety

### Lock Strategy

- All command methods acquire `UartChannelLock.Lock` before sending commands
- The lock is shared with `MxxxProtocolService` and `UartOverHidService`
- "Core" pattern separates locked and unlocked implementations

### Subscription Safety

- Uses **Snapshot Pattern** for `_subscribedParser` field
- Safe to call from any thread

### Dispose Pattern

- `Dispose()` unsubscribes from measurement data
- `CaptureTestViewModel.Dispose()` also removes its event handler and disposes the service

---

## Troubleshooting

| Symptom | Cause | Fix |
|---------|-------|-----|
| Subscribe button shows "Subscribe failed" | USB not connected | Connect USB device first |
| Run succeeds but no RPM data | No FG signal | Use Self Test for loopback |
| RPM shows 0 with motor running | Timer overflow | Reduce prescaler or check FG wiring |
| RPM value is wrong | Wrong pole count | Set Poles to match motor FG output |
| RPM display is jittery | MA window too small | Increase MA value (default 16) |
| Commands fail with timeout | UartChannelLock held | Check for deadlocks in Console log |
| Measurement count not incrementing | Not subscribed | Click Subscribe or use Run |
| Voltage always shows 0 | ADC not running | Send `ADC:init` before capture |
| Data from wrong channel | Channel tag mismatch | Check `CaptureData.Channel` |
| Multiple windows cause duplicate events | Normal (Transient DI) | Close unused windows |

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
| `ViewModels/Families/MxxxxViewModel.cs` | MXXXX Offline Mode RPM capture |
| `ViewModels/MainViewModel.cs` | Menu command + window management |
| `Views/Families/MxxxxView.xaml` | MXXXX view with RPM display + MA input |
| `Views/MainWindow.xaml` | Menu item |
| `docs/spec_walkthrough/MCU_CaptureFunction Commands.md` | MCU firmware command spec |

---

## Appendix A: Legacy Architecture (Pre-DI)

This section documents the original capture implementation before the `ICaptureService` DI refactoring. Preserved for reference when working with the legacy `MxxxxViewModel` code paths.

### Legacy End-to-End Flow

```
                         MCU (STM32F411)                                 Host App (WPF)
  +-----------------------------------------+     +--------------------------------------------------+
  |  FG signal --> TIM2/TIM5 Input Capture  |     |  HidInputReceived()                              |
  |              CaptureCallbackMotor()     |     |       |                                          |
  |              UpdateCallbackMotor()      |     |  ParseHidReport(buffer)                          |
  |          xStreamBufferSendFromISR()     |     |       |  command == 0xAA?                        |
  |          captureStreamHandler (128B)    |     |  Extract MeasurementData blocks                   |
  |          PopCaptureData()               |     |  Route by time_ms upper nibble                    |
  |          UsbHidPrintsH(10, 0xAA, ...)   |     |       +-- 0xA -> measurementChannel[0]            |
  |              USB HID 64-byte report ----+---->|       +-- 0xB -> measurementChannel[1]            |
  +-----------------------------------------+     |  Consumer task (await foreach ReadAllAsync)      |
                                                  |  RPM = 60,000,000 x rpmRatio / period           |
                                                  |  OnlineRpm1 = MovingAverage(RPM)                 |
                                                  +--------------------------------------------------+
```

### Legacy Start Flow (`StartFgTestAsync`)

1. Create unbounded `Channel<MeasurementData>` for each channel
2. Start consumer task reading from `measurementChannel[0]`
3. Send MCU commands: `CAP:init`, `CAP:pole`
4. Wait 100ms, set `IsEnableCapture = true`, send `CAP:run`

### Legacy RPM Calculation

```
RPM = 60,000,000 x rpmRatio / period

Where:
  rpmRatio = SelectedPoles >= 180 ? SelectedPoles / 720.0 : 1.0
```

### Legacy Pole Count Convention

| SelectedPoles | poles sent to MCU | rpmRatio | Meaning |
|---------------|-------------------|----------|---------|
| 1, 2, 4...12 | value as-is | 1.0 | Raw FG poles |
| 180 | 1 | 0.25 | Electrical degrees |
| 360 | 2 | 0.5 | Electrical degrees |
| 720 | 4 | 1.0 | Electrical degrees |
| 1440 | 8 | 2.0 | Electrical degrees |

### Legacy ISR Callbacks

**CaptureCallbackMotor** (Input Capture ISR):
- Triggered on each FG edge
- Accumulates period across edges until `poleCounter == poleNumber`
- One full mechanical revolution -> sends accumulated period

**UpdateCallbackMotor** (Timer Overflow ISR):
- Triggered on ARR overflow (motor stalled)
- Records period = 999,999

### Legacy Infrastructure

The `Capture.cs` static class contained:
- `measurementChannel[]` - Active data path (System.Threading.Channels)
- `MeasurementDataQueue1/2` - Dead code (unused ConcurrentQueues)
- `semaphoreMeasuremenData`, `measurementQueueSemaphore` - Dead code
- `Fg1Queue/Fg2Queue` - FG edge queues (for 0xA0 data, separate from 0xAA)

---

## Appendix B: Legacy Known Issues

These issues were documented in the pre-DI architecture. Some have been fixed in the modern `ICaptureService` implementation.

### Issue 1: Pole value mismatch between ComboBox change and Start

**Problem**: `OnSelectedPolesChanged` sent raw `SelectedPoles` value (e.g., 720) while `StartFgTestAsync` converted first (720/180 = 4).

**Status**: Fixed in modern implementation -- `SetPoleAsync` receives already-converted value via `GetCapturePoles()`.

### Issue 2: `StopFgTestAsync` missing `IsEnableCapture = false`

**Problem**: HID parser continues writing to `measurementChannel` after stop, causing silent memory accumulation.

**Status**: Fixed in modern implementation -- `StopAndUnsubscribeAsync` properly unsubscribes from HID events.

### Issue 3: MeasurementData object reuse in parser

**Problem**: Single `MeasurementData` instance mutated and written to channel in loop. Consumer may see duplicate values.

**Status**: Fixed in modern implementation -- `CaptureData` is an immutable `record`, and `HidReportParser` creates new tuples per block.

### Issue 4: No double-start guard

**Problem**: Clicking Start twice orphans the first set of channels and consumer tasks.

**Status**: Mitigated -- modern `StartCaptureAsync` uses Transient DI instances, and consumers manage their own lifecycle.

### Issue 5: Dead code in Capture.cs

**Problem**: `MeasurementDataQueue1/2`, semaphores, `OldTime`, `FgMissingCount` never used.

**Status**: Legacy code path; modern implementation does not use `Capture.cs` static class.

---

*Consolidated: 2026-02-14*
*Source files: spec_walkthrough/CAPTURE_SERVICE_API_REFERENCE.md, Hardware_RPM_Capture_Flow_V0.md*
