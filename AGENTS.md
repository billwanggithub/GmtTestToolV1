# AGENTS.md - Development Guidelines for GmtTestTool

This file provides comprehensive development guidelines for the GmtTestTool WPF application. It includes build commands, testing procedures, and coding standards to ensure consistency across the codebase.

## Build, Lint, and Test Commands

### Build Commands
```bash
# Restore NuGet packages
dotnet restore

# Build the project (Release configuration)
dotnet build --configuration Release

# Build with detailed output
dotnet build /property:GenerateFullPaths=true /consoleloggerparameters:NoSummary

# Run the application
dotnet run

# Publish for deployment
dotnet publish --configuration Release --runtime win-x64 --self-contained
```

### Test Commands
**Note**: This project does not currently have unit tests configured. The "test" files in the codebase are UI test views for manual testing, not automated unit tests.

If you need to add unit testing in the future:
```bash
# Add xUnit test project (when implementing unit tests)
dotnet new xunit -n GmtTestTool.Tests
dotnet add GmtTestTool.Tests/GmtTestTool.csproj reference GmtTestTool.csproj

# Run tests (once implemented)
dotnet test

# Run tests with coverage (requires coverlet)
dotnet test --collect:"XPlat Code Coverage"
```

### Lint and Code Analysis
**Note**: No linting tools are currently configured. For code quality:

```bash
# Enable .NET analyzers (add to .csproj)
dotnet add package Microsoft.CodeAnalysis.NetAnalyzers

# Run code analysis
dotnet build /p:RunAnalyzersDuringBuild=true

# Use Roslynator for additional analysis
dotnet add package Roslynator.Analyzers
```

### Single Test Execution
Since unit tests are not currently implemented, manual testing is performed through the UI test views:

- `RegisterTestView` - Manual register testing interface
- `I2cTestView` - I2C communication testing
- `UartTestView` - UART communication testing
- `PwmTestView` - PWM functionality testing
- `GpioTestView` - GPIO testing

## Code Style Guidelines

### 1. MVVM Architecture with Source Generators

#### ViewModel Property Definition (MANDATORY)
Use CommunityToolkit.Mvvm source generators instead of manual implementations:

```csharp
// ✅ CORRECT: Use source generators
[ObservableProperty]
private string _name;

// ❌ WRONG: Manual implementation
private string _name;
public string Name
{
    get => _name;
    set => SetProperty(ref _name, value);
}
```

#### Command Definition (MANDATORY)
```csharp
// ✅ CORRECT: Use source generators
[RelayCommand]
private async Task LoadData()
{
    // Implementation
}

// ✅ With conditions
[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
private async Task ReadRegister()
{
    // Implementation
}
private bool CanExecuteHardwareCommands() => IsConnected;

// ❌ WRONG: Manual implementation
public ICommand LoadDataCommand { get; }
public MainViewModel()
{
    LoadDataCommand = new RelayCommand(LoadData);
}
```

#### Requirements
- ViewModels MUST be `partial class`
- Private fields use camelCase with underscore prefix: `_fieldName`
- Generated properties are PascalCase: `FieldName`
- Property change hooks: `partial void OnPropertyChanged(Type value)`

### 2. Dependency Injection (DI)

#### Constructor Injection (MANDATORY)
All services MUST be injected via constructor:

```csharp
// ✅ CORRECT
public class MyViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly IHardwareInterface _hardware;

    public MyViewModel(ILogger logger, IHardwareInterface hardware)
    {
        _logger = logger;
        _hardware = hardware;
    }
}

// ❌ WRONG: Service location or manual instantiation
public class MyViewModel : ObservableObject
{
    private readonly ILogger _logger = ServiceLocator.Get<ILogger>();
}
```

#### Service Registration
Services are registered in `ServiceCollectionExtensions.AddApplicationServices()` with appropriate lifetimes:
- **Singleton**: `ILogger`, `MainViewModel`, `I2cConfigService`
- **Transient**: Windows, child views

### 3. XAML Layout Guidelines

#### Layout Principles
```xml
<!-- ✅ CORRECT: Use DockPanel for block division -->
<DockPanel>
    <Menu DockPanel.Dock="Top"/>
    <StatusBar DockPanel.Dock="Bottom"/>
    <ContentControl DockPanel.Dock="Left" Width="200"/>
    <ContentControl/> <!-- Main content fills automatically -->
</DockPanel>

<!-- ⚠️ AVOID: Grid nesting > 3 levels -->
```

#### TextBox Binding (MANDATORY)
```xml
<!-- ✅ CORRECT: Use LostFocus for updates -->
<TextBox Text="{Binding Value, UpdateSourceTrigger=LostFocus}"/>

<!-- ❌ WRONG: Default updates on every keystroke -->
<TextBox Text="{Binding Value}"/>

<!-- ⚠️ EXCEPTION: Real-time validation requires PropertyChanged -->
<TextBox Text="{Binding Value, UpdateSourceTrigger=PropertyChanged}"/>
<!-- Must document the reason for real-time updates -->
```

#### Enter Key Behavior
```csharp
private void TextBox_KeyDown(object sender, KeyEventArgs e)
{
    if (e.Key == Key.Enter && sender is TextBox textBox)
    {
        textBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        e.Handled = true;
    }
}
```

### 4. Error Handling Standards

```csharp
[RelayCommand]
private async Task SaveData()
{
    try
    {
        // Business logic
        await _service.SaveAsync(data);
    }
    catch (ValidationException ex)
    {
        // User errors: show message, don't log
        await _dialogService.ShowErrorAsync(ex.Message);
    }
    catch (Exception ex)
    {
        // System errors: log and show generic message
        _logger.Error(ex, "儲存資料時發生錯誤");
        await _dialogService.ShowErrorAsync("儲存失敗，請稍後再試");
    }
}
```

### 5. Window Management

#### Child Window Management (MANDATORY)
**IMPORTANT**: Child windows MUST NOT set Owner property.

```csharp
// ❌ WRONG: Setting Owner causes layering issues
_childWindow.Owner = Application.Current.MainWindow;

// ✅ CORRECT: No Owner, rely on explicit cleanup
_childWindow = _serviceProvider.GetRequiredService<ChildWindow>();
_childWindow.Closed += (s, e) => { _childWindow = null; };
_childWindow.Show();
```

#### MainWindow Closing Handler
```csharp
private void MainWindow_Closing(object? sender, CancelEventArgs e)
{
    if (DataContext is MainViewModel viewModel)
    {
        viewModel.CloseAllChildWindows();
    }
}
```

### 6. Asynchronous Programming

#### I/O Operations (MANDATORY)
All I/O operations MUST use `async/await`:

```csharp
// ✅ CORRECT
[RelayCommand]
private async Task ReadRegister()
{
    var result = await _hardwareService.ReadRegisterAsync(address);
    Value = result;
}

// ❌ WRONG: Blocking calls
[RelayCommand]
private void ReadRegister()
{
    var result = _hardwareService.ReadRegister(address); // Blocks UI
    Value = result;
}
```

#### ScottPlot Refreshing (MANDATORY)
Plot updates MUST be asynchronous with Background priority:

```csharp
// ✅ CORRECT
Dispatcher.BeginInvoke(() => Plot.Refresh(),
    DispatcherPriority.Background);

// ❌ WRONG: Synchronous refresh blocks UI
Plot.Refresh();
```

### 7. Hardware Communication Patterns

#### HID Reading (MANDATORY)
**PROHIBITED**: Polling loops for HID queue reading.

```csharp
// ❌ WRONG: CPU-wasting polling
while (true)
{
    if (queue.TryDequeue(out var data))
    {
        // Process
    }
    Thread.Sleep(10); // Wastes CPU
}

// ✅ CORRECT: Event-driven with SemaphoreSlim
var data = await _hidReportParser.WaitForCommandAsync(timeout);
```

### 8. Naming Conventions

#### C# Code
- **Namespaces**: `GmtTestTool.{Area}.{SubArea}`
- **Classes**: PascalCase (`MainViewModel`, `HardwareService`)
- **Methods**: PascalCase (`LoadDataAsync`, `ValidateInput`)
- **Properties**: PascalCase (`IsConnected`, `CurrentValue`)
- **Private Fields**: camelCase with underscore (`_logger`, `_serviceProvider`)
- **Parameters**: camelCase (`deviceAddress`, `timeoutMs`)
- **Constants**: PascalCase (`MaxRetryCount`, `DefaultTimeout`)

#### XAML
- **Control Names**: PascalCase with type suffix (`MainGrid`, `StatusTextBlock`)
- **Resource Keys**: PascalCase (`PrimaryButtonStyle`, `ErrorTextBrush`)

#### Files and Folders
- **ViewModels**: `{Feature}ViewModel.cs`
- **Views**: `{Feature}Window.xaml`, `{Feature}UserControl.xaml`
- **Services**: `{Feature}Service.cs`
- **Interfaces**: `I{Feature}Service.cs`
- **Models**: `{Entity}Model.cs`

### 9. Comments and Documentation

#### Language Requirements
- **Code Comments**: Traditional Chinese (繁體中文)
- **XML Documentation**: Traditional Chinese
- **Commit Messages**: English (following conventional commits)

#### Comment Standards
```csharp
/// <summary>
/// 取得硬體連線狀態
/// 檢查 USB 裝置是否已正確連接並初始化
/// </summary>
/// <returns>連線狀態</returns>
public bool GetConnectionStatus()
{
    // 檢查 USB 裝置是否存在
    if (_usbDevice == null)
        return false;

    // 驗證裝置回應
    return ValidateDeviceResponse();
}
```

### 10. Performance Considerations

#### Heavy Control Optimization
Prefer pre-creation + Visibility switching over dynamic creation:

```xml
<!-- ✅ CORRECT: Pre-create + Visibility toggle -->
<Grid>
    <HeavyControl Visibility="{Binding Mode,
        Converter={StaticResource NumericEqualityToVisibilityConverter},
        ConverterParameter=0}"/>
    <HeavyControl2 Visibility="{Binding Mode,
        Converter={StaticResource NumericEqualityToVisibilityConverter},
        ConverterParameter=1}"/>
</Grid>

<!-- ❌ WRONG: Dynamic creation causes UI freeze -->
<ContentControl>
    <ContentControl.Style>
        <Style TargetType="ContentControl">
            <Style.Triggers>
                <DataTrigger Binding="{Binding Mode}" Value="0">
                    <Setter Property="Content">
                        <Setter.Value>
                            <HeavyControl/> <!-- Recreates every switch -->
                        </Setter.Value>
                    </Setter>
                </DataTrigger>
            </Style.Triggers>
        </Style>
    </ContentControl.Style>
</ContentControl>
```

#### Grid Nesting Limit
- **Maximum**: 3 levels of nested Grid controls
- **Rationale**: Deeper nesting impacts layout performance

#### Resource References
- **Preferred**: `StaticResource` for better performance
- **DynamicResource**: Only when runtime theme switching is required

### 11. Design-Time Data Support

```csharp
// ViewModel constructor
public MyViewModel()
{
    if (DesignerProperties.GetIsInDesignMode(new DependencyObject()))
    {
        // Provide sample data for designer preview
        Items.Add(new Item { Name = "預覽項目" });
    }
}
```

```xml
<!-- XAML -->
<UserControl d:DataContext="{d:DesignInstance Type=local:MyViewModel}">
```

### 12. Logging Standards

#### Log Levels
- **Information**: User actions, state changes, successful operations
- **Warning**: Recoverable issues, deprecated features
- **Error**: System failures, exceptions (with full context)
- **Debug**: Development-only diagnostic information

#### Structured Logging
```csharp
_logger.Information("Register read completed - Address: {Address}, Value: {Value}",
    address, value);

_logger.Error(ex, "Hardware communication failed - Device: {DeviceId}, Operation: {Operation}",
    deviceId, operation);
```

### 13. File Organization

#### Project Structure
```
GmtTestTool/
├── Models/              # Data models (inherit ObservableObject)
├── ViewModels/          # MVVM ViewModels (use Source Generators)
├── Views/               # WPF views (Windows + UserControls)
├── Services/            # Business logic and hardware communication
├── Converters/          # WPF value converters
├── Helpers/             # Utility classes
├── Resources/           # XAML resource dictionaries
├── chips/               # Chip definition JSON files
└── docs/                # Technical documentation
```

#### Embedded Resources
- JSON chip definitions: Place in `chips/` folder
- Add to `.csproj`: `<EmbeddedResource Include="chips\YourChip.json" />`
- Runtime override: Place files in `bin/Debug/net9.0-windows/chips/`

### 14. Security Best Practices

#### Secrets Management
- **NEVER** commit secrets, keys, or credentials to repository
- **NEVER** log sensitive information (passwords, keys, personal data)
- Use secure storage for sensitive configuration (Windows Credential Manager, Azure Key Vault)

#### Input Validation
```csharp
public async Task WriteRegister(byte address, uint value)
{
    // Validate inputs
    if (address > MaxAddress)
        throw new ArgumentOutOfRangeException(nameof(address));

    if (value > MaxValue)
        throw new ArgumentOutOfRangeException(nameof(value));

    await _hardware.WriteRegisterAsync(address, value);
}
```

### 15. Cross-View Synchronization

#### Service-Mediated Communication
Use services for cross-view data synchronization:

```csharp
// Subscribe to change events
_i2cConfigService.ConfigChanged += OnI2cConfigChanged;

// Update parameters (avoid circular notifications)
private void OnPropertyChanged()
{
    if (!_isUpdatingFromService)
    {
        _i2cConfigService.UpdateClock(value, sender: this);
    }
}

// Handle external changes
private void OnI2cConfigChanged(object? sender, ConfigChangedEventArgs e)
{
    if (sender != this) // Avoid self-update
    {
        _isUpdatingFromService = true;
        Clock = e.NewValue;
        _isUpdatingFromService = false;
    }
}
```

## Development Workflow

### Adding New Hardware Protocol
1. Create service implementing `IHardwareInterface`
2. Inject `ITransportLayer` for communication
3. Register in `ServiceCollectionExtensions.AddApplicationServices()`
4. Update UI to allow protocol selection

### Adding New Window
1. Create XAML + code-behind in `Views/`
2. Create corresponding ViewModel in `ViewModels/`
3. Register in DI container (choose Singleton/Transient)
4. Inject ViewModel into Window via constructor, set `DataContext`
5. **DO NOT** set `Owner` property
6. Add cleanup logic in `MainViewModel.CloseAllChildWindows()` if needed

### Finding and Monitoring Specific Fields
```csharp
// 1. Find tagged fields
var fields = RegisterLookupHelper.FindFieldViewModelsByTag(tree, "MotorControl");

// 2. Use TaggedFieldsViewModel for monitoring
var taggedVM = new TaggedFieldsViewModel(logger);
taggedVM.LoadFields(registerTree, new[] { "MotorControl", "Status" });

// 3. Register change actions
taggedVM.RegisterAction("MotorControl", field => {
    _logger.Information($"{field.Name} = {field.NumericValue}");
});
```

## Quality Assurance

### Code Review Checklist
- [ ] Uses source generators for ViewModel properties and commands
- [ ] Constructor injection for all dependencies
- [ ] Async/await for all I/O operations
- [ ] Proper error handling with try-catch
- [ ] Chinese comments and documentation
- [ ] No Owner property on child windows
- [ ] Event-driven HID reading (no polling)
- [ ] Design-time data support
- [ ] Performance optimizations applied

### Testing Checklist
- [ ] Manual UI testing through test views
- [ ] Hardware communication verification
- [ ] Cross-view data synchronization
- [ ] Error handling validation
- [ ] Performance testing for UI responsiveness

## References

- **Project Overview**: `README.md`
- **Project Status**: `docs/PROJECT_STATUS.md`
- **Architecture**: `WPF_DI_DataContext綁定機制.md`
- **MVVM Migration**: `CommunityToolkit_重構說明.md`
- **USB Communication**: `USB_HID自動偵測與讀寫流程.md`
- **Register System**: `REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md`

---

**Last Updated**: 2026-01-15
**Maintainer**: Development Team</content>
<parameter name="filePath">D:\github\Motor_Test_APP\GmtTestToolWrokspace\GmtTestToolV1\AGENTS.md