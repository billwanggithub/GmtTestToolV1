---
name: debug-sync
description: Audits a specific chip implementation for common WPF <=> HTML synchronization bugs.
---

# Debug Synchronization Skill

Use this skill when you are experiencing sync issues (loops, lag, missing data) for a specific chip.

## Audit Checklist

### 1. JavaScript: The Infinite Loop Check
**File**: `wwwroot/<chip>_interface.js`
- [ ] Does `isSyncing` variable exist? (should be `false` initially)
- [ ] Does `updateFieldValue` set `isSyncing = true` before DOM updates?
- [ ] Does `updateFieldValue` use `finally { isSyncing = false }`?
- [ ] Does `onUserInputChange` check `if (isSyncing) return`?

### 2. JavaScript: The Mapping Check
**File**: `wwwroot/<chip>_interface.js`
- [ ] implementation of `updateFieldValue` should NOT use `.find()`.
- [ ] It MUST filter for ALL keys: `Object.keys(fieldMappings).filter(...)`
- [ ] It MUST loop through all found IDs: `htmlIds.forEach(...)`

### 3. WPF: The Content Comparison Check
**File**: `ViewModels/<Chip>ViewModel.cs`
- [ ] Check `BroadcastFullStateToWeb`.
- [ ] Does it use `AreDictionariesEqual`? (Manual deep checks are OK too).
- [ ] Is it incorrectly using reference comparison (`oldState == newState`)? -> **Build Error: Causes excessive traffic**.

### 4. WPF: The Throttling Check
**File**: `ViewModels/<Chip>ViewModel.cs`
- [ ] Standard fields should use `ThrottleBroadcastFullStateToWeb` (Debounced).
- [ ] **Critical Mode Switches** (e.g., Config Mode) MUST use `BroadcastFullStateToWeb` (Immediate).

## Verification Command
If you suspect issues, ask the agent:
> "Run debug-sync on M8322CA"

The agent will then read the relevant `.js` and `.cs` files and verify points 1-4.
