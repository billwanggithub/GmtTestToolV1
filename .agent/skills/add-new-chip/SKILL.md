---
name: add-new-chip
description: Automates the creation of a new chip implementation, including ViewModel, View, JSON definition, and HTML interface.
---

# Add New Chip Skill

This skill guides you through adding a new chip support to the GmtTestTool. It ensures all necessary files are created with the correct boilerplate and best practices.

## Prerequisites
- **Chip Name**: The model name of the chip (e.g., `M8322CA`).
- **Family**: The family the chip belongs to (e.g., `MXXXX`).
- **Technical Standards**: Read `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` before starting.

## Generated Files
1.  **JSON Definition**: `chips/<ChipName>.json` (if new family) or update `chips/MXXXX.json`.
2.  **ViewModel**: `ViewModels/<ChipName>ViewModel.cs`
3.  **View**: `Views/Chips/<ChipName>UserControl.xaml` (using UserControl for dynamic navigation)
4.  **HTML Interface**: `wwwroot/<chipname>_interface.html`
5.  **JS Logic**: `wwwroot/<chipname>_interface.js` (usually a copy of the generic logic)

## Implementation Steps

### 1. Chip Definition
- Check if the chip exists in `chips/MXXXX.json`. If not, add it.
- Ensure the `Tag` property matches the chip name exactly (e.g., `"Tag": "M8322CA"`).

### 2. ViewModel Boilerplate
Create `ViewModels/<ChipName>ViewModel.cs` inheriting from `Base.SpecificChipViewModelBase`.

**Key Patterns:**
- **Observable Properties**: Use `[ObservableProperty]` for all UI-bound fields.
- **Data-Driven Sync (Rule #7)**: Use `RegisterSync` to bind WPF properties to the Web View.
  ```csharp
  // In Constructor or Init
  RegisterSync(nameof(MyProperty), () => MyProperty, v => MyProperty = (int)v);
  ```
- **Field Watchers (Rule #5)**: For properties linked to `RegisterItemViewModel`, subscribe to `PropertyChanged` to trigger web updates.
- **Immediate Mode Switch (Rule #4)**: Trigger `BroadcastFullStateToWeb()` immediately when a configuration mode changes.

### 3. HTML/JS Interface (Convention over Configuration)
- **Direct ID Matching (Rule #2)**: HTML element `id` MUST match WPF Property Name exactly (PascalCase).
- **Generic JS**: Use the data-driven approach. The JS should iterate over keys received from WPF and update the UI dynamically.
- **isSyncing Lock (Rule #1)**: Always implement the sync lock in JS to prevent ping-pong loops.

### 4. UI Layer
- Create a corresponding `UserControl` in `Views/` or `Views/Chips/`.
- Use `WebView2` for the HTML interface.
- Add standard buttons (Read All, Reset, etc.) using `RelayCommand`.

### 5. Dependency Injection (DI)
Registration in `ServiceCollectionExtensions.cs`:
```csharp
services.AddTransient<<ChipName>ViewModel>();
```

Registration in `MxxxxViewModel.cs` (Navigation):
```csharp
CurrentChip = value.Name.ToUpper() switch
{
    "<CHIPNAME>" => _serviceProvider.GetRequiredService<<ChipName>ViewModel>(),
    // ...
};
```

## Checklist
- [ ] Direct ID Matching verified (HTML ID == WPF Property Name).
- [ ] `RegisterSync` used for all relevant fields.
- [ ] Field Watchers set up for hardware-bound registers.
- [ ] No hardcoded options in HTML (all populated dynamically via `...List` properties).
- [ ] `isSyncing` logic present in JS.
- [ ] Build success with 0 warnings (especially CS8618).
