# Hardware RPM Capture & Measurement Flow

**Date**: 2026-02-12
**Scope**: 轉速測量 (RPM Measurement) — Start/Stop buttons on MXXXX main page
**Related firmware doc**: `Motor_Test_FW/MotorTestTool_F411/doc/MCU_CaptureFunction Commands.md`
**Related app doc**: `Docs/RPM_Calculation_Memo.md` (Online mode UART-based RPM — a separate system)

---

## Overview

This document describes the **hardware capture** RPM measurement system. This is a **separate path** from the Online mode UART-based RPM polling documented in `RPM_Calculation_Memo.md`.

| Aspect | Hardware Capture (this doc) | Online Mode RPM |
|--------|---------------------------|-----------------|
| Data source | MCU timer ISR → USB HID 0xAA | UART register query |
| Trigger | 轉速測量 Start button | 在線 button |
| MCU resource | TIM2/TIM5 input capture | N/A |
| Resolution | 1 us (timer tick) | Chip register period value |
| Update rate | Up to ~3000 measurements/sec | OnlineRpmDelay ms interval |
| UI display | `OnlineRpm1` TextBox | `OnlineRpm1` TextBox |

---

## End-to-End Flow

```
                         MCU (STM32F411)                                 Host App (WPF)
  ┌─────────────────────────────────────────┐     ┌──────────────────────────────────────────────────┐
  │                                         │     │                                                  │
  │  FG signal ──► TIM2/TIM5 Input Capture  │     │  HidInputReceived()                              │
  │                     │                   │     │       │                                          │
  │              CaptureCallbackMotor()     │     │       ▼                                          │
  │              UpdateCallbackMotor()      │     │  ParseHidReport(buffer)                          │
  │                     │                   │     │       │  command == 0xAA?                        │
  │          xStreamBufferSendFromISR()     │     │       ▼                                          │
  │                     │                   │     │  Extract MeasurementData blocks                   │
  │                     ▼                   │     │       │  (period, width, voltage, current, time)  │
  │          captureStreamHandler (128B)    │     │       ▼                                          │
  │                     │                   │     │  Route by time_ms upper nibble                    │
  │          PopCaptureData()               │     │       ├── 0xA → measurementChannel[0]            │
  │                     │                   │     │       └── 0xB → measurementChannel[1]            │
  │          UsbHidPrintsH(10, 0xAA, ...)   │     │                     │                            │
  │                     │                   │     │                     ▼                            │
  │              USB HID 64-byte report ────┼────►│  Consumer task (await foreach ReadAllAsync)      │
  │                                         │     │       │                                          │
  │                                         │     │       ▼                                          │
  │                                         │     │  RPM = 60,000,000 × rpmRatio / period           │
  │                                         │     │       │                                          │
  │                                         │     │       ▼                                          │
  │                                         │     │  OnlineRpm1 = MovingAverage(RPM)                 │
  │                                         │     │                                                  │
  └─────────────────────────────────────────┘     └──────────────────────────────────────────────────┘
```

---

## 1. UI Trigger

**File**: `MXXXX/Views/MxxxxMainPage.xaml:658-691`

The 轉速測量 GroupBox is only visible when `IsStopPgmChecked == true` (i.e. NOT in Programming or Online mode).

```
GroupBox: 轉速測量
├── Header
│   ├── TextBlock: "RPM Measurement"
│   └── StackPanel
│       ├── TextBlock: "Poles"
│       └── ComboBox → {Binding SelectedPoles}
│           ItemsSource: PolesList = {1, 2, 4, 6, 8, 10, 12, 180, 360, 720, 1440}
│           Default: 4
├── ▶ 開始 Button → {Binding StartFgTestCommand} CommandParameter="rolling"
└── ⏹ 停止 Button → {Binding StopFgTestCommand}
```

RPM result displays in `OnlineRpm1` TextBox (the large "3000" display above this section).

---

## 2. Command Binding

**File**: `MXXXX/ViewModels/MxxxxViewModel.Commands.cs:498-508`

```csharp
[RelayCommand]
async Task StartFgTest(object? parameter)
{
    await StartFgTestAsync();
}

[RelayCommand]
async Task StopFgTest(object? parameter)
{
    await StopFgTestAsync();
}
```

---

## 3. Start Capture Flow (`StartFgTestAsync`)

**File**: `MXXXX/ViewModels/MxxxxViewModel.cs:3264-3398`

### Step 3.1: Initialize channels and consumer task

```csharp
// Create unbounded channels for measurement data
Capture.measurementChannel[0] = Channel.CreateUnbounded<MeasurementData>();
Capture.measurementChannel[1] = Channel.CreateUnbounded<MeasurementData>();

// Pole conversion for MCU command
int poles = SelectedPoles >= 180 ? SelectedPoles / 180 : SelectedPoles;
```

### Step 3.2: Start consumer task

A background task reads from `Capture.measurementChannel[0]` and calculates RPM:

```
Consumer Task
├── Phase 1: Wait for first FG edge
│   └── await foreach item in measurementChannel[0].Reader.ReadAllAsync()
│       ├── period >= 1,000,000 → timeout (motor stalled), accumulate time
│       └── period < 1,000,000 → first FG detected, log and break
│
└── Phase 2: Parse RPM data continuously
    └── await foreach item in measurementChannel[0].Reader.ReadAllAsync()
        ├── period >= 1,000,000 → rpm = 0 (stalled)
        └── period < 1,000,000 →
            rpmRatio = SelectedPoles >= 180 ? SelectedPoles / 720.0 : 1.0
            rpm = 60,000,000 × rpmRatio / period
            OnlineRpm1 = MovingAverage(rpm, window=64)
```

### Step 3.3: Send MCU capture commands

```
CAP:init:0:95:999999:{edge}    → Initialize TIM2, prescaler=95, ARR=999999, edge=0 (rising)
CAP:pole:0:{poles}             → Set pole count (converted value)
```

### Step 3.4: Start capture

```
Task.Delay(100)                → Wait 100ms to mask FG edges after power-on
IsEnableCapture = true         → Enable HID 0xAA processing in ParseHidReport
CAP:run:0:0                    → Start capture on CH0, mode=0 (PWM on/off)
```

### Step 3.5: Await consumer task

```csharp
await Task.WhenAll(tasks);     // Blocks until consumer is cancelled
```

---

## 4. Stop Capture Flow (`StopFgTestAsync`)

**File**: `MXXXX/ViewModels/MxxxxViewModel.cs:3400-3411`

```
ctsProducer.Cancel()           → Cancel producer token
ctsConsumer.Cancel()           → Cancel consumer token (breaks ReadAllAsync loop)
CAP:stop:0                     → Stop TIM2 capture on MCU
CAP:stop:1                     → Stop TIM5 capture on MCU
```

---

## 5. MCU Firmware Side

**Reference**: `MCU_CaptureFunction Commands.md`

### Timer Configuration

| Parameter | Value | Meaning |
|-----------|-------|---------|
| Prescaler | 95 | 96 MHz / (95+1) = 1 MHz → 1 us tick resolution |
| ARR (period) | 999,999 | Timeout = 999,999 us ≈ 1 second |
| Edge | 0 or -1 | 0 = rising edge, -1 = falling edge |
| Channel 0 | TIM2 (PA15) | Primary FG input |
| Channel 1 | TIM5 (PA1) | Secondary FG input |

### ISR Callbacks

**CaptureCallbackMotor** (Input Capture ISR):
- Triggered on each FG edge
- First capture: records initial period, sends immediately
- Subsequent: accumulates period across edges until `poleCounter == poleNumber`
- One full mechanical revolution → sends accumulated period

**UpdateCallbackMotor** (Timer Overflow ISR):
- Triggered on ARR overflow (motor stalled or very low RPM)
- Records full ARR period as measurement (period = 999,999)

### Data Transport

```
ISR → xStreamBufferSendFromISR() → captureStreamHandler (128 bytes, up to 8 queued)
                                         │
                                    CaptureTask
                                         │
                                    PopCaptureData()
                                         │
                                    UsbHidPrintsH(10, 0xAA, 0x00, buffer, length)
                                         │
                                    USB HID report (64 bytes)
```

---

## 6. HID Report Format (0xAA)

### Packet Layout

```
Byte [0]     : 0xAA (capture data identifier)
Byte [1]     : payload length (max 61)
Byte [2]     : 0x00 (type)
Byte [3..63] : CaptureData_Type structs (up to 3 per packet)
```

### CaptureData_Type (16 bytes, packed)

```
Offset  Size    Field         App Field        Notes
──────  ──────  ────────────  ───────────────  ──────────────────────────
[0..3]  uint32  period        .period          FG period in timer ticks (1 us/tick)
[4..7]  uint32  width         .width           FG pulse width in timer ticks
[8..9]  uint16  mV            .busVoltage      Supply voltage in mV (big-endian from ADC; 0 if ADC not running; swapped on parse)
[10..11] int16  mA            .shuntVoltage    Reserved for current (always 0; swapped on parse for future use)
[12..15] uint32 time_ms       .time_ms         Timestamp + channel tag in upper nibble
```

### Channel Tag Encoding (time_ms upper nibble)

| Nibble | Channel | Timer |
|--------|---------|-------|
| `0xA`  | CH0     | TIM2 (PA15) |
| `0xB`  | CH1     | TIM5 (PA1) |

---

## 7. Host-Side HID Parsing

**File**: `Application/ApplicationViewModel.USB.cs:843-901`

### Gate Check

```csharp
if (!StaticProperty.IsEnableCapture)
    return;  // Drop measurement data when capture is not active
```

### Parsing Loop

```csharp
int blocks = byteCount / Capture.SizeOfMeasurementData;  // Up to 3 blocks per packet
for (int i = 0; i < blocks; i++)
{
    // Extract fields (little-endian for period/width/time, big-endian swap for voltage/current)
    measurementData.period     = BitConverter.ToUInt32(buffer, offset + 0);
    measurementData.width      = BitConverter.ToUInt32(buffer, offset + 4);
    measurementData.busVoltage = BitConverter.ToUInt16(buffer, offset + 8);   // after byte swap
    measurementData.shuntVoltage = BitConverter.ToInt16(buffer, offset + 10); // after byte swap
    measurementData.time_ms    = BitConverter.ToUInt32(buffer, offset + 12);

    // Route to channel by upper nibble
    uint id = measurementData.time_ms & 0xF0000000;
    if (id == 0xA0000000)
        Capture.measurementChannel[0].Writer.TryWrite(measurementData);  // CH0
    else if (id == 0xB0000000)
        Capture.measurementChannel[1].Writer.TryWrite(measurementData);  // CH1
}
```

### Voltage/Current Byte Swap

The `mV` field is stored in big-endian byte order by the MCU firmware (from `adc_config.vin_mV`). The `mA` field is reserved (always 0) but swapped for forward compatibility. The host must swap bytes for both fields:

```csharp
// Swap MSB/LSB for busVoltage (offset +8, +9)
buffer[offset + 8]  = voltage_msb;
buffer[offset + 9]  = voltage_lsb;

// Swap MSB/LSB for shuntVoltage (offset +10, +11)
buffer[offset + 10] = current_msb;
buffer[offset + 11] = current_lsb;
```

---

## 8. MeasurementData Model

**File**: `USB/MeasurementData.cs`

```csharp
[StructLayout(LayoutKind.Sequential, Pack = 2)]
public class MeasurementData
{
    public uint period = 0;           // FG period in timer ticks (1 us/tick)
    public uint width = 0;            // FG pulse width in timer ticks
    public ushort busVoltage = 0;     // 195.3125 uV/LSB
    public short shuntVoltage = 0;    // 312.5 nV/LSB
    public uint time_ms = 0;          // Upper nibble = channel tag
}
```

Size: 16 bytes (via `Marshal.SizeOf`).

---

## 9. Capture Infrastructure

**File**: `USB/Capture.cs`

```csharp
public class Capture
{
    // Active data path (System.Threading.Channels)
    public static Channel<MeasurementData?>?[]? measurementChannel  // [0] = CH0, [1] = CH1

    // Legacy (unused)
    public static ConcurrentQueue<MeasurementData>? MeasurementDataQueue1  // Dead code
    public static ConcurrentQueue<MeasurementData>? MeasurementDataQueue2  // Dead code
    public static SemaphoreSlim semaphoreMeasuremenData                    // Dead code
    public static SemaphoreSlim measurementQueueSemaphore                  // Dead code
    public static uint OldTime                                             // Dead code
    public static uint FgMissingCount                                      // Dead code

    // FG edge queues (for 0xA0 FG data, separate from 0xAA measurement data)
    public static ConcurrentQueue<byte> Fg1Queue
    public static ConcurrentQueue<byte> Fg2Queue
    public static uint Fg1Counter
    public static uint Fg2Counter
}
```

---

## 10. RPM Calculation

### Formula (Hardware Capture Mode)

```
RPM = 60,000,000 × rpmRatio / period

Where:
  period   = accumulated FG period in us (from CaptureData_Type.period)
  rpmRatio = SelectedPoles >= 180 ? SelectedPoles / 720.0 : 1.0
```

### Derivation

```
Timer tick     = 1 us  (prescaler=95, clock=96 MHz)
period         = accumulated ticks for one mechanical revolution (poleNumber edges)
frequency (Hz) = 1,000,000 / period
RPM            = frequency × 60 × rpmRatio
               = 60,000,000 × rpmRatio / period
```

### Pole Count and rpmRatio

The `SelectedPoles` ComboBox has two conventions:

| SelectedPoles | Interpretation | poles sent to MCU | rpmRatio | Meaning |
|---------------|----------------|-------------------|----------|---------|
| 1, 2, 4, ... 12 | Raw FG poles per revolution | value as-is | 1.0 | MCU accumulates N edges = 1 revolution |
| 180 | Electrical degrees | 180/180 = 1 | 180/720 = 0.25 | MCU accumulates 1 edge = 1/4 revolution |
| 360 | Electrical degrees | 360/180 = 2 | 360/720 = 0.5 | MCU accumulates 2 edges = 1/2 revolution |
| 720 | Electrical degrees | 720/180 = 4 | 720/720 = 1.0 | MCU accumulates 4 edges = 1 revolution |
| 1440 | Electrical degrees | 1440/180 = 8 | 1440/720 = 2.0 | MCU accumulates 8 edges = 2 revolutions |

### Stall Detection

When `period >= 1,000,000` (timer overflow at ARR=999999), the motor is considered stalled:

```
RPM = 0
time accumulates += 1 second
```

### Moving Average

RPM values are smoothed with a 64-sample moving average before display:

```csharp
OnlineRpm1 = Math.Round(rpmMovingAvg.Add(rpmData.rpm), 1);  // 0.1 RPM resolution
```

---

## 11. Capture Init on USB Connect

**File**: `Application/ApplicationViewModel.USB.cs:388-399`

When a USB HID device connects, capture timers are pre-initialized but **not started**:

```csharp
StaticProperty.IsEnableCapture = false;  // Gate closed

// Pre-configure both channels (default: falling edge, 4 poles)
await MCU.SendCommand("CAP:init:0:95:999999:-1\n");
await MCU.SendCommand("CAP:pole:0:4\n");
await MCU.SendCommand("CAP:init:1:95:999999:-1\n");
await MCU.SendCommand("CAP:pole:1:4\n");
```

Note: USB connect uses **falling edge** (-1), while `StartFgTestAsync` uses **rising edge** (0).

---

## 12. Pole Change Handler

**File**: `MXXXX/ViewModels/MxxxxViewModel.Properties.cs:393-398`

```csharp
[ObservableProperty]
public int selectedPoles = 4;

async partial void OnSelectedPolesChanged(int value)
{
    await MCU.SendCommand($"CAP:pole:0:{value}\n");  // Sends raw value
}
```

---

## 13. Known Issues

### Issue 1: Pole value mismatch between ComboBox change and Start

**`OnSelectedPolesChanged`** sends the raw `SelectedPoles` value to the MCU:
```
SelectedPoles = 720 → CAP:pole:0:720  (MCU waits for 720 edges!)
```

**`StartFgTestAsync`** converts first:
```csharp
int poles = SelectedPoles >= 180 ? SelectedPoles / 180 : SelectedPoles;
// SelectedPoles = 720 → CAP:pole:0:4  (correct: 4 FG edges = 1 revolution)
```

If the user changes the pole ComboBox without clicking Start, the MCU receives the unconverted value, causing broken measurements.

**Suggested fix**:
```csharp
async partial void OnSelectedPolesChanged(int value)
{
    int poles = value >= 180 ? value / 180 : value;
    await MCU.SendCommand($"CAP:pole:0:{poles}\n");
}
```

### Issue 2: `StopFgTestAsync` missing `IsEnableCapture = false`

```csharp
public async Task StopFgTestAsync()
{
    ctsProducer.Cancel();
    ctsConsumer.Cancel();
    // *** Missing: StaticProperty.IsEnableCapture = false; ***
    await MCU.SendCommand("CAP:stop:0\n");
    await MCU.SendCommand("CAP:stop:1\n");
}
```

Compare with `RollingTestWindowViewModel.StopTestAsync()` which correctly sets it to false. Without this, the HID parser continues writing to `measurementChannel` after stop, causing silent memory accumulation until the next Start creates new channels.

### Issue 3: MeasurementData object reuse in parser

**File**: `ApplicationViewModel.USB.cs:846`

```csharp
MeasurementData measurementData = new();  // Single instance
for (int i = 0; i < blocks; i++)
{
    measurementData.period = ...;  // Mutated
    Capture.measurementChannel[0].Writer.TryWrite(measurementData);  // Same reference
}
```

`MeasurementData` is a `class` (reference type). When a packet contains 2-3 blocks, `TryWrite` writes the same reference each iteration. The consumer may see duplicate values because earlier measurements are overwritten before being consumed.

**Suggested fix**: Create a new instance per block:
```csharp
for (int i = 0; i < blocks; i++)
{
    var measurementData = new MeasurementData();
    // ... parse fields ...
    Capture.measurementChannel[0].Writer.TryWrite(measurementData);
}
```

### Issue 4: No double-start guard

Clicking Start twice without Stop orphans the first set of channels and consumer tasks. The old consumer hangs on the old channel while new HID data goes to the new channel.

### Issue 5: Dead code in Capture.cs

`MeasurementDataQueue1`, `MeasurementDataQueue2`, `semaphoreMeasuremenData`, `measurementQueueSemaphore`, `OldTime`, `FgMissingCount` are never used. The system exclusively uses `measurementChannel[]`.

---

## 14. File Reference

| File | Role |
|------|------|
| `MXXXX/Views/MxxxxMainPage.xaml:658-691` | 轉速測量 UI (Start/Stop buttons, pole selector) |
| `MXXXX/ViewModels/MxxxxViewModel.Commands.cs:498-508` | Command binding |
| `MXXXX/ViewModels/MxxxxViewModel.cs:3264-3411` | `StartFgTestAsync()` / `StopFgTestAsync()` |
| `MXXXX/ViewModels/MxxxxViewModel.Properties.cs:390-398` | `PolesList`, `SelectedPoles`, `OnSelectedPolesChanged` |
| `Application/ApplicationViewModel.USB.cs:156-168` | `HidInputReceived()` → `ParseHidReport()` |
| `Application/ApplicationViewModel.USB.cs:641-907` | `ParseHidReport()` — 0xAA measurement parsing |
| `Application/ApplicationViewModel.USB.cs:387-399` | Capture init on USB connect |
| `USB/Capture.cs` | `measurementChannel[]`, queues, semaphores |
| `USB/MeasurementData.cs` | `MeasurementData` struct definition |
| `USB/Parser.cs` | Legacy parser (duplicate, unused in active flow) |
| `StaticProperty.cs` | `IsEnableCapture` gate flag |
