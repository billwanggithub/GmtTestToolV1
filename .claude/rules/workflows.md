# Common Workflows

## Add New Chip Family ViewModel (OPT-2 Pattern)

All new chip family ViewModels must inherit `ChipFamilyViewModelBase`:

```csharp
public partial class NewFamilyViewModel : ChipFamilyViewModelBase
{
    public override string FamilyName => "NXXXX";

    public NewFamilyViewModel(
        IServiceProvider serviceProvider,
        ChipDefinitionLoader chipDefinitionLoader,
        RegisterViewViewModel registerViewViewModel,
        IOperationModeService operationModeService,
        IChipStateService chipStateService,
        ILogger logger)
        : base(serviceProvider, chipDefinitionLoader, registerViewViewModel,
               operationModeService, chipStateService, logger) { }

    // Override hooks: OnAfterChipsLoadedAsync(), OnSelectedChipChangedCoreAsync()
}
```

Then register as Transient in `ServiceCollectionExtensions`, add routing in `MainViewModel.RouteToChipFamilyAsync()`.

Reference: `docs/OPT2_README.md`

## Add New Hardware Protocol

1. Create service class implementing `IHardwareInterface`
2. Inject `ITransportLayer` for communication
3. Use `ExecuteGuardedAsync` pattern for connection check + locking
4. Register in `ServiceCollectionExtensions.AddApplicationServices()`
5. Update UI to allow protocol selection

## Add New Window

1. Create XAML + code-behind in `Views/`
2. Create corresponding ViewModel in `ViewModels/`
3. Register in `ServiceCollectionExtensions` (choose Singleton/Transient)
4. Inject ViewModel via constructor, set `DataContext`
5. **Do not** set `Owner` property
6. If needed, add cleanup in `MainViewModel.CloseAllChildWindows()`

## Tagged Fields Monitoring

```csharp
var taggedVM = new TaggedFieldsViewModel(logger);
taggedVM.LoadFields(registerTree, new[] { "MotorControl", "Status" });
taggedVM.RegisterAction("MotorControl", field => {
    _logger.Information($"{field.Name} = {field.NumericValue}");
});
```

Reference: `Helpers/RegisterLookupHelper.cs`, `ViewModels/TaggedFieldsViewModel.cs`

## Chip Definition Files (Embedded Resources)

1. Place JSON in `chips/` folder
2. `.csproj` already has `<EmbeddedResource Include="chips\*.json" />`
3. Dev testing: place in `bin/Debug/net9.0-windows/chips/` (overrides embedded)
4. Production: users place custom JSON in `chips/` next to executable

### Chip JSON Schema

```json
{
  "devices": [{
    "name": "M8322 Series",
    "chips": [{
      "name": "M8322CA",
      "hardwareVersion": "1.0",
      "addressSize": 8,
      "valueSize": 8,
      "peripherals": [{
        "name": "Control Registers",
        "baseAddress": 0,
        "tag": "",
        "registers": [{
          "name": "CTRL_REG",
          "addressOffset": 0,
          "defaultValue": 0,
          "access": "RW",
          "fields": [
            {"name": "ENABLE", "bitOffset": 0, "bitWidth": 1},
            {"name": "MODE", "bitOffset": 1, "bitWidth": 2,
             "options": [{"value": 0, "label": "Mode 0"}]}
          ]
        }]
      }]
    }]
  }]
}
```

**Key fields**: `addressSize/valueSize` (display width), `baseAddress` (peripheral base), `access` (RW/RO/WO), `tag: "backdoor"` (Engineering Mode only)

Full guide: [CHIP_DEFINITION_GUIDE.md](../../docs/CHIP_DEFINITION_GUIDE.md)

## GXXXX Menu Control

GXXXX shows most menus only in Engineering Mode (I2C Test, GPIO Test available in all modes). Use `MainViewModel`'s `ShowXxx` properties, XAML binds to these instead of `IsBackDoorOrEngineeringMode`.

Reference: `docs/spec_walkthrough/GXXXX_DEVELOPER_GUIDE.md`

## G8202P AutoWrite

⚠️ **Only update `Register.Value`, never call `WriteRegisterCommand` manually** (causes duplicate writes)

```csharp
// ✅ Only update value, let AutoWrite handle hardware write
_vpos1Lsb.Register.Value = newValue;  // Triggers ValueChangedByUser → AutoWrite
_vpos1Lsb.CheckValueChange();         // Update UI change marker
```

## OPT-6 Config Service Usage

Unified config architecture (`appsettings.json`). Service hierarchy: `IConfigService<T>` → `BaseConfigService<T>` → concrete services.

```csharp
public MyViewModel(I2cConfigService i2cConfigService)
{
    _i2cConfigService = i2cConfigService;
    _i2cConfigService.ConfigChanged += OnConfigChanged;
}
// Update with sender param + _isUpdatingFromService flag to avoid circular notifications
await _i2cConfigService.UpdateClockAsync(400000, sender: this);
```

Full docs: [OPT6_CONFIGURATION_ARCHITECTURE.md](../../docs/OPT6_CONFIGURATION_ARCHITECTURE.md)
