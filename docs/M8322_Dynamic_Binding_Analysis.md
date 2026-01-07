# M8322 Dynamic Binding & Runtime Analysis

This document analyzes the dynamic runtime behavior of `VariableModel` and `BitModel` within the M8322 module, specifically focusing on how lists, values, and UI properties are modified programmatically.

**Analyzed Files:**
*   ViewModel: `GmtTestTool/MXXXX/ViewModels/M8322/MxxxxViewModel.M8322.cs`
*   Model: `GmtTestTool/MXXXXV1/Models/M8322caModel.cs`

---

## Quick Reference: Target Items & Change Flows

| Target Item | Change Flow | Type |
| :--- | :--- | :--- |
| **Xp/Yp/Rp ItemLists & Names** | `FanCurveModeVar.Value` / `SelectedChip` => `Calculation Loop` => `ItemList` & `Name` | Dynamic List |
| **AlignSpeed.ItemList** | `AlignCycleVar.Value` => `cycle` => `TargetRpmSpeedList` => `AlignSpeed.ItemList` | Dynamic List |
| **IpdSpeedVar.ItemList** | `AlignSpeed.Value` => `baseValue` => `Divisors List` => `IpdSpeedVar.ItemList` | Dynamic List |
| **OutputDutyChangeTime.ItemList** | `M8322OptionSsDouble.BinValue` => `Boolean` => `List Selection` => `ItemList` | Dynamic List |
| **M8322Kp / Logic Bits** | `M8322Kp` (UI) <=> `UpdateTimeOption.BinValue` + `SteadyZoneOption.BinValue` | **Bidirectional** |
| **PWM Frequency Bits** | `M8322PwmFrequencySelectedIndex` <=> `0x04[6].BinValue` & `0x01[7].BinValue` | **Bidirectional** |
| **Acceleration Stability Bits**| `M8322AccelerationStabilitySelectedIndex` <=> `x0F_03.BinValue` & `x05_07.BinValue` | **Bidirectional** |
| **Ipd Detection Current Bits** | `M8322IpdDetectionCurrent` <=> `M83220X0D03Bit.BinValue` & `M83220X0C00Bit.BinValue` | **Bidirectional** |
| **Floating Phase Bits** | `M8322FloatingPhase` <=> `M83220X0205Bit.BinValue` & `M83220X0B01Bit.BinValue` | **Bidirectional** |
| **Ipd CL Level Bits** | `M8322IpdClLevelValue` <=> `M8322IpdClLevelBit1.BinValue` & `M8322IpdClLevelBit0.BinValue` | **Bidirectional** |
| **RPM Selection / FG Ratio** | `M8322RpmSetting[Mode]SelectedIndex` => `M8322FgRatioVar.Value` | Register Sync |
| **Startup Mutual Exclusivity** | `UI Parameter` => `Logic` => `OneCycleStartup.BinValue` / `FullDuty.BinValue` | Mutual Excl. |

---

## 1. Dynamic ItemList / Metadata Changes

### A. Speed Curve Coordinate Lists (Xp, Yp, Rp)
*   **Target**: `Rp1Var.ItemList`, `Yp1Var.ItemList`, `Yp2Var.ItemList`, `Xp2Var.ItemList`, `Rp1Var.Name`, `Rp2Var.Name`, `Yp1Var.Name`
*   **Trigger**: `UpdateM8322XpYpStuff()`
*   **Change Flow**: `FanCurveModeVar.Value` / `StaticProperty.SelectedChip` => `Calculation Loop` => `VariableModel.ItemList` & `VariableModel.Name`
*   **Implementation**:
```csharp
// Base calculations for all modes
int rp1Count = (int)(Rp1Var.Mask + 1);
int rp2Count = (int)(Rp2Var.Mask + 1);
int yp1Count = (int)(Yp1Var.Mask + 1);
int yp2Count = (int)(Yp2Var.Mask + 1);
int xp1Count = (int)(Xp1Var.Mask + 1);
int xp2Count = (int)(Xp2Var.Mask + 1);

var rp1List = new object?[rp1Count];
var yp1List = new object?[yp1Count];
var yp2List = new object?[yp2Count];
var xp2List = new object?[xp2Count];

var rp2List = new object?[rp2Count];
for (int i = 0; i < rp2Count; i++)
    rp2List[i] = $"{(100 - (rp2Count - 1 - i) * 0.782):F3}";
Rp2Var.ItemList = rp2List.ToList();

var xp1List = new object?[xp1Count];
for (int i = 0; i < xp1Count; i++)
    xp1List[i] = $"{(i * 1.564):F3}";
Xp1Var.ItemList = xp1List.ToList();

// Branch: m8322c OOO mode logic
if (FanCurveMode == SpeedProfile.OOO && SelectedChip != null && SelectedChip.Contains("m8322c")) {
    for (int i = 0; i < rp1Count; i++)
        rp1List[i] = $"{(100 - (rp1Count - 1 - i) * 0.782):F3}";
    Rp1Var.Name = "XP3(%)";
    Rp1Var.ItemList = rp1List.ToList();

    Rp2Var.Name = "YP3(%)";
    Rp2Label = "YP3";

    Yp1Var.Name = "YP1(%)";
    for (int i = 0; i < yp1Count; i++) yp1List[i] = $"{(i * 0.782):F3}";
    Yp1Var.ItemList = yp1List.ToList();

    for (int i = 0; i < yp2Count; i++) yp2List[i] = $"{(75 - (yp2Count - 1 - i) * 0.782):F3}";
    Yp2Var.ItemList = yp2List.ToList();

    for (int i = 0; i < xp2Count; i++) xp2List[i] = $"{(75 - (xp2Count - 1 - i) * 3.128):F3}";
    Xp2Var.ItemList = xp2List.ToList();
} else {
    for (int i = 0; i < rp1Count; i++)
        rp1List[i] = $"{(i * 0.782):F3}";
    Rp1Var.Name = "RP1(%)";
    Rp1Var.ItemList = rp1List.Select(x => x).ToList();

    Rp2Var.Name = "RP2(%)";
    Rp2Label = "RP2";

    if (FanCurveMode == SpeedProfile.OOO) {
        Yp1Var.Name = "YP1(%)";
        for (int i = 0; i < yp1Count; i++) yp1List[i] = $"{(i * 0.782):F3}";
    } else {
        Yp1Var.Name = "Min. Duty(%)";
        for (int i = 0; i < yp1Count; i++) yp1List[i] = $"{(i * 0.782 * 0.5):F3}";
    }
    Yp1Var.ItemList = yp1List.ToList();

    for (int i = 0; i < yp2Count; i++) yp2List[i] = $"{(100 - (yp2Count - 1 - i) * 0.782):F3}";
    Yp2Var.ItemList = yp2List.ToList();

    for (int i = 0; i < xp2Count; i++) xp2List[i] = $"{(100 - (xp2Count - 1 - i) * 3.128):F3}";
    Xp2Var.ItemList = xp2List.ToList();
}
```

### B. AlignSpeed (RPM List)
*   **Target**: `AlignSpeed.ItemList`
*   **Trigger**: `UpdateTargetRpmSpeedList()` (triggered by `Align cycle` change)
*   **Change Flow**: `AlignCycleVar.Value` => `cycle` (Selected Item) => `TargetRpmSpeedList` => `AlignSpeed.ItemList`
*   **Implementation**:
```csharp
uint cycle = (AlignCycleVar != null) ? Convert.ToUInt32(AlignCycleVar?.ItemList?[(int)(AlignCycleVar?.Value ?? 0)]) : 0;
TargetRpmSpeedList = new() {
    cycle * 6 * 4, cycle * 6 * 8, cycle * 6 * 12, cycle * 6 * 16,
    cycle * 6 * 20, cycle * 6 * 24, cycle * 6 * 28, cycle * 6 * 32,
};
AlignSpeed.ItemList = TargetRpmSpeedList;
```

### C. IpdSpeedVar (IPD Speed Options)
*   **Target**: `IpdSpeedVar.ItemList`
*   **Trigger**: `HandleM8322VariableModelChangeAsync` (case "Align Speed(RPM)")
*   **Change Flow**: `AlignSpeed.Value` => `baseValue` (Selected Item) => `Divisors List` => `IpdSpeedVar.ItemList`
*   **Implementation**:
```csharp
decimal baseValue = Convert.ToDecimal(AlignSpeed.ItemList[alignIndex]);
var divisors = new decimal[] { 4m, 8m, 16m, 32m };
var list = new List<object?>(4);
for (int i = 0; i < divisors.Length; i++)
    list.Add(baseValue / divisors[i]);
IpdSpeedVar.ItemList = list;
```

### D. OutputDutyChangeTime (Soft Start Options)
*   **Target**: `OutputDutyChangeTime.ItemList`
*   **Trigger**: `HandleM8322BitModelChangeAsync` (case "Option_ss_double")
*   **Change Flow**: `M8322OptionSsDouble.BinValue` => `Boolean Condition` => `Predefined List Selection` => `OutputDutyChangeTime.ItemList`
*   **Implementation**:
```csharp
if (value) { // Option_ss_double is true
    OutputDutyChangeTime.ItemList = new List<object?>() { 1, 2, 4, 6, 8, 12, 16, 20 };
} else {
    OutputDutyChangeTime.ItemList = new List<object?>() { 0.5, 1, 2, 3, 4, 6, 8, 10 };
}
```

### E. FG Ratio / RPM Setting Lists
*   **Target**: `M8322FgRatioVar.ComboBoxList`, `M8322RpmSettingOpenLoop`, `M8322RpmSettingCloseLoop`
*   **Trigger**: `HandleM8322VariableModelChangeAsync` (case "SO Type")
*   **Change Flow**: `SoTypeVar.Value` => `SoValue` (divisor) => `FgRatioTableSorted` (re-calculation) => `Lists Update`
*   **Implementation**:
```csharp
// Recalculation logic in M8322FgRatioTable property:
decimal soValue = StaticProperty.SelectedChip.ToLower().Contains("m8322ba") ? (decimal)SoValue : 4;
// Value = Math.Round(30690m * i * 4 / 31m / soValue, 1);

// Application case "SO Type":
M8322FgRatioVar.ComboBoxList = FgRatioTableSorted;
M8322RpmSettingOpenLoop = FgRatioTableSorted;
M8322RpmSettingCloseLoop = FgRatioTableSorted;
```

---

## 2. Dynamic Value / Bit-Mapping (Bidirectional)

### A. PWM Frequency Selection [Bidirectional]
*   **Target**: `M8322PwmFrequencySelectedIndex`, `M83220X0406.BinValue`, `M83220X0107.BinValue`
*   **Implementation**:
```csharp
// UI -> Bits
M83220X0406.BinValue = (value & 0x01) == 0x01;
M83220X0107.BinValue = (value & 0x02) == 0x02;

// Bits -> UI
M8322PwmFrequencySelectedIndex = (uint?)(
    ((M83220X0107.BinValue ?? false) ? 0x02 : 0x00)
    | ((M83220X0406.BinValue ?? false) ? 0x01 : 0x00)
);
```

### B. Acceleration Stability [Bidirectional]
*   **Target**: `M8322AccelerationStabilitySelectedIndex`, `x0F_03.BinValue`, `x05_07.BinValue`
*   **Implementation**:
```csharp
// UI -> Bits
switch (value) {
    case 1: x0F_03.BinValue = true; x05_07.BinValue = false; break;
    // ...
}

// Bits -> UI
M8322AccelerationStabilitySelectedIndex =
    ((x05_07?.BinValue == true) ? 2 : 0) | ((x0F_03?.BinValue == true) ? 1 : 0);
```

### C. PID / Kp Settings [Bidirectional]
*   **Target**: `M8322Kp`, `UpdateTimeOption.BinValue`, `SteadyZoneOption.BinValue`
*   **Implementation**:
```csharp
// Bits -> UI
M8322Kp = (M8322UpdateTimeOption.BinValue == true ? 1 : 0) << 1 
        | (M8322SteadyZoneOption.BinValue == true ? 1 : 0);
```

### D. Ipd Detection Current [Bidirectional]
*   **Target**: `M8322IpdDetectionCurrent`, `M83220X0D03Bit.BinValue`, `M83220X0C00Bit.BinValue`
*   **Implementation**:
```csharp
// UI -> Bits
M83220X0D03Bit.BinValue = (value & 0x02) == 0x02;
M83220X0C00Bit.BinValue = (value & 0x01) == 0x01;

// Bits -> UI
M8322IpdDetectionCurrent = (M83220X0D03Bit.BinValue == true ? 0x02 : 0x00)
                         | (M83220X0C00Bit.BinValue == true ? 0x01 : 0x00);
```

### E. Floating Phase [Bidirectional]
*   **Target**: `M8322FloatingPhase`, `M83220X0205Bit.BinValue`, `M83220X0B01Bit.BinValue`
*   **Implementation**:
```csharp
// UI -> Bits
M83220X0205Bit.BinValue = (value & 0x02) == 0x02;
M83220X0B01Bit.BinValue = (value & 0x01) == 0x01;

// Bits -> UI
M8322FloatingPhase = (M83220X0205Bit.BinValue == true ? 0x02 : 0x00)
                   | (M83220X0B01Bit.BinValue == true ? 0x01 : 0x00);
```

### F. Ipd CL Level [Bidirectional]
*   **Target**: `M8322IpdClLevelValue`, `M8322IpdClLevelBit1.BinValue`, `M8322IpdClLevelBit0.BinValue`
*   **Implementation**:
```csharp
// UI -> Bits
M8322IpdClLevelBit1.BinValue = (value & 0x02) == 0x02;
M8322IpdClLevelBit0.BinValue = (value & 0x01) == 0x01;

// Bits -> UI
M8322IpdClLevelValue = (M8322IpdClLevelBit1?.BinValue == true ? 1 : 0) << 1
                     | (M8322IpdClLevelBit0?.BinValue == true ? 1 : 0);
```

### G. RPM Selection & FG Ratio Sync
*   **Target**: `M8322FgRatioVar.Value`, `M8322Rpm1Setting`, `M8322Rpm2Setting`
*   **Implementation**:
```csharp
// Selection Change logic
switch (FanCurveMode) {
    case SpeedProfile.COO:
    case SpeedProfile.CCO:
    case SpeedProfile.COP:
        M8322FgRatioVar.Value = M8322RpmSettingCloseLoopSelectedIndex;
        break;
}
```

### H. Startup Mutual Exclusivity
*   **Target**: `OneCycleStartup.BinValue`, `FullDutyStartupBit.BinValue`, `AlignCycleVar.Value`, `AlignSpeed.Value`
*   **Implementation**:
```csharp
if (index == 1) {
    OneCycleStartup.BinValue = true;
    FullDutyStartupBit.BinValue = false;
} else if (index == 2) {
    OneCycleStartup.BinValue = false;
    FullDutyStartupBit.BinValue = true;
    AlignCycleVar.Value = 0;
    AlignSpeed.Value = 2;
}
```

---

## 3. UI Property Dependencies (ObservableProperty)

These properties are automatically recalculated and updated in the UI whenever their underlying dependencies change.

### A. Calculated RPM Settings
*   **Target**: `M8322Rpm1Setting`, `M8322Rpm2Setting`
*   **Dependencies**: `Rp1Var.Value`, `Rp2Var.Value`, `CloseLoopSetting`
*   **Implementation**:
```csharp
// Source: UpdateM8322SpeedCurve()
M8322Rpm1Setting = (Rp1Var?.Value != null)
    ? Math.Round((decimal)(Rp1Var.Value * 0.782m * closeLoopSetting / 100m), 1)
    : null;

M8322Rpm2Setting = (Rp2Var?.Value != null)
    ? Math.Round((decimal)((Rp2Var.Value * 0.782m + 50.734m) * closeLoopSetting / 100m), 1)
    : null;
```

### B. Speed Curve Points (Start/Stop/Loop)
*   **Target**: `M8322RunStartPoint`, `M8322RunStopPoint`, `M8322Close2OpenPoint`, `M8322Open2ClosePoint`
*   **Dependencies**: `Xp1`, `Xp2`, `Xp1Mode`, `FanCurveMode`
*   **Implementation**:
```csharp
// Source: UpdateSpeedCurveStartStopInfo()
if (Xp1 > 0) {
    if (!FancurveMinMode && Xp1Mode > 0) {
        M8322RunStartPoint = (decimal?)(Xp1Mode + 1.2);
        M8322RunStopPoint = (decimal?)Xp1Mode;
    }
    // Mode specific logic for Close2Open / Open2Close
    switch (FanCurveMode) {
        case SpeedProfile.COO:
            M8322Close2OpenPoint = (decimal?)(Xp1 + 1.2);
            M8322Open2ClosePoint = (decimal?)Xp1;
            break;
    }
}
```

### C. Speed Curve Visualization
*   **Target**: `M8322SpeedCurveChart`
*   **Dependencies**: All coordinate variables (`Xp`, `Yp`, `Rp`, `FanCurveMode`)
*   **Logic**: Re-rendered using ScottPlot via `UpdateM8322SpeedCurvePlot()`.

---

## 4. Maintenance Notes

1.  **Infinite Loop Prevention**: Bidirectional properties MUST use guard flags.
2.  **Null-Restore Pattern**: Used to force UI refresh after metadata changes.
3.  **Hardcoded Scaling**: Coefficients like `0.782` are critical for hardware data translation.