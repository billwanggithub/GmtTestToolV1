> **ARCHIVED** (2026-02-16): This document's content has been consolidated into
> [`docs/M8322CA_SPEED_CURVE_GUIDE.md`](../M8322CA_SPEED_CURVE_GUIDE.md) (Section 6: Dropdown Specifications)
> and [`docs/M8322CA_SPEED_CURVE_BACKEND.md`](../M8322CA_SPEED_CURVE_BACKEND.md) (Appendix A: Initialization Order).

# M8322CA Speed Curve Dynamic Dropdown Lists

## Overview

The M8322CA Speed Curve page contains multiple dynamically generated dropdown lists (ComboBoxes). Each dropdown is backed by a `FieldModel` (accessed via `RegisterItemViewModel`) that maps to specific register bits. The dropdown items (`ItemList` or `ComboBoxList`) are recalculated whenever speed curve parameters change.

All dropdowns share a common pattern:

```
Register bits
    │
    ▼
FieldModel (via RegisterItemViewModel)
    │
    ▼
ItemList / ComboBoxList (dynamically calculated options)
    │
    ▼
ComboBox (SelectedIndex = register value)
```

## Common Patterns

### FieldModel Structure

Each dropdown is accessed via a `RegisterItemViewModel` property (e.g., `Field0502`), containing a `FieldModel` (`Field0502.Field`) with:
- `Name` — display label (e.g., "XP1(%)")
- `NumericValue` — currently selected register value
- `ItemList` — dropdown items shown in the ComboBox (for simple dropdowns)
- `ComboBoxList` — list of `ComboBoxDataModel` (for FG Ratio / RPM dropdowns)
- `FormattedValue` — the display value at the current index

### Value Preservation Pattern

After rebuilding `ItemList`, `Field.Refresh()` is called to force WPF binding update:

```csharp
field.ItemList = newList;
field.Refresh();   // triggers PropertyChanged for all display properties
```

### XAML Binding Pattern

Speed curve dropdowns bind directly to `RegisterItemViewModel` properties via the register tree template system. RPM dropdowns use `List<ComboBoxDataModel>` with `SelectedValue`/`SelectedValuePath` binding.

---

## Speed Curve Dropdowns

All of the following dropdowns are rebuilt together inside `UpdateSpeedCurveLists()`, which is guarded by a `_isUpdatingSpeedCurveLists` re-entry flag to prevent recursion.

### Derived Display Values

The computed display values used in formulas are derived from register `NumericValue`:

```csharp
uint xp1 = Field0502?.Field?.NumericValue ?? 0;   // XP1 register value
uint xp2 = Field0600?.Field?.NumericValue ?? 0;   // XP2 register value
uint yp1 = Field0700?.Field?.NumericValue ?? 0;   // YP1 register value
uint yp2 = Field0800?.Field?.NumericValue ?? 0;   // YP2 register value
uint rp1 = Field0900?.Field?.NumericValue ?? 0;   // RP1 register value
uint rp2 = Field0A00?.Field?.NumericValue ?? 0;   // RP2 register value
```

---

### 1. SpeedCurveVar — Speed Curve Mode (COO/CCO/OOO/COP)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0500`                    |
| Register       | REG 0x05, bits [1:0]           |
| Bit width      | 2 bits (4 options)             |
| ItemList type  | Static (defined in register JSON) |

```csharp
Field0500 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 0);
```

**Options (static, enum-based):**

| Index | Value |
|-------|-------|
| 0     | COO   |
| 1     | CCO   |
| 2     | OOO   |
| 3     | COP   |

This dropdown is **not dynamically rebuilt**, but changing its value triggers `UpdateSpeedCurveLists()` and `ThrottleRequestPlotUpdate()` via `OnFieldPropertyChanged`.

---

### 2. Xp1Var — XP1(%)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0502`                    |
| Register       | REG 0x05, bits [7:2]           |
| Bit width      | 6 bits (64 options)            |
| ItemList type  | Dynamic                        |

```csharp
Field0502 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 2);
```

**Formula (same for all modes):**

```csharp
// Inside UpdateSpeedCurveLists() — initialized only if ItemList is null/empty
Field0502.Field.ItemList = Enumerable.Range(0, 32)
    .Select(i => (object?)FormattableString.Invariant($"{i * 1.564:F3}"))
    .ToList();
```

> Note: Despite 6 bits in the register, the current implementation generates 32 items (5-bit range).

**Example (32 items):** `0.000, 1.564, 3.128, 4.692, ... , 48.484`

**Derived values:**

```csharp
Xp1Setting = $"{xp1 * 1.564:F1}%";
```

---

### 3. Xp2Var — XP2(%)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0600`                    |
| Register       | REG 0x06, bits [3:0]           |
| Bit width      | 4 bits (16 options)            |
| ItemList type  | Dynamic, mode-dependent        |

```csharp
Field0600 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x06, 0);
```

**Formula:**

```csharp
if (isOOO)  // mode == 2 && chip contains "m8322c"
    // Base 75, Step 3.128
    ItemList[i] = format(75 - (15 - i) * 3.128, 3 decimals)
else
    // Base 53.08, Step 3.128
    ItemList[i] = format(i * 3.128 + 53.08, 3 decimals)
```

**Example (default, 16 items):** `53.080, 56.208, 59.336, ... , 100.000`

**Example (OOO + M8322C, 16 items):** `28.080, 31.208, 34.336, ... , 75.000`

**Derived values:**

```csharp
Xp2Setting = $"{xp2 * 3.128 + 53.08:F1}%";
```

---

### 4. Yp1Var — YP1(%)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0700`                    |
| Register       | REG 0x07, bits [5:0]           |
| Bit width      | 6 bits (64 options)            |
| ItemList type  | Dynamic                        |

```csharp
Field0700 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x07, 0);
```

**Formula (same for all modes):**

```csharp
ItemList[i] = format(i * 0.782, 3 decimals)   // 64 items
```

**Example (64 items):** `0.000, 0.782, 1.564, 2.346, ... , 49.266`

**Derived values:**

```csharp
Yp1Setting = $"{yp1 * 0.782:F1}%";
MinDutySetting = $"{yp1 * 0.782 * 0.5:F4}";
```

---

### 5. Yp2Var — YP2(%)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0800`                    |
| Register       | REG 0x08, bits [5:0]           |
| Bit width      | 6 bits (64 options)            |
| ItemList type  | Dynamic, mode-dependent        |

```csharp
Field0800 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x08, 0);
```

**Formula:**

```csharp
if (isOOO)  // mode == 2 && chip contains "m8322c"
    // Descending from 75
    ItemList[i] = format(75 - (63 - i) * 0.782, 3 decimals)
else
    // Ascending from 50.734
    ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)
```

**Example (default, 64 items):** `50.734, 51.516, 52.298, ... , 100.000`

**Example (OOO + M8322C, 64 items):** `25.734, 26.516, 27.298, ... , 75.000`

**Derived values:**

```csharp
Yp2Setting = $"{yp2 * 0.782 + 50.734:F1}%";
```

---

### 6. Rp1Var — RP1(%) / XP3(%)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0900`                    |
| Register       | REG 0x09, bits [5:0]           |
| Bit width      | 6 bits (64 options)            |
| ItemList type  | Dynamic, mode-dependent        |
| Name changes   | "RP1(%)" or "XP3(%)" depending on mode |

```csharp
Field0900 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x09, 0);
```

**Formula:**

```csharp
if (isOOO)  // mode == 2 && chip contains "m8322c"
    Field0900.Field.Name = "XP3(%)";
    ItemList[i] = format(100 - (63 - i) * 0.782, 3 decimals)
else
    Field0900.Field.Name = "RP1(%)";
    ItemList[i] = format(i * 0.782, 3 decimals)
```

**Example (default, 64 items):** `0.000, 0.782, 1.564, ... , 49.266`

**Example (OOO + M8322C, 64 items):** `50.734, 51.516, 52.298, ... , 100.000`

---

### 7. Rp2Var — RP2(%) / YP3(%)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0A00`                    |
| Register       | REG 0x0A, bits [5:0]           |
| Bit width      | 6 bits (64 options)            |
| ItemList type  | Dynamic                        |
| Name changes   | "RP2(%)" or "YP3(%)" depending on mode |

```csharp
Field0A00 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0A, 0);
```

**Formula (same for all modes):**

```csharp
ItemList[i] = format(i * 0.782 + 50.734, 3 decimals)   // 64 items
```

**Name change (label only, no formula change):**

```csharp
if (isOOO)  // mode == 2 && chip contains "m8322c"
    Field0A00.Field.Name = "YP3(%)";
else
    Field0A00.Field.Name = "RP2(%)";
```

**Example (64 items):** `50.734, 51.516, 52.298, ... , 100.000`

---

### 8. Xp1ModeVar — XP1 Shutdown Mode(%)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0806`                    |
| Register       | REG 0x08, bits [7:6]           |
| Bit width      | 2 bits (4 options)             |
| ItemList type  | Dynamic, depends on XP1 value  |

```csharp
Field0806 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x08, 6);
```

**Formula:**

```csharp
double xp1Val = Field0502.Field.NumericValue * 1.564;
Field0806.Field.ItemList = new List<object?>
{
    $"{xp1Val:F3}",                                        // Option 0: XP1 as-is
    $"{Math.Max(0, Math.Round(xp1Val - 3.125, 3)):F3}",   // Option 1: XP1 - 3.125
    $"{Math.Max(0, Math.Round(xp1Val - 6.25, 3)):F3}",    // Option 2: XP1 - 6.25
    $"{Math.Max(0, Math.Round(xp1Val - 9.375, 3)):F3}",   // Option 3: XP1 - 9.375
};
```

Each option subtracts a progressively larger offset from the current XP1 value: **0, 3.125, 6.25, 9.375**. Values are clamped to a minimum of 0.

**Example:** If XP1 = 25.0:

| Index | Calculation    | Display Value |
|-------|----------------|---------------|
| 0     | 25.0           | 25.000        |
| 1     | 25.0 - 3.125   | 21.875        |
| 2     | 25.0 - 6.25    | 18.750        |
| 3     | 25.0 - 9.375   | 15.625        |

---

## RPM Setting Dropdowns

The RPM setting dropdowns use a different pattern from the speed curve dropdowns above. Instead of `FieldModel` with `ItemList`, they use `List<ComboBoxDataModel>` with `SelectedValue`/`SelectedValuePath` binding. Each `ComboBoxDataModel` has:
- `Index` — the register value (used as `SelectedValue`)
- `Value` — the display value (shown via `DisplayMemberPath`)

### 9. FG Ratio — Field0B02

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel field| `Field0B02`                    |
| Register       | REG 0x0B, bits [7:2]           |
| Bit width      | 6 bits (64 entries)            |
| List type      | ComboBoxList (computed from FG Ratio table) |

```csharp
Field0B02 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0B, 2);
Field0B02.Field.ComboBoxList = sortedTable;  // set inside UpdateFgRatioList()
```

**FG Ratio Table Calculation:**

M8322CA always uses `soValue = 4` (only M8322BA uses dynamic SO Type lookup).

```csharp
// Inside UpdateFgRatioList()
decimal soValue = 4;   // M8322CA: fixed

var rawTable = new List<ComboBoxDataModel>();
for (uint i = 0; i < 64; i++)
{
    if (i == 0x00 || i == 0x20)
        rawTable.Add(new ComboBoxDataModel(i, null));          // null entries (filtered out)
    else if (i < 0x20)
        rawTable.Add(new ComboBoxDataModel(i,
            Math.Round(30690m * i * 4 / 31m / soValue, 1)));   // ascending formula
    else
        rawTable.Add(new ComboBoxDataModel(i,
            Math.Round(30690m * 4 / (i - 0x20) / soValue, 1))); // inverse formula
}
```

```csharp
// Filtered and sorted for display
var sortedTable = rawTable
    .Where(x => x.Value != null)
    .OrderBy(x => Convert.ToDecimal(x.Value))
    .ToList();
```

**Key points:**
- Register values `0x00` and `0x20` produce null entries and are excluded from the dropdown
- For `i < 0x20`: RPM grows linearly with register value (ascending)
- For `i >= 0x20` (excluding `0x20`): RPM is inversely proportional to `(i - 0x20)` (descending in register order, but sorted ascending in the dropdown)
- The final list has **62 entries** (64 - 2 nulls), sorted by RPM value ascending

The FG Ratio register (REG 0x0B) is the **shared backing register** for the Close Loop and Open Loop RPM dropdowns. When the user selects a value from either RPM dropdown, the FG Ratio register is updated accordingly (depending on the speed profile mode).

---

### 10. Close Loop RPM (閉環轉速)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel property | `RpmSettingCloseLoop`      |
| Selection property | `RpmSettingCloseLoopSelectedIndex` (type: `uint?`, defined in `M8322ViewModelBase`) |
| Data source    | `sortedTable` (from `UpdateFgRatioList()`) |
| Visibility     | Hidden when mode is OOO (index 2) |

```csharp
// Inside UpdateFgRatioList()
RpmSettingCloseLoop = new List<ComboBoxDataModel>(sortedTable);
```

```xml
<!-- Pseudo XAML -->
<StackPanel Visibility="{visible when mode in [0, 1, 3] i.e. COO/CCO/COP}">
    <TextBlock Text="Close Loop RPM" Background="DarkGreen"/>
    <ComboBox
        DisplayMemberPath="Value"
        ItemsSource="{Binding RpmSettingCloseLoop}"
        SelectedValue="{Binding RpmSettingCloseLoopSelectedIndex}"
        SelectedValuePath="Index"/>
</StackPanel>
```

**FG Ratio Register Write-back:**

When the user selects a Close Loop RPM value, the FG Ratio register is updated based on the speed profile mode:

```csharp
// Inside OnCloseLoopRpmSelectionChanged()
uint mode = Field0500?.Field?.NumericValue ?? 0;
uint? selectedIdx = RpmSettingCloseLoopSelectedIndex;
if (selectedIdx != null && selectedIdx != 0 && mode != 2)  // not OOO
{
    Field0B02.Field.NumericValue = selectedIdx.Value;
}
```

**Circular trigger safety:** `Field0B02` change triggers `ThrottleUpdateRpmSettings()` (recalculates RPM1/RPM2 display), but does NOT trigger `UpdateFgRatioList()` (that only triggers on `Field0400` change). So no infinite loop.

---

### 11. Open Loop RPM (開環轉速)

| Property       | Detail                         |
|----------------|--------------------------------|
| ViewModel property | `RpmSettingOpenLoop`       |
| Selection property | `RpmSettingOpenLoopSelectedIndex` (type: `uint?`, defined in `M8322ViewModelBase`) |
| Data source    | `sortedTable` (from `UpdateFgRatioList()`) |
| Visibility     | Currently commented out in XAML |

```csharp
// Inside UpdateFgRatioList()
RpmSettingOpenLoop = new List<ComboBoxDataModel>(sortedTable);
```

```xml
<!-- Pseudo XAML (currently commented out in the view) -->
<StackPanel>
    <TextBlock Text="Open Loop" Background="DarkGreen"/>
    <ComboBox
        DisplayMemberPath="Value"
        ItemsSource="{Binding RpmSettingOpenLoop}"
        SelectedValue="{Binding RpmSettingOpenLoopSelectedIndex}"
        SelectedValuePath="Index"/>
</StackPanel>
```

**FG Ratio Register Write-back:**

When the user selects an Open Loop RPM value, the FG Ratio register is updated based on the speed profile mode:

```csharp
// Inside OnOpenLoopRpmSelectionChanged()
uint mode = Field0500?.Field?.NumericValue ?? 0;
uint? selectedIdx = RpmSettingOpenLoopSelectedIndex;
if (selectedIdx != null && selectedIdx != 0 && mode == 2)  // OOO only
{
    Field0B02.Field.NumericValue = selectedIdx.Value;
}
```

---

### RPM Setting Auto-Assignment by Mode

When the speed profile changes, `AutoAssignRpmSelections(mode)` is called at the end of `UpdateSpeedCurveLists()` to validate and auto-assign the Close Loop and Open Loop selections:

```csharp
// Inside AutoAssignRpmSelections(uint mode)
var sortedList = RpmSettingCloseLoop;
if (sortedList == null || sortedList.Count == 0) return;
uint lastIndex = sortedList.Last().Index;  // highest RPM value

switch (mode)
{
    case 0: // COO
    case 3: // COP
        // Close loop required; open loop mirrors close loop
        if (RpmSettingCloseLoopSelectedIndex == null || RpmSettingCloseLoopSelectedIndex == 0)
            RpmSettingCloseLoopSelectedIndex = lastIndex;
        RpmSettingOpenLoopSelectedIndex = RpmSettingCloseLoopSelectedIndex;
        break;

    case 1: // CCO
        // Both close loop and open loop required independently
        if (RpmSettingCloseLoopSelectedIndex == null || RpmSettingCloseLoopSelectedIndex == 0)
            RpmSettingCloseLoopSelectedIndex = lastIndex;
        if (RpmSettingOpenLoopSelectedIndex == null || RpmSettingOpenLoopSelectedIndex == 0)
            RpmSettingOpenLoopSelectedIndex = lastIndex;
        break;

    case 2: // OOO
        // Only open loop required
        if (RpmSettingOpenLoopSelectedIndex == null || RpmSettingOpenLoopSelectedIndex == 0)
            RpmSettingOpenLoopSelectedIndex = lastIndex;
        break;
}
```

---

### RPM1 / RPM2 Calculated Display Values

The RPM1 and RPM2 settings are **read-only display values** calculated from RP1/RP2 register values and the Close Loop RPM selection:

```csharp
// Inside UpdateRpmSettings()
// Look up close loop RPM value using LINQ (sorted list, cannot use array index)
uint closeLoopIdx = RpmSettingCloseLoopSelectedIndex ?? 0;
var item = RpmSettingCloseLoop?.FirstOrDefault(x => x.Index == closeLoopIdx);
decimal closeLoopRpm = (item?.Value != null) ? Convert.ToDecimal(item.Value) : 0;

// RPM1 = RP1 register value * step * closeLoopRpm / 100
Rpm1Setting = Math.Round(rp1 * 0.782m * closeLoopRpm / 100m, 1).ToString("F1");

// RPM2 = (RP2 register value * step + offset) * closeLoopRpm / 100
Rpm2Setting = Math.Round((rp2 * 0.782m + 50.734m) * closeLoopRpm / 100m, 1).ToString("F1");
```

**Important:** The lookup uses `FirstOrDefault(x => x.Index == closeLoopIdx)` — NOT array indexing — because the list is sorted by RPM value, not by register index.

Note: These use the **register value** (`Field0900.NumericValue`, `Field0A00.NumericValue`) directly in the formula, not the display value.

---

## Initialization Order

The initialization order in `InitializeDynamicBindingsAsync()` is critical:

```
1. UpdateFgRatioList()        // Build sorted RPM list (must be first)
2. UpdateSpeedCurveLists()    // Mode-dependent labels + AutoAssignRpmSelections()
3. await Task.Delay(100)      // Let UI respond
4. UpdateSpeedCurvePoints()   // Calculate XP/YP display values
5. UpdateRpmSettings()        // Calculate RPM1/RPM2 from sorted list (must be last)
```

**Why this order matters:**
- `UpdateRpmSettings()` performs a LINQ lookup on `RpmSettingCloseLoop` — if called before `UpdateFgRatioList()`, the list is empty/null
- `AutoAssignRpmSelections()` inside `UpdateSpeedCurveLists()` needs the sorted list to exist

---

## M8322C OOO Mode Special Behavior

When the speed profile is **OOO** and the chip variant contains **"m8322c"**, the speed curve becomes a 3-point curve instead of 2-point. The following changes occur:

| Standard Name | OOO + M8322C Name | Formula Change |
|---------------|--------------------|-|
| RP1(%)        | XP3(%)             | `i * 0.782` -> `100 - (63 - i) * 0.782` |
| RP2(%)        | YP3(%) (label only)| No formula change |
| XP2(%)        | XP2(%)             | `i * 3.128 + 53.08` -> `75 - (15 - i) * 3.128` |
| YP2(%)        | YP2(%)             | `i * 0.782 + 50.734` -> `75 - (63 - i) * 0.782` |

---

## Update Triggers

Managed by `OnFieldPropertyChanged()` in `M8322caViewModel`, monitoring `NumericValue` changes:

| Trigger Field(s) | Action | Guard Flag |
|-------------------|--------|------------|
| `Field0500` (mode) or `Field0502` (XP1) | `UpdateSpeedCurveLists()` + `ThrottleRequestPlotUpdate()` | `_isUpdatingSpeedCurveLists` |
| `Field0900` (RP1) or `Field0A00` (RP2) or `Field0B02` (FG Ratio) | `ThrottleUpdateRpmSettings()` | `_isRpmUpdatePending` |
| `Field0502`/`Field0600`/`Field0700`/`Field0800`/`Field0900`/`Field0A00`/`Field0604`/`Field0806` | `ThrottleUpdateSpeedCurvePoints()` | `_isSpeedCurveUpdatePending` |
| `Field0400` (SO Type, REG 0x04) | `UpdateFgRatioList()` | `_isUpdatingFgRatio` |

All throttled methods use `Dispatcher.BeginInvoke` at `DispatcherPriority.DataBind` to merge multiple changes in the same cycle.

---

## Register Map Summary

| Property                | ViewModel Field | Register | Bits   | Width | Options Count |
|-------------------------|-----------------|----------|--------|-------|---------------|
| SpeedCurveVar           | `Field0500`     | 0x05     | [1:0]  | 2     | 4 (static)    |
| Xp1Var                  | `Field0502`     | 0x05     | [7:2]  | 6     | 32 (impl.)    |
| Xp2Var                  | `Field0600`     | 0x06     | [3:0]  | 4     | 16            |
| Yp1Var                  | `Field0700`     | 0x07     | [5:0]  | 6     | 64            |
| Yp2Var                  | `Field0800`     | 0x08     | [5:0]  | 6     | 64            |
| Rp1Var / XP3            | `Field0900`     | 0x09     | [5:0]  | 6     | 64            |
| Rp2Var / YP3            | `Field0A00`     | 0x0A     | [5:0]  | 6     | 64            |
| Xp1ModeVar              | `Field0806`     | 0x08     | [7:6]  | 2     | 4             |
| FG Ratio                | `Field0B02`     | 0x0B     | [7:2]  | 6     | 62 (via ComboBoxList, sorted) |
| SO Type                 | `Field0400`     | 0x04     | [2:0]  | 3     | 8 (M8322CA ignores, always soValue=4) |
| Close Loop RPM          | `RpmSettingCloseLoop` / `RpmSettingCloseLoopSelectedIndex` | — | — | — | derived from FG Ratio sorted table |
| Open Loop RPM           | `RpmSettingOpenLoop` / `RpmSettingOpenLoopSelectedIndex` | — | — | — | derived from FG Ratio sorted table |

## File Reference Summary

| Layer            | File                                                      |
|------------------|-----------------------------------------------------------|
| Base class       | `ViewModels/Base/M8322ViewModelBase.cs`                   |
| ViewModel        | `ViewModels/M8322caViewModel.cs`                          |
| Field binding    | `Helpers/RegisterLookupHelper.cs`                         |
| ComboBoxDataModel| `Models/RegisterModel.cs`                                 |
| XAML views       | `Views/M8322ca/SpeedCurve*.xaml`                          |
