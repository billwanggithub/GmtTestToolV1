# M8322 Dynamic Binding & Runtime Analysis

This document analyzes the dynamic runtime behavior within the M8322 module, specifically focusing on how lists, values, and UI properties are modified programmatically.

**Analyzed Files:**
*   ViewModel: `ViewModels/M8322caViewModel.cs`

---

## Quick Reference: Target Items & Change Flows

| Target Item | Change Flow | Type |
| :--- | :--- | :--- |
| **Xp/Yp/Rp ItemLists & Names** | `FanCurveModeVar.Value` / `SelectedChip` => `Calculation Loop` => `ItemList` & `Name` | Dynamic List |
| **AlignSpeed.ItemList** | `AlignCycleVar.Value` => `cycle` => `TargetRpmSpeedList` => `AlignSpeed.ItemList` | Dynamic List |
| **IpdSpeedVar.ItemList** | `AlignSpeed.Value` => `baseValue` => `Divisors List` => `IpdSpeedVar.ItemList` | Dynamic List |
| **OutputDutyChangeTime.ItemList** | `OptionSsDouble.BinValue` => `Boolean` => `List Selection` => `ItemList` | Dynamic List |
| **Kp / Logic Bits** | `Kp` (UI) <=> `UpdateTimeOption` + `SteadyZoneOption` | **Bidirectional** |
| **PWM Frequency Bits** | `PwmFrequency` <=> `0x04[6]` & `0x01[7]` | **Bidirectional** |
| **Acceleration Stability Bits**| `AccelerationStability` <=> `0x0F[3]` & `0x05[7]` | **Bidirectional** |
| **Ipd Detection Current Bits** | `IpdDetectionCurrent` <=> `0x0D[3]` & `0x0C[0]` | **Bidirectional** |
| **Floating Phase Bits** | `FloatingPhase` <=> `0x02[5]` & `0x0B[1]` | **Bidirectional** |
| **Ipd CL Level Bits** | `IpdClLevelValue` <=> `0x0F[2]` & `0x0D[3]` | **Bidirectional** |
| **RPM Selection / FG Ratio** | `RpmSetting[Mode]SelectedIndex` => `FgRatio` | Register Sync |
| **Startup Mutual Exclusivity** | `UI Parameter` => `Logic` => `OneCycleStartup` / `FullDuty` | Mutual Excl. |

---

## 1. Dynamic ItemList / Metadata Changes

### A. Speed Curve Coordinate Lists (Xp, Yp, Rp)
*   **Target**: `Xp1Setting`, `Xp2Setting`, `Yp1Setting`, `Yp2Setting`
*   **Trigger**: `UpdateSpeedCurvePoints()`
*   **Change Flow**: `Field0500.NumericValue` (Mode) => Calculation => UI String
*   **Implementation**:
```csharp
// Source: UpdateSpeedCurvePoints()
Xp1Setting = FormattableString.Invariant($"{xp1 * 1.564:F1}%");
Xp2Setting = FormattableString.Invariant($"{xp2 * 3.128 + 53.08:F1}%");
Yp1Setting = FormattableString.Invariant($"{yp1 * 0.782:F1}%");
Yp2Setting = FormattableString.Invariant($"{yp2 * 0.782 + 50.734:F1}%");
```

### B. AlignSpeed (RPM List)
*   **Target**: `TargetRpmSpeedList` -> `Field0303.Field.ItemList`
*   **Trigger**: `UpdateAlignSpeedList()`
*   **Implementation**:
```csharp
uint cycle = (alignCycleVar.ItemList != null) 
    ? Convert.ToUInt32(alignCycleVar.ItemList[(int)alignCycleVar.NumericValue]) 
    : 0;

TargetRpmSpeedList = new List<object?> {
    cycle * 6 * 4,  cycle * 6 * 8,  cycle * 6 * 12, cycle * 6 * 16,
    cycle * 6 * 20, cycle * 6 * 24, cycle * 6 * 28, cycle * 6 * 32,
};
```

---

## 2. Dynamic Value / Bit-Mapping (Bidirectional)

### A. PWM Frequency Selection [Bidirectional]
*   **Target**: `PwmFrequency`, `Field0406`, `Field0107`
*   **Implementation**:
```csharp
// UI -> Bits
if (Field0406?.Field != null) Field0406.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
if (Field0107?.Field != null) Field0107.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;

// Bits -> UI
PwmFrequency = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
```

### B. PID / Kp Settings [Bidirectional]
*   **Target**: `Kp`, `Field0407`, `Field0A07`
*   **Implementation**:
```csharp
// UI -> Bits
if (Field0407?.Field != null) Field0407.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
if (Field0A07?.Field != null) Field0A07.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;

// Bits -> UI
Kp = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
```

---

## 3. UI Property Dependencies (ObservableProperty)

### A. Calculated RPM Settings
*   **Target**: `Rpm1Setting`, `Rpm2Setting`
*   **Dependencies**: `Field0900.NumericValue`, `Field0A00.NumericValue`, `closeLoopRpm`
*   **Implementation**:
```csharp
// Source: UpdateRpmSettings()
decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
Rpm1Setting = Math.Round(val1, 1).ToString("F1", CultureInfo.InvariantCulture);
```

### B. Speed Curve Points (Start/Stop/Loop)
*   **Target**: `RunStartPoint`, `RunStopPoint`, `Close2OpenPoint`, `Open2ClosePoint`
*   **Dependencies**: `Xp1`, `Xp2`, `FanCurveMode`
*   **Implementation**:
```csharp
// Source: UpdateSpeedCurveStartStopInfo()
if (!isMinMode && xp1Mode >= 0)
{
    RunStartPoint = (decimal?)Math.Round(xp1Mode + 1.2, 3);
    RunStopPoint = (decimal?)Math.Round(xp1Mode, 3);
}
```

---

## 4. WPF-HTML Web Synchronization (2026-01-16)

### A. Field Watchers for Output Driver Fields
**Purpose**: Enable WPF → HTML synchronization when user changes dropdown values in WPF.

**Implementation** (`SetupOutputDriverFieldWatchers()`):
```csharp
// Subscribed Fields: Field0205, Field0D06, Field0405, Field0403, Field0207, Field0201
field.Field.PropertyChanged += (s, e) =>
{
    if (e.PropertyName == nameof(FieldModel.NumericValue))
    {
        ThrottleBroadcastFullStateToWeb();
    }
};
```

### B. Dynamic List Broadcasts
**Trigger Points**: All runtime list update methods trigger web broadcast in `finally` block.

| Method | Trigger | Broadcast Location |
| :--- | :--- | :--- |
| `UpdateAlignSpeedList()` | Align Cycle change | Line ~1015 `finally` |
| `UpdateOutputDutyChangeTimeList()` | SS Double change | Line ~1039 `finally` |
| `UpdateIpdSpeedList()` | Align Speed change | Line ~1067 `finally` |
| `UpdateSpeedCurveLists()` | Config Mode change | Line ~1337 `finally` |
| `UpdateFgRatioList()` | SO Type change | Line ~1373 `finally` |

### C. Composite Property Broadcasts
**Composite properties** (PwmFrequency, FloatingPhase) call `ThrottleBroadcastFullStateToWeb()` in their `partial void On*Changed()` handlers.

**HTML Mapping**:
- `PwmFrequency` (0-3) → HTML uses `selectedIndex` (not `value`)
- `FloatingPhase` (0-3) → HTML uses `selectedIndex` (not `value`)

**Reference**: See `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` Rule #5 and Rule #6 for detailed implementation patterns.

---

## 5. Maintenance Notes

1.  **Infinite Loop Prevention**: Bidirectional properties MUST use guard flags (`_isUpdatingKp`, etc.).
2.  **Dispatcher Priority**: Plot updates should use `DataBind` or `Background` priority to ensure UI responsiveness.
3.  **Renaming**: As of 2026-01-14, all `M8322` prefixes were removed from ViewModel properties for clarity.
4.  **Web Sync**: When adding new fields that need HTML sync, add them to `SetupOutputDriverFieldWatchers()` and include their `ItemList` in `BroadcastFullStateToWeb()`.
