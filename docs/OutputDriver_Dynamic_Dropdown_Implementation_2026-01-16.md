# Output Driver Dynamic Dropdown Implementation Summary

**Date**: 2026-01-16  
**Objective**: Implement bidirectional WPF ↔ HTML synchronization for Output Driver fields and eliminate hardcoded dropdown options.

---

## Problem Statement

1. **Hardcoded HTML Options**: All Output Driver dropdowns had manually coded `<option>` tags, causing maintenance issues when chip definitions changed.
2. **One-Way Sync**: Only HTML → WPF synchronization worked. WPF → HTML failed because `RegisterItemViewModel` field changes weren't detected.
3. **Composite Property Mismatch**: `PwmFrequency` and `FloatingPhase` used integer indices in WPF but text values in HTML.

---

## Solution Overview

### 1. Backend (M8322caViewModel.cs)

#### A. Broadcast Field Values
Added Output Driver field values to broadcast dictionary (Line 643-651):
```csharp
// Output Driver field values
["Field0205"] = Field0205?.Field?.NumericValue,  // Floating option [1]
["Field0D06"] = Field0D06?.Field?.NumericValue,  // 驅動模式
["Field0405"] = Field0405?.Field?.NumericValue,  // 轉向設置
["Field0403"] = Field0403?.Field?.NumericValue,  // 續流模式
["Field0207"] = Field0207?.Field?.NumericValue,  // Option Off
["Field0201"] = Field0201?.Field?.NumericValue,  // 運轉開窗模式
```

#### B. Broadcast Field Metadata (ItemLists)
Added dropdown options to broadcast (Line 668-690):
```csharp
["Field0205List"] = field0205List,
["Field0D06List"] = field0D06List,
// ... etc
["FloatingPhaseList"] = floatingPhaseList,
```

#### C. Field Watchers
Created `SetupOutputDriverFieldWatchers()` method (Line 893-918):
- Subscribes to `Field.PropertyChanged` events for all Output Driver fields
- Triggers `ThrottleBroadcastFullStateToWeb()` when `NumericValue` changes
- Called in `DoBinding()` after field assignment

#### D. Dynamic List Broadcast Triggers
Added `ThrottleBroadcastFullStateToWeb()` to `finally` blocks of:
- `UpdateAlignSpeedList()` (Line 1015)
- `UpdateOutputDutyChangeTimeList()` (Line 1039)
- `UpdateIpdSpeedList()` (Line 1067)
- `UpdateSpeedCurveLists()` (Line 1337)
- `UpdateFgRatioList()` (Line 1373)

#### E. Composite Property Handlers
Modified existing `partial void` methods:
- `OnPwmFrequencyChanged()` → Added broadcast call (Line 1466)
- `OnFloatingPhaseChanged()` → Added broadcast call (Line 1491)

#### F. Bug Fix: XP2 Restoration
Fixed missing XP2 restoration logic in COO/CCO/COP modes (Line 1343):
```csharp
// XP2 formula restore for COO/CCO/COP (Base 53.08, Step 3.128)
if (Field0600?.Field != null) {
    Field0600.Field.ItemList = Enumerable.Range(0, 16)
        .Select(i => (object?)FormattableString.Invariant($"{i * 3.128 + 53.08:F3}")).ToList();
    Field0600.Field.Refresh();
}
```

---

### 2. Frontend (m8322ca_interface_new.js)

#### A. Reverse Field Mapping
Created efficient WPF → HTML lookup (Line 94-101):
```javascript
const reverseFieldMappings = {};
for (const [htmlId, wpfField] of Object.entries(fieldMappings)) {
    if (!reverseFieldMappings[wpfField]) {
        reverseFieldMappings[wpfField] = [];
    }
    reverseFieldMappings[wpfField].push(htmlId);
}
```

#### B. Dynamic Dropdown Population
Added Output Driver dropdown population (Line 498-507):
```javascript
if (fields.Field0205List) populateDropdown('floating-degree', fields.Field0205List);
if (fields.FloatingPhaseList) populateDropdown('floating-phase', fields.FloatingPhaseList);
// ... etc
```

#### C. Field Update Logic
Replaced field update loop with optimized logic (Line 509-549):
- Uses reverse mapping for O(1) lookup
- Special handling for composite properties (`PwmFrequency`, `FloatingPhase`) using `selectedIndex`
- Normal fields use `value` matching
- `isSyncing` protection prevents feedback loops

#### D. Code Cleanup
Removed obsolete `updateFieldValue()` function (replaced with inline logic).

---

### 3. HTML (m8322ca_interface_new.html)

Removed all hardcoded `<option>` tags from 7 Output Driver dropdowns:
- `floating-degree` (Line 518)
- `floating-phase` (Line 524)
- `modulation-bit` (Line 538)
- `direction-bit` (Line 550)
- `complementary-bit` (Line 583)
- `option-off-bit` (Line 597)
- `six-floating-bit` (Line 607)

---

## Key Technical Decisions

### 1. Field Watchers vs Property Observers
**Choice**: Subscribe to `Field.PropertyChanged` events in `DoBinding()`  
**Rationale**: `RegisterItemViewModel` fields are objects; their internal `NumericValue` changes don't trigger ViewModel property changes.

### 2. Reverse Mapping
**Choice**: Pre-compute `reverseFieldMappings` during initialization  
**Rationale**: Eliminates O(n) `filter()` calls on every update; improves performance.

### 3. Composite Property Handling
**Choice**: Use `selectedIndex` for `PwmFrequency` and `FloatingPhase`  
**Rationale**: WPF uses integer indices (0-3), but HTML dropdowns have text options. Direct value matching fails.

### 4. Broadcast Throttling
**Choice**: 200ms debounce timer with `finally` block placement  
**Rationale**: Combines rapid changes, reduces SignalR traffic, ensures broadcasts even on errors.

---

## Testing Results

✅ **Dynamic Dropdown Population**: All dropdowns correctly populated from WPF metadata  
✅ **Bidirectional Sync**: WPF ↔ HTML synchronization working for all Output Driver fields  
✅ **Runtime List Changes**: Dropdown options update when Config Mode changes (COO↔OOO)  
✅ **Composite Properties**: PwmFrequency (驅動頻率) synchronizes correctly  
✅ **XP2 Bug Fixed**: Correct values when switching from OOO to COO/CCO/COP  

---

## Related Documentation

- `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` - Updated with Rule #5 (Field Watchers) and Rule #6 (Composite Properties)
- `docs/M8322CA_SPEED_CURVE_GUIDE.md` - Section 5: Dynamic Binding & Runtime Behavior (includes WPF-HTML synchronization)
- Walkthrough: `C:\Users\billw\.gemini\antigravity\brain\d1602158-f5c0-40ba-9dd5-f1f80ea5caef\walkthrough.md`
- Audit Report: `C:\Users\billw\.gemini\antigravity\brain\d1602158-f5c0-40ba-9dd5-f1f80ea5caef\code_audit_report.md`

---

## Future Recommendations

1. **Expand to Other Chips**: Apply same patterns to other chip interfaces
2. **Unit Testing**: Add tests for `SetupOutputDriverFieldWatchers()` and broadcast logic
3. **PWM Frequency Metadata**: Currently uses hardcoded options list; could be derived from field definitions
4. **Performance Monitoring**: Track SignalR message size and frequency in production
