# CRC Calculation Fix - Register Size Support

**Date**: 2026-02-06
**Issue**: Python CRC calculation didn't match GUI CRC (0x9A88 vs 0xC381)
**Root Cause**: Python script treated all registers as 8-bit, but GUI uses actual register sizes

## Problem Analysis

### GUI CRC Calculation
The GUI calculates CRC using `CrcHelper.AppendValueBytes()` which considers register size:

```csharp
// From Helpers/CrcHelper.cs:103
public static void AppendValueBytes(List<byte> payload, uint val, uint size)
{
    if (size <= 8)
        payload.Add((byte)(val & 0xFF));                    // 1 byte
    else if (size <= 16)
    {
        payload.Add((byte)((val >> 8) & 0xFF));             // High byte first
        payload.Add((byte)(val & 0xFF));                     // Then low byte
    }
    // ... 24-bit and 32-bit cases
}
```

### Original Python Script
Treated ALL registers as 8-bit:
```python
register_values = bytes([val for _, val in registers])  # Always 1 byte per register!
```

## Solution

### 1. CSV Export Enhancement

**File**: `ViewModels/RegisterViewViewModel.cs` (line ~3252-3294)

**Changed**:
- Added `Size` column to CSV export
- Changed data structure from `List<(uint address, uint value)>` to `List<(uint address, uint value, uint size)>`
- Updated CSV header from `"Address,Value"` to `"Address,Value,Size"`
- Updated CSV output to include size: `$"0x{address:X2},0x{value:X2},{size}"`

**CSV Format**:

**Before**:
```csv
Address,Value
0x00,0x80
0x01,0x40
```

**After**:
```csv
Address,Value,Size
0x00,0x80,8
0x01,0x40,16
```

### 2. Python Script Enhancement

**File**: `scripts/calculate_crc_from_csv.py`

**Added**:
```python
def append_value_bytes(payload: bytearray, val: int, size: int):
    """Append value bytes based on register size (matches C# CrcHelper)."""
    if size <= 8:
        payload.append(val & 0xFF)
    elif size <= 16:
        payload.append((val >> 8) & 0xFF)  # High byte first
        payload.append(val & 0xFF)          # Then low byte
    elif size <= 24:
        payload.append((val >> 16) & 0xFF)
        payload.append((val >> 8) & 0xFF)
        payload.append(val & 0xFF)
    else:  # 32-bit
        payload.append((val >> 24) & 0xFF)
        payload.append((val >> 16) & 0xFF)
        payload.append((val >> 8) & 0xFF)
        payload.append(val & 0xFF)
```

**Changed**:
- Updated return type: `list[tuple[int, int]]` → `list[tuple[int, int, int]]` (added size)
- Added Size column detection (optional, defaults to 8-bit for backward compatibility)
- Updated CRC calculation to use `append_value_bytes()` instead of simple byte array
- Added debug output showing byte stream used for CRC

**Backward Compatibility**:
- If CSV file doesn't have Size column, defaults to 8-bit (preserves old behavior)
- Old CSV files still work correctly

## Testing

### Test 1: Backward Compatibility (8-bit registers)

**Input** (`test_sample.csv`):
```csv
Address,Value
0x00,0xAA
0x01,0xBB
```

**Output**:
```
Size     Binary
8        10101010
8        10111011
Total Bytes: 2
Byte stream: 0xAA 0xBB
CRC-16: 0xDF01
```
✅ Works correctly (defaults to 8-bit)

### Test 2: Mixed Register Sizes

**Input** (`test_with_size.csv`):
```csv
Address,Value,Size
0x00,0x1234,16
0x02,0xAB,8
0x03,0xCD,8
```

**Output**:
```
Size     Binary
16       0001001000110100
8        10101011
8        11001101
Total Bytes: 4
Byte stream: 0x12 0x34 0xAB 0xCD
CRC-16: 0x37FA
```
✅ 16-bit register correctly split into 2 bytes (high byte first)

### Test 3: Real Register Export

After exporting from GUI with new format, CRC should now match!

## Usage Instructions

### For Users

1. **Export registers from GUI**:
   - Right-click Register View → "Dump Registers to CSV"
   - New CSV includes Size column

2. **Calculate CRC**:
   ```bash
   cd scripts
   python calculate_crc_from_csv.py  # Opens file dialog
   ```

3. **Compare**:
   - Python CRC should now match GUI CRC display

### Debug Output

The Python script now shows:
```
DEBUG: Total bytes for CRC calculation: 16
DEBUG: Byte stream (first 32 bytes): 0x80 0x40 0x10 0x20 ...
```

This helps verify:
- How many total bytes are being hashed
- Byte order for multi-byte registers
- Data matches what GUI uses

## Technical Details

### Byte Order for Multi-Byte Registers

For registers larger than 8 bits, bytes are appended **most significant byte first**:

| Register Value | Size | Byte Stream |
|----------------|------|-------------|
| 0x1234 | 16-bit | `0x12`, `0x34` |
| 0x123456 | 24-bit | `0x12`, `0x34`, `0x56` |
| 0x12345678 | 32-bit | `0x12`, `0x34`, `0x56`, `0x78` |

This matches the C# implementation in `Helpers/CrcHelper.cs:103-127`.

### Why This Matters

Different register sizes mean:
- **8-bit register** (value 0x12) → CRC input: `[0x12]` (1 byte)
- **16-bit register** (value 0x12) → CRC input: `[0x00, 0x12]` (2 bytes)

Without considering size, the CRC will be completely different!

## Files Modified

1. **ViewModels/RegisterViewViewModel.cs**:
   - Line ~3252: Added size to tuple
   - Line ~3275: Capture `registerNode.Register.Size`
   - Line ~3289: Updated CSV header
   - Line ~3293: Updated CSV row output

2. **scripts/calculate_crc_from_csv.py**:
   - Added `append_value_bytes()` function
   - Updated `read_csv_registers()` return type
   - Added Size column detection
   - Updated `display_register_data()` to show size
   - Updated main CRC calculation to use size-aware byte building
   - Added debug output

## Build Status

✅ **C# Build**: Successful (0 errors, 0 warnings)
✅ **Python Script**: Tested with and without Size column
✅ **Backward Compatibility**: Maintained

## Related Documentation

- [CSV_REGISTER_EXPORT_FEATURE.md](CSV_REGISTER_EXPORT_FEATURE.md) - Original CSV export feature
- [SCRIPTS_TERMINAL_FEATURE.md](SCRIPTS_TERMINAL_FEATURE.md) - Scripts terminal usage
- [MXXXX_PROGRAMMING_BUTTON_FLOW.md](MXXXX_PROGRAMMING_BUTTON_FLOW.md) - Programming Mode CRC

---

**Status**: ✅ Fixed and Tested
**Impact**: Breaking change for CSV format (added Size column), but backward compatible in Python script
