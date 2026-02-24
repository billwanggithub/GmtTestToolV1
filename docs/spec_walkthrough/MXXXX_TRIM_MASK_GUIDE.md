# Trim Mask Guide

## Background

### What are Trim Values?

Trim values are **factory calibration bits** burned into registers during production. They compensate for manufacturing variations (e.g., clock frequency drift, current offsets). Each chip coming off the production line may have **different trim values**, even though the user-configured settings are identical.

### The Problem

CRC checksum calculation covers all non-backdoor registers. Since trim bits vary per chip, two chips with identical user settings produce **different CRCs** — making CRC useless for comparing configurations across chips.

### The Solution

**Trim masks** define which bits in specific registers are factory trim values. During CRC calculation, these bits are **cleared** (masked to 0) before hashing, so the CRC reflects only user-configured settings.

```
Masking logic:  maskedValue = value & ~trimMask
Example:        value=0xFF, trimMask=0x3F → maskedValue = 0xFF & ~0x3F = 0xC0
                (lower 6 bits cleared, upper 2 bits preserved)
```

### Migration from V0

In the old project (GmtTestToolV0), trim masks were **hard-coded** in `StaticProperty.cs`. This implementation moves them into `chips/MXXXX.json` as data-driven definitions.

---

## Chip Trim Mask Reference

| Chip | Address | Mask | Bits Masked | Description |
|------|---------|------|-------------|-------------|
| **M8322BB** | 0x00 | 0x3F | [5:0] | Trim bits in REG00 |
| **M8322BB** | 0x01 | 0x0F | [3:0] | Trim bits in REG01 |
| **M8322BB** | 0x0E | 0xFF | [7:0] | Entire REG0E is trim |
| **M8322BC** | 0x00 | 0x3F | [5:0] | (same as M8322BB) |
| **M8322BC** | 0x01 | 0x0F | [3:0] | (same as M8322BB) |
| **M8322BC** | 0x0E | 0xFF | [7:0] | (same as M8322BB) |
| **M8322CA** | 0x00 | 0x3F | [5:0] | (same as M8322BB) |
| **M8322CA** | 0x01 | 0x0F | [3:0] | (same as M8322BB) |
| **M8322CA** | 0x0E | 0xFF | [7:0] | (same as M8322BB) |
| **M8421AA** | 0x0D | 0x3F | [5:0] | Trim bits in REG0D |
| **M8421BA** | 0x0D | 0x3F | [5:0] | (same as M8421AA) |
| **M8314AA** | — | — | — | REG7E/7F in Backdoor → excluded from CRC automatically |
| **M8160AA** | — | — | — | REG7E/7F moved to Backdoor → excluded from CRC automatically |

**Key insight**: Backdoor registers are already excluded from CRC calculation (`ChipSnapshotService.cs`), so trim registers that live in the Backdoor peripheral don't need trim masks.

---

## JSON Schema

Trim masks are defined at the **chip level** in `chips/MXXXX.json`, between `pgmOptions` and `peripherals`:

```json
{
  "name": "M8322BB",
  "protocol": "uart",
  "tag": "M8322BB",
  "addressSize": 8,
  "valueSize": 8,
  "pgmOptions": { "pattern": "legacy", "cascadable": false },
  "trimMasks": [
    { "addressOffset": "0x00", "mask": "0x3F" },
    { "addressOffset": "0x01", "mask": "0x0F" },
    { "addressOffset": "0x0E", "mask": "0xFF" }
  ],
  "peripherals": [ ... ]
}
```

### Fields

| Field | Type | Description |
|-------|------|-------------|
| `addressOffset` | `string` | Hex string (e.g., `"0x00"`). Register address offset (matches `RegisterData.AddressOffset`) |
| `mask` | `string` | Hex string (e.g., `"0x3F"`). Bits set to 1 = trim bits to be cleared during CRC |

### Rules

- `trimMasks` is **optional** — omit it for chips with no trim registers (or where trim registers are already in Backdoor)
- `addressOffset` must match a register's `addressOffset` within the **same chip** (any peripheral)
- `mask` must be a valid hex string prefixed with `0x`
- A mask of `"0xFF"` means the entire register value is trim data

---

## Code Flow

### 1. JSON Loading (`JsonParser.cs`)

During chip definition parsing, each register is checked against the chip's `trimMasks` array:

```
MXXXX.json → JsonParser.ParseJsonFile()
  → for each register:
    → lookup trimMasks by AddressOffset
    → if found: RegisterModel.TrimMask = parsed hex value
    → if not found: RegisterModel.TrimMask = null
```

### 2. CRC Calculation (`ChipSnapshotService.cs`)

Two CRC overloads both apply the mask:

```
CalculateStandardCrc(registers)
  → filter out backdoor peripherals
  → sort by absolute address
  → for each register:
    → if TrimMask != null: value = value & ~TrimMask
    → AppendValueBytes(value, size)
  → CRC16 hash
```

### 3. Data Propagation

```
RegisterModel.TrimMask              (set by JsonParser)
  → RegisterValueEntry.TrimMask     (propagated by ChipSnapshotService.SaveSnapshotAsync
                                      and RegisterViewViewModel)
  → used in both CRC overloads
```

---

## How to Add Trim Masks for a New Chip

1. **Identify trim registers**: Check the chip datasheet or V0 `StaticProperty.cs` for which register bits are factory calibration values.

2. **Decide: Backdoor or Mask?**
   - If the trim register is already in (or should be in) the **Backdoor** peripheral → move it there, no mask needed.
   - If the trim register contains a mix of user bits and trim bits → add a `trimMask`.

3. **Add to JSON**: Add a `trimMasks` array to the chip definition:

   ```json
   "trimMasks": [
     { "addressOffset": "0x__", "mask": "0x__" }
   ]
   ```

4. **Verify**: Launch the app, select the chip, and confirm CRC stays consistent across chips with different trim values.

---

## Files Modified

| File | Change |
|------|--------|
| `chips/MXXXX.json` | Added `trimMasks` to 5 chips; moved M8160AA REG7E/7F to Backdoor |
| `Models/JsonModels.cs` | Added `TrimMaskData` class + `ChipData.TrimMasks` property |
| `Models/RegisterModel.cs` | Added `TrimMask` property (`uint?`) |
| `Models/ChipSnapshotModel.cs` | Added `TrimMask` to `RegisterValueEntry` |
| `Services/Data/JsonParser.cs` | Parses hex mask, maps to `RegisterModel.TrimMask` |
| `Services/Data/ChipSnapshotService.cs` | Applies `value & ~trimMask` in both CRC overloads; propagates TrimMask in snapshot entries |
| `ViewModels/RegisterViewViewModel.cs` | Propagates `TrimMask` when creating `RegisterValueEntry` |
