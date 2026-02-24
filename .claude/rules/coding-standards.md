# Coding Standards

## XAML Layout Rules

### Layout Principle

```xml
<!-- ✅ Use DockPanel for zone division -->
<DockPanel>
    <Menu DockPanel.Dock="Top"/>
    <StatusBar DockPanel.Dock="Bottom"/>
    <ContentControl DockPanel.Dock="Left" Width="200"/>
    <ContentControl/> <!-- Main content, auto-fill -->
</DockPanel>
<!-- ⚠️ Avoid Grid nesting beyond 3 levels -->
```

### TextBox Binding

```xml
<!-- ✅ Required: LostFocus + Enter/Tab behavior -->
<TextBox Text="{Binding Value, UpdateSourceTrigger=LostFocus}"
         helpers:TextBoxBehavior.UpdateSourceOnEnterOrTab="True"/>
```

`TextBoxBehavior.UpdateSourceOnEnterOrTab` forces `UpdateSource` on Enter/Tab (syncs registers/fields/CRC), keeps focus in place.

### XAML Resources

- Prefer `StaticResource` over `DynamicResource` (performance)
- For complex control switching, use inline styles in child controls

## Error Handling Pattern

```csharp
[RelayCommand]
private async Task SaveData()
{
    try { await _service.SaveAsync(data); }
    catch (ValidationException ex)
    {
        // User error: show prompt, don't log
        await _dialogService.ShowErrorAsync(ex.Message);
    }
    catch (Exception ex)
    {
        // System error: log + generic message
        _logger.Error(ex, "儲存資料時發生錯誤");
        await _dialogService.ShowErrorAsync("儲存失敗，請稍後再試");
    }
}
```

## Logger Deadlock Prevention (OPT-4)

⚠️ **Never call Logger during parallel startup tasks**

```csharp
// ❌ DEADLOCK: Logger in startup task
Task.Run(async () => { Logger.Information("done"); });
Task.WaitAll(tasks);  // UI thread blocked

// ✅ SAFE: Debug.WriteLine avoids UI thread dependency
Task.Run(async () => { Debug.WriteLine("[Startup] done"); });
Task.WaitAll(tasks);
```

**Root cause**: Logger → ConsoleViewModel UI update → Dispatcher.Invoke → blocked UI thread → deadlock

**Best practice**: Use `Debug.WriteLine` during startup; use Logger only after MainWindow is shown, or use `await Task.WhenAll()`.

## DI Container Initialization Order

⚠️ **RegistryCacheService must initialize before any other service**

```csharp
ServiceProvider = services.BuildServiceProvider();
var cacheService = ServiceProvider.GetRequiredService<IRegistryCacheService>();
cacheService.Initialize();  // Must be first
var logger = ServiceProvider.GetRequiredService<ILogger>();  // Now safe
```

**Reason**: `Logger` → `OperationModeService` → reads `OperationMode` from Registry cache. Uninitialized cache returns default (UserMode).

## Threading Safety

### Snapshot Pattern (prevent TOCTOU)

```csharp
var device = _currentDevice;  // Snapshot (copy reference)
if (device != null)
{
    await device.StopAsync();
    device.Dispose();
    _currentDevice = null;
}
```

**Use for**: event unsubscribe, resource disposal, disconnect, any multi-step operation on shared fields.

### Core Pattern (prevent SemaphoreSlim re-entry)

```csharp
public async Task SaveAsync()
{
    await _lock.WaitAsync();
    try { await SaveAsyncCore(); }
    finally { _lock.Release(); }
}
private async Task SaveAsyncCore() { /* actual logic, no lock */ }
```

`SemaphoreSlim` **is not reentrant** — same thread cannot acquire twice.

## Window Management

**No Owner on child windows**:

```csharp
_childWindow = _serviceProvider.GetRequiredService<ChildWindow>();
_childWindow.Closed += (s, e) => { _childWindow = null; };
_childWindow.Show();
```

- Smart positioning: Console/PWM windows auto-position right of MainWindow on first open, remember position within session. XAML must set `WindowStartupLocation="Manual"`.
- `MainWindow.Closing` must call `viewModel.CloseAllChildWindows()`.

## Design-Time Data

```csharp
public MyViewModel()
{
    if (DesignerProperties.GetIsInDesignMode(new DependencyObject()))
        Items.Add(new Item { Name = "預覽項目" });
}
```

```xml
<UserControl d:DataContext="{d:DesignInstance Type=local:MyViewModel}">
```

## Logging Privacy (MXXXX)

⚠️ **MXXXX chips in User Mode must hide register addresses and values**

- **Scope**: MXXXX chips + User Mode only
- **Method**: Use `ShouldHideRegisterDetails()` to decide log content
- **Locations**: ReadSingleRegister, WriteSingleRegister, PerformAutoWriteIfNeeded, VerifyRegisterWrite
- **Hidden**: log register name only (`[R] 讀取暫存器 REG_CTRL`)
- **Not hidden**: log full address/value (`[R] 讀取 0x0010 = 0x5A`)

Full docs: `docs/MXXXX_USER_MODE_LOGGING_PRIVACY.md`

## Register Snapshot Rules

- **CRC**: FileCrc (file baseline) updates only after loading snapshot; ChipCrc (realtime) updates after any value operation
- **Metadata**: must include `ChipTag`, `RegisterCrc`, `AppVersion`, `FirmwareVersion`, `Timestamp`
- **User Mode encryption**: save forces AES encryption, load auto-detects and decrypts
- **AES key**: all AES encrypt/decrypt (`SnapshotService`, `FileHelper`) must use `PadRight(16).Substring(0, 16)` (AES-128). Never use `PadRight(32)` (AES-256)
- **Chip Tag match**: User Mode mismatch → abort; Non-User Mode → prompt for cross-series switch

## Single-File Publish

- `.csproj` must enable `<PreserveCompilationContext>true</PreserveCompilationContext>`
- `JsonParser.cs` `optionsFormula` (C# script) uses Regex fallback in single-file environment
