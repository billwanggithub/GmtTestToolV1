---
name: add-new-chip
description: Automates the creation of a new chip implementation, including ViewModel, View, JSON definition, and HTML interface.
---

# Add New Chip Skill

This skill guides you through adding a new chip support to the GmtTestTool. It ensures all necessary files are created with the correct boilerplate and best practices.

## Prerequisites
- **Chip Name**: The model name of the chip (e.g., `M1234`).
- **Family**: The family the chip belongs to (optional, defaults to `Generic`).

## Generated Files
This skill will help you generate:
1.  **JSON Definition**: `chips/<ChipName>.json`
2.  **ViewModel**: `ViewModels/<ChipName>ViewModel.cs`
3.  **View**: `Views/<ChipName>View.xaml`
4.  **HTML Interface**: `wwwroot/<chipname>_interface.html`
5.  **JS Logic**: `wwwroot/<chipname>_interface.js`

## Steps

### 1. Create Chip JSON Definition
If the chip is already exist, you can skip this step.
Create `chips/<ChipName>.json` with the basic structure:
```json
{
  "Devices": [
    {
      "Name": "<ChipName>",
      "Type": "MCU",
      "Peripherals": [
        {
          "Name": "General",
          "Address": "0x00",
          "Registers": []
        }
      ]
    }
  ]
}
```

### 2. Create ViewModel
Create `ViewModels/<ChipName>ViewModel.cs`.
- Must inherit from `ObservableObject` and implement `ISpecificChipViewModel` (if applicable) or follow the `M8322caViewModel` pattern.
- **Critical**: Inject `ISpeedCurveWebService` if web features are needed.
- **Critical**: Implement `BroadcastFullStateToWeb` and `OnWebFieldUpdateReceived`.

### 3. Create View
Create `Views/<ChipName>View.xaml`.
- Use `DockPanel` as the root.
- Add the `WebView2` control (if using embedded browser) or a button to launch external browser.

### 4. Create HTML/JS Interface
- read docs\WPF_HTML_SYNC_DESIGN_GUIDE.md first.
- **HTML**: Copy the structure from `M8322CA_SYNC_TEST.md` (or existing html) but strip chip-specific fields.
- **JS**: Copy `m8322ca_interface_new.js` but:
    - Clear `fieldMappings`.
    - Keep the `isSyncing` logic (Golden Rule #1).
    - Keep `updateFieldValue` with one-to-many support (Golden Rule #2).

### 5. Register in DI
- You MUST verify and edit `ServiceCollectionExtensions.cs` to register the new ViewModel:
  ```csharp
  services.AddTransient<<ChipName>ViewModel>();
  services.AddTransient<<ChipName>View>();
  ```

## Usage
Run this skill when you are ready to start a new chip. The agent will prompt you for the chip name and then generate the files for you.
