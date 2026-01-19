# Add New Chip Instruction

> **用法 (Usage)**: 請 AI 先閱讀此檔案，然後執行指令。
> 
> Example: "Read `docs/ADD_NEW_CHIP_INSTRUCTION.md` first, then add chip M8051AA to MXXXX family."

---

## Quick Command Template

```
Read docs/ADD_NEW_CHIP_INSTRUCTION.md, then add a new chip [CHIP_NAME] to the [FAMILY] family.
- JSON file: chips/[FAMILY].json (chip definition already exists)
- Register-only view, no HTML interface needed
```

**Replace:**
- `[CHIP_NAME]` → e.g., `M8051AA`, `M8314AB`
- `[FAMILY]` → e.g., `MXXXX`, `GXXXX`

---

## Required Files to Create/Modify

### 1. ViewModel File

**Path**: `ViewModels/[ChipName]ViewModel.cs`

**Template**:
```csharp
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

public partial class [ChipName]ViewModel : SpecificChipViewModelBase, IDisposable
{
    public override string ChipName => "[CHIPNAME]";
    private readonly ILogger _logger;

    public [ChipName]ViewModel(ILogger logger)
    {
        _logger = logger;
        _logger.Information("[{ChipName}] ViewModel initialized.", ChipName);
    }

    public void Dispose() => _logger.Information("[{ChipName}] Disposing...", ChipName);
}
```

**Naming Convention:**
- Class name: PascalCase, e.g., `M8051aaViewModel`
- ChipName property: UPPERCASE, e.g., `"M8051AA"`

---

### 2. DI Registration

**File**: `Services/Infrastructure/ServiceCollectionExtensions.cs`

**Add this line** (around line 133-138, near other chip ViewModels):
```csharp
services.AddTransient<[ChipName]ViewModel>(); // [CHIPNAME] ViewModel
```

---

### 3. Family Navigation

**File**: `ViewModels/Families/MxxxxViewModel.cs` (for MXXXX family)

**Modify `ResolveSpecificViewModel` method** (around line 275-287):
```csharp
private ISpecificChipViewModel ResolveSpecificViewModel(string chipName)
{
    return chipName.ToUpper() switch
    {
        "[CHIPNAME]" => _serviceProvider.GetRequiredService<[ChipName]ViewModel>(),
        // ... existing entries ...
        _ => new Chips.GenericSpecificChipViewModel(chipName, _registerViewViewModel)
    };
}
```

---

## For New Family (Optional)

If the chip belongs to a **new family** (e.g., `GXXXX.json`), additional files are needed:

### A. Family Base ViewModel
**Path**: `ViewModels/Base/[Family]ViewModelBase.cs`

### B. Family ViewModel  
**Path**: `ViewModels/Families/[Family]ViewModel.cs`

### C. Family View
**Path**: `Views/Families/[Family]View.xaml`

### D. MainViewModel Navigation
**File**: `ViewModels/MainViewModel.cs` - Add routing logic for new family.

---

## Verification Checklist

After AI completes the work, verify:

- [ ] `dotnet build` compiles without errors
- [ ] Chip appears in dropdown when app runs
- [ ] Selecting chip shows register view correctly

---

## Example Commands

**Basic (existing family):**
```
Read docs/ADD_NEW_CHIP_INSTRUCTION.md, then add chip M8314AB to MXXXX family.
The chip is defined in chips/MXXXX.json. Register-only, no HTML.
```

**New family:**
```
Read docs/ADD_NEW_CHIP_INSTRUCTION.md, then add chip G5678AA from GXXXX.json.
This is a new family. Create all required family infrastructure.
Register-only view.
```

**Multiple chips:**
```
Read docs/ADD_NEW_CHIP_INSTRUCTION.md, then add these chips to MXXXX family:
- M8051AA
- M8051AB
- M8051BA
All are register-only, defined in MXXXX.json.
```
