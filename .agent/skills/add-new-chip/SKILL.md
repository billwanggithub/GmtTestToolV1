---
name: add-new-chip
description: Automates the creation of a new chip implementation, including ViewModel, View, JSON definition, and optional HTML interface.
---

# Add New Chip Skill

> 📄 **See also**: [ADD_NEW_CHIP_INSTRUCTION.md](file:///d:/github/Motor_Test_APP/GmtTestToolWrokspace/GmtTestToolV1/docs/ADD_NEW_CHIP_INSTRUCTION.md) - Quick reference template for users.

This skill guides you through adding new chip support to the GmtTestTool. It provides two modes: **Register-Only** (simplified) and **Full Custom** (with HTML interface).

## Prerequisites
- **Chip Name**: The model name of the chip (e.g., `M8051AA`, `M8314AA`).
- **Family**: The family the chip belongs to (e.g., `MXXXX`).
- **JSON Definition**: The chip must be defined in a JSON file (e.g., `chips/MXXXX.json`).

---

## Mode 1: Register-Only Chip (Simplified)

Use this mode when you only need the standard register view without a custom HTML interface.

### Step 1: Verify JSON Definition
1. Check if the chip exists in the family JSON file (e.g., `chips/MXXXX.json`).
2. If not, add the chip definition under the appropriate `device` in the JSON file.
3. Ensure the `Tag` property matches the chip name exactly (e.g., `"Tag": "M8314AA"`).

### Step 2: Create ViewModel

Create `ViewModels/<ChipName>ViewModel.cs`:

```csharp
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using System;

namespace GmtTestTool.ViewModels;

/// <summary>
/// ViewModel for <ChipName> chip.
/// Uses the generic register view - no custom HTML interface required.
/// </summary>
public partial class <ChipName>ViewModel : <FamilyBase>ViewModelBase, IDisposable
{
    public override string ChipName => "<CHIPNAME>";  // e.g., "M8314AA"
    private readonly ILogger _logger;

    public <ChipName>ViewModel(ILogger logger)
    {
        _logger = logger;
        _logger.Information("[<CHIPNAME>] ViewModel initialized.");
    }

    public void Dispose() => _logger.Information("[<CHIPNAME>] Disposing...");
}
```

**Base Class Selection:**
- If the chip family already has a base class (e.g., `M8314ViewModelBase`), inherit from it.
- Otherwise, create a new family base class or inherit directly from `SpecificChipViewModelBase`.

### Step 3: Create Family Base Class (if new family)

If this is a **new chip family**, create `ViewModels/Base/<FamilyName>ViewModelBase.cs`:

```csharp
using System.Collections.Generic;

namespace GmtTestTool.ViewModels.Base
{
    /// <summary>
    /// Base class for the <FamilyName> chip family.
    /// </summary>
    public abstract partial class <FamilyName>ViewModelBase : SpecificChipViewModelBase
    {
        // Add family-specific attributes here if needed
        
        public override IDictionary<string, object?> GetExtendedAttributes()
        {
            return base.GetExtendedAttributes();
        }

        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
            base.ApplyExtendedAttributes(attributes);
        }
    }
}
```

### Step 4: Register in DI Container

Add to `Services/Infrastructure/ServiceCollectionExtensions.cs`:

```csharp
services.AddTransient<<ChipName>ViewModel>(); // <ChipName> 專用 ViewModel
```

### Step 5: Register in Family Navigation

Update the `ResolveSpecificViewModel` method in the family ViewModel (e.g., `ViewModels/Families/MxxxxViewModel.cs`):

```csharp
private ISpecificChipViewModel ResolveSpecificViewModel(string chipName)
{
    return chipName.ToUpper() switch
    {
        "<CHIPNAME>" => _serviceProvider.GetRequiredService<<ChipName>ViewModel>(),
        // ... other chips
        _ => new Chips.GenericSpecificChipViewModel(chipName, _registerViewViewModel)
    };
}
```

### Step 6: Verify the View

Since this is a **register-only** chip, the system will automatically use `GenericSpecificChipView` which hosts the standard `RegisterViewUserControl`. No additional View file is needed.

The `DataTemplate` matching is handled automatically in `MxxxxView.xaml` via:
```xml
<DataTemplate DataType="{x:Type vm:<ChipName>ViewModel}">
    <chips:GenericSpecificChipView />
</DataTemplate>
```

If no explicit DataTemplate is found, the ContentControl falls back to the generic view.

---

## Mode 2: Full Custom Chip (with HTML Interface)

Use this mode when you need a custom HTML interface with WPF-HTML synchronization.

Follow all steps from Mode 1, plus:

### Additional Step A: Create Custom UserControl

Create `Views/Chips/<ChipName>UserControl.xaml`:

```xml
<UserControl x:Class="GmtTestTool.Views.Chips.<ChipName>UserControl"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:local="clr-namespace:GmtTestTool">
    <DockPanel Background="#F8F8F8">
        <Border DockPanel.Dock="Top" Background="#E9E9E9" Padding="10,5">
            <StackPanel Orientation="Horizontal">
                <TextBlock Text="Chip:" FontWeight="Bold" VerticalAlignment="Center"/>
                <TextBlock Text="{Binding ChipName}" FontSize="16" FontWeight="SemiBold"/>
            </StackPanel>
        </Border>
        
        <!-- Host the standard Register View -->
        <local:RegisterViewUserControl DataContext="{Binding RegisterView}" />
    </DockPanel>
</UserControl>
```

### Additional Step B: Add DataTemplate

Add explicit DataTemplate in `Views/Families/MxxxxView.xaml`:

```xml
<DataTemplate DataType="{x:Type vm:<ChipName>ViewModel}">
    <chips:<ChipName>UserControl />
</DataTemplate>
```

### Additional Step C: Create HTML/JS Interface (Optional)

Only create HTML/JS files if the chip requires web-based UI synchronization.
Refer to `docs/WPF_HTML_SYNC_DESIGN_GUIDE.md` for patterns.

---

## Quick Reference Commands

To add a new chip, tell the AI:

```
Add a new chip M8051AA to the MXXXX family (register-only, no HTML needed).
The chip is already defined in MXXXX.json.
```

Or for a new family:

```
Add a new chip G1234AB from GXXXX.json.
This is a new family (GXXXX), so create the family infrastructure if needed.
Only register view is required, no HTML.
```

---

## Checklist

### Register-Only Chip
- [ ] Chip definition exists in family JSON file (e.g., `MXXXX.json`)
- [ ] ViewModel created inheriting from appropriate base class
- [ ] ViewModel registered in `ServiceCollectionExtensions.cs`
- [ ] ViewModel added to `ResolveSpecificViewModel` switch
- [ ] Build success with 0 errors

### New Family Required
- [ ] Family JSON file exists in `chips/` folder
- [ ] Family base ViewModel created (e.g., `GxxxxViewModelBase.cs`)
- [ ] Family ViewModel created (e.g., `GxxxxViewModel.cs`)
- [ ] Family View created (e.g., `GxxxxView.xaml`)
- [ ] Navigation logic added in `MainViewModel.cs`
