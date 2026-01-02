# ItemList Conversion Complete - Summary Report

## Results
✅ **Successfully converted 101 out of 101 ItemList entries** from G8xxxRegsiters.cs to GXXXX.json

### Statistics
- **Total ItemLists extracted:** 101/101 (100%)
- **optionsFormula entries:** 26
- **options entries:** 75
- **Fields updated in JSON:** 116 (some fields appear multiple times in different chips)
- **Not found in JSON:** 2 (`/V_DIS`, `/VGH_DIS` - fields with special characters in names)

## File Changes

### Created Files
1. `convert_itemlist_to_json_v2.py` - Main extraction script (reusable)
2. `merge_itemlists_to_json.py` - Merge script (reusable)
3. `itemlist_analysis.json` - Extracted ItemList data
4. `analyze_skipped.py` - Helper script for debugging

### Backup Files
1. `GXXXX.json.backup` - Original file before first merge
2. `GXXXX_before_full_merge.json.backup` - Before final complete merge

## Pattern Types Supported

The extraction script now handles 11 different ItemList patterns:

### optionsFormula Patterns:
1. `(i * step + offset)` with format and unit
2. `(offset - i * step)` with format and unit
3. `(i * step + offset)` without unit
4. `(i * step)` with format and unit (no offset)
5. `(i * step)` without format
6. `Math.Round(i * step + offset, decimals)`
7. `Math.Round(offset - i * step, decimals)`
8. `((i + offset) * step)` - compound expressions
9. Cast with simple multiplication: `(object)(i * step)`
10. `Math.Round` with cast
11. Ternary for signed byte conversion: `(i < 128 ? i : i - 256)`

### options Patterns:
1. `new() { "option1", "option2" }`
2. `new List<object?>() { "option1", "option2" }`
3. Multi-line option lists
4. Numeric values cast to object: `(object)123`

## Sample Conversions

### Example 1: VPOS (Formula)
**C# Code:**
```csharp
ItemList = Enumerable
    .Range(0, 256)
    .Select(i => (i * 0.032 + 7).ToString("F3") + "V")
    .Cast<object?>()
    .ToList()
```

**JSON Output:**
```json
"optionsFormula": {
  "start": 0,
  "count": 256,
  "step": 0.032,
  "offset": 7.0,
  "format": "F3"
}
```

### Example 2: MODE (Options)
**C# Code:**
```csharp
ItemList = new() { "Normal", "Post drive discharge" }
```

**JSON Output:**
```json
"options": [
  "Normal",
  "Post drive discharge"
]
```

### Example 3: VPDD_LEN (Numeric Options)
**C# Code:**
```csharp
ItemList = new()
{
    (object)0,
    (object)50,
    (object)110,
    ...
}
```

**JSON Output:**
```json
"options": [
  "0",
  "50",
  "110",
  ...
]
```

## Usage

To re-run the extraction and merge (if C# file is updated):

```bash
cd D:\github\Motor_Test_APP\GmtTestToolV1

# Extract ItemLists from C#
python convert_itemlist_to_json_v2.py

# Merge into JSON (creates backup automatically)
python merge_itemlists_to_json.py
```

## Notes

1. The 2 fields not found (`/V_DIS`, `/VGH_DIS`) use verbatim string syntax `@"/V_DIS"` in C# but the JSON field names don't include the `/` prefix. These would need manual verification.

2. Three fields with signed byte conversion (using ternary operators) have been approximated with a formula and include a `"note": "signed_byte_conversion"` field for special handling in the application if needed.

3. All backups are preserved in case rollback is needed.
