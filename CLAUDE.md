# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.
Detailed reference material is in `.claude/rules/` (loaded contextually).

---

## Critical Rules

1. ViewModel 必須是 `partial class` + 使用 `[ObservableProperty]`/`[RelayCommand]`
2. 所有服務透過建構子注入（禁止 `new` 實例化）
3. TextBox 綁定必須使用 `UpdateSourceTrigger=LostFocus` + `helpers:TextBoxBehavior.UpdateSourceOnEnterOrTab="True"`
4. HID 讀取必須使用事件驅動（禁止輪詢迴圈）
5. MXXXX 晶片在 User Mode 必須使用 `ShouldHideRegisterDetails()`
6. 啟動階段禁止使用 Logger（使用 `Debug.WriteLine`）
7. 子視窗不設定 `Owner` 屬性
8. `SemaphoreSlim` 不是可重入鎖（使用 "Core" 模式分離帶鎖和不帶鎖的實現）
9. 使用 `CustomMessageBox` 取代 `System.Windows.MessageBox`
10. 程式碼註解和 XML 文件使用**繁體中文**；Commit messages 使用 **English**

---

## Emergency Quick-Fix

- **死鎖**：檢查 `Task.WaitAll()` + Logger 組合 → 改用 `await Task.WhenAll()` 或 `Debug.WriteLine`
- **NullReferenceException**：檢查多執行緒共享欄位 → 使用 Snapshot Pattern（局部變數快照）
- **日誌爆炸**：檢查多晶片模式快取共享 → 獨立模式禁用快取（`_disableGlobalSync = true`）
- **UI 卡頓**：檢查 ScottPlot 是否使用 `Dispatcher.BeginInvoke(..., DispatcherPriority.Background)`
- **重複鎖定**：檢查鎖內部是否調用其他獲取同一鎖的方法 → 建立不帶鎖的 `XxxCore()` 方法

Full troubleshooting table: `.claude/rules/troubleshooting.md`

---

## Key File Locations

- **依賴注入設定**：`Services/Infrastructure/ServiceCollectionExtensions.cs`
- **硬體服務**：`Services/Hardware/I2cOverHidService.cs`, `UartOverHidService.cs`, `CaptureService.cs`
- **主 ViewModel**：`ViewModels/MainViewModel.cs`
- **暫存器邏輯**：`ViewModels/RegisterViewViewModel.cs`
- **暫存器輔助服務**：
  - `Helpers/RegisterTreeFilter.cs` - 樹狀過濾
  - `Helpers/I2cAddressResolver.cs` - I2C 位址解析
  - `Helpers/RegisterViewHelper.cs` - CRC 和工具方法
  - `Services/JsonExportService.cs` - JSON 匯出
  - `Services/RegisterBatchOperationService.cs` - 批次操作
- **配置管理**：`Services/Infrastructure/ConfigurationManager.cs`
- **日誌服務**：`Services/Logger.cs`
- **USB 管理**：`Services/Infrastructure/UsbDeviceManager.cs`

### Debug Entry Points

- **晶片載入**：`RegisterViewViewModel.LoadChipDefinition()` (line ~1690)
- **暫存器讀取**：`RegisterViewViewModel.ReadSingleRegister()` (line ~3060)
- **暫存器寫入**：`RegisterViewViewModel.WriteSingleRegister()` (line ~3106)
- **USB 連線**：`UsbDeviceManager.ConnectAsync()` (line ~180)
- **I2C 通訊**：`I2cOverHidService.ReadRegisterAsync()` (line ~310)

---

## Build & Test

```bash
dotnet restore
dotnet build
dotnet build --configuration Debug-MXXXX   # chip-family specific
dotnet build --configuration Debug-GXXXX
dotnet run
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
dotnet build /warnaserror
```

**Chip family switching**: MSBuild `ChipFamily` property copies `appsettings_mxxxx.json` or `appsettings_gxxxx.json` → `appsettings.json`.

```bash
dotnet test
dotnet test --filter "FullyQualifiedName~GmtTestTool.Tests.TestClassName"
dotnet test --filter "FullyQualifiedName~GmtTestTool.Tests.TestClassName.TestMethodName"
dotnet test --collect:"XPlat Code Coverage"
```

**Test naming**: `{Method}_{Scenario}_{ExpectedBehavior}`

**Operation mode shortcuts**: BackDoorMode `Ctrl+Shift+Alt+F11`, EngineeringMode `Ctrl+Shift+Alt+F1` (global, all windows)

---

## Terminology

| Abbreviation | Definition |
|------|------|
| **PGM** | Programming Mode |
| **M8322BX** | M8322BA, M8322BB, M8322BC, ... |
| **M8322CX** | M8322CA, ... |
| **M8322XX** | M8322BX, M8322CX, ... |
| **M8314XX** | M8314AA, ... |
| **M83XX** | M8314XX, M8322XX, ... |

## Naming Conventions

- **Namespace**: `GmtTestTool.{Area}.{SubArea}`
- **Class/Method/Property**: `PascalCase`
- **Private field**: `_camelCase`
- **Parameter**: `camelCase`
- **File naming**: `{Feature}ViewModel.cs`, `{Feature}Window.xaml`, `{Feature}Service.cs`, `I{Feature}Service.cs`

---

## Architecture Summary

> Details: `.claude/rules/architecture.md`

- **MVVM**: CommunityToolkit.Mvvm Source Generators — `partial class`, `[ObservableProperty]`, `[RelayCommand]`
- **DI Lifetimes**: Singleton (Logger, MainViewModel, config services, cache services) / Transient (windows, RegisterViewViewModel, chip VMs)
- **Hardware**: Guarded Execution pattern → event-driven HID (no polling) → UART A0-A9 commands for MXXXX
- **ViewModel hierarchy**: `MainViewModel` → `IChipFamilyViewModel` (inherits `ChipFamilyViewModelBase`) → `ISpecificChipViewModel`
- **Data flow**: chip JSON → `ChipModelCacheService` (Singleton) → `RegisterItemViewModel` (must `IDisposable` to prevent leaks)
- **Operation modes**: UserMode (default, hides `tag:"backdoor"`), BackDoorMode, EngineeringMode
- **HID vs CDC**: completely different USB classes, different drivers/APIs

---

## Coding Standards Summary

> Details: `.claude/rules/coding-standards.md`

- **XAML**: DockPanel for zones, avoid Grid >3 levels deep. TextBox must use `LostFocus` + `UpdateSourceOnEnterOrTab`. Prefer `StaticResource`
- **Error handling**: `ValidationException` → show to user (no log); `Exception` → log + generic message
- **Logger deadlock (OPT-4)**: Logger during startup + `Task.WaitAll()` = deadlock. Use `Debug.WriteLine` at startup
- **DI init order**: `RegistryCacheService.Initialize()` must run before any other service resolution
- **Threading**: Snapshot Pattern (TOCTOU), Core Pattern (`XxxCore()` for lock-free internals)
- **Windows**: no `Owner`, smart positioning, `CloseAllChildWindows()` on MainWindow.Closing
- **MXXXX privacy**: `ShouldHideRegisterDetails()` in UserMode for register read/write logs
- **Snapshots**: FileCrc vs ChipCrc, metadata fields, AES-128 only (`PadRight(16).Substring(0, 16)`)
- **Single-file**: `PreserveCompilationContext`, `JsonParser.cs` Regex fallback

---

## Workflows Summary

> Details: `.claude/rules/workflows.md`

- **New chip family**: inherit `ChipFamilyViewModelBase` (OPT-2), register Transient, add routing → `docs/OPT2_README.md`
- **New hardware protocol**: implement `IHardwareInterface`, use `ExecuteGuardedAsync`, register in DI
- **New window**: Views/ XAML + ViewModels/ VM, register in DI, no `Owner`, add to `CloseAllChildWindows()`
- **Tagged fields**: `TaggedFieldsViewModel.LoadFields()` + `RegisterAction()`
- **Chip JSON**: place in `chips/`, key fields: `addressSize`, `valueSize`, `baseAddress`, `access`, `tag` → `docs/CHIP_DEFINITION_GUIDE.md`
- **GXXXX menus**: Engineering Mode only (except I2C/GPIO Test) → `docs/spec_walkthrough/GXXXX_DEVELOPER_GUIDE.md`
- **G8202P AutoWrite**: only update `Register.Value`, never call `WriteRegisterCommand` manually
- **OPT-6 config**: `IConfigService<T>` → `BaseConfigService<T>`, `sender` + `_isUpdatingFromService` flag → `docs/OPT6_CONFIGURATION_ARCHITECTURE.md`

---

## Performance Summary

> Details: `.claude/rules/performance.md`

- **Speed curve**: pre-create controls + Visibility toggle (not DataTrigger dynamic creation)
- **Async rendering**: `DispatcherPriority.Background` for Refresh, guard flags `_isInitialized`/`_isDrawing`
- **ScottPlot 5**: 30 FPS throttle, Min-Max decimation, ConcurrentQueue, piece-wise linear curves
- **I2C sync**: `ConfigChanged` event + `sender` param + `_isUpdatingFromService` to prevent loops

---

## Key Reference Docs

| Topic | Document |
|-------|----------|
| Chip selection (OPT-2) | `docs/OPT2_README.md` |
| Config architecture (OPT-6) | `docs/OPT6_CONFIGURATION_ARCHITECTURE.md` |
| MXXXX API | `docs/MXXXX_API_REFERENCE.md` |
| UART communication | `docs/UART_OVER_HID_COMMAND_FLOW.md` |
| Troubleshooting | `docs/TROUBLESHOOTING_GUIDE.md` |
| Project status | `docs/PROJECT_STATUS.md` |
| Changelog | [CHANGELOG.md](CHANGELOG.md) |
