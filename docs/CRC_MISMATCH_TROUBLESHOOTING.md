# CRC Mismatch Troubleshooting Guide

**Problem**: Python script CRC doesn't match GUI CRC
**Example**: GUI shows 0xC381, Python calculates 0x9A88

## Root Cause

The **GUI CRC** and **CSV Export** use **different sets of registers**!

### GUI CRC Calculation

Located in `Services/Data/ChipSnapshotService.cs:64-100`:

```csharp
// 篩選出周邊 Tag 不含 "backdoor" 的暫存器
var targetViewModels = allRegisters
    .Where(r => {
        var peripheral = r.Peripheral ?? r.Parent?.Peripheral;
        return !(peripheral?.Tag?.Contains("backdoor", StringComparison.OrdinalIgnoreCase) ?? false);
    })
    .ToList();
```

**GUI CRC includes**:
- ✅ ALL non-backdoor registers
- ✅ From ALL peripherals (visible AND hidden)
- ❌ Excludes only peripherals tagged with "backdoor"

### CSV Export

Located in `ViewModels/RegisterViewViewModel.cs:3251-3296`:

```csharp
// 僅匯出可見的周邊
if (!peripheralNode.IsVisible)
{
    skippedPeripherals++;
    continue;
}
```

**CSV Export includes**:
- ✅ Only registers from **VISIBLE** peripherals
- ❌ Skips hidden peripherals

## Solution

To match the GUI CRC, you must export **ALL peripherals** (not just the ones you made visible).

### Step-by-Step Fix

1. **In Register View**, open **Peripheral Display** menu (right-click)
2. **Check ALL peripherals** (make them all visible)
   - ⚠️ Do NOT uncheck any peripherals
3. **Export to CSV**: Right-click → "Dump Registers to CSV"
4. **Run Python script** on the new CSV file
5. **CRC should now match!**

### Example

**Scenario 1: Only "General" Peripheral Visible**
```
Visible peripherals: 1/8
Exported registers: 16
GUI CRC: 0xC381 (includes all 8 peripherals)
CSV CRC: 0x9A88 (only includes 1 peripheral)
❌ MISMATCH!
```

**Scenario 2: ALL Peripherals Visible**
```
Visible peripherals: 8/8
Exported registers: 124
GUI CRC: 0xC381 (includes all 8 peripherals)
CSV CRC: 0xC381 (includes all 8 peripherals)
✅ MATCH!
```

## Verification Steps

### 1. Check Peripheral Count

When you export, the success message shows:
```
已匯出 XXX 個暫存器 (Y/Z 個周邊) 到 filename.csv
```

- `Y` = visible peripherals (exported)
- `Z` = total peripherals

**To match GUI CRC**: Y should equal Z (all peripherals exported)

### 2. Check CSV File Size

Compare the number of registers:
- **JSON file** (from Save Configuration): Shows total registers used for GUI CRC
- **CSV file**: Should have same number of registers

Example:
```json
{
  "RegisterCrc": 50049,  // 0xC381
  "Registers": [
    // 124 registers total
  ]
}
```

If CSV only has 16 registers but JSON has 124, that's the problem!

### 3. Check Logs

Look for this message in Console:
```
[CSV Export] Skipping hidden peripheral: XXX
```

If you see this, it means you're not exporting all peripherals.

## Alternative: Calculate CRC for Specific Peripheral Only

If you **intentionally** want to verify CRC for only one peripheral (like "General" for Programming Mode), you need to:

1. **Modify the GUI CRC calculation** to only include that peripheral
2. **OR** accept that CSV CRC will differ from GUI CRC

The GUI CRC currently **always includes all non-backdoor peripherals**, regardless of visibility.

## Technical Details

### Why This Design?

The GUI CRC is designed to represent the **complete chip state** (excluding backdoor registers for security). This is useful for:
- Configuration snapshots
- Chip verification
- File integrity checks

The CSV export respects **user's visibility selection** to allow:
- Exporting specific peripherals for analysis
- Reducing file size
- Focusing on relevant registers

### What About "backdoor" Peripherals?

Peripherals tagged with `"tag": "backdoor"` are:
- ❌ **Excluded from GUI CRC** (always)
- ✅ **Can be exported to CSV** (if visible and not in User Mode)

This is intentional - backdoor registers are security-sensitive and shouldn't affect the standard CRC.

## Quick Reference

| Situation | GUI CRC Includes | CSV Export Includes | Match? |
|-----------|------------------|---------------------|---------|
| All peripherals visible | All non-backdoor | All non-backdoor | ✅ YES |
| Some peripherals hidden | All non-backdoor | Only visible | ❌ NO |
| Only "General" visible | All non-backdoor | Only "General" | ❌ NO |
| Backdoor visible | All non-backdoor | All visible (including backdoor) | ❌ NO* |

\* CSV may include backdoor registers if visible, but GUI CRC never includes them.

## Summary

**To match GUI CRC**:
1. Make ALL peripherals visible
2. Export to CSV
3. CRC should match

**If intentionally exporting subset**:
- Accept that CSV CRC ≠ GUI CRC
- Use CSV CRC to verify that specific subset

---

**Created**: 2026-02-06
**Related**: CRC_CALCULATION_FIX.md, CSV_REGISTER_EXPORT_FEATURE.md
