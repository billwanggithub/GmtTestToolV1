# AGENTS.md - Development Guidelines for GmtTestTool

快速參考指南,用於 GmtTestTool WPF 應用程式的開發。

## Build, Lint, and Test Commands

### Build Commands
```bash
# 建置與執行
dotnet restore
dotnet build --configuration Release
dotnet run

# 建置時啟用完整路徑
dotnet build /property:GenerateFullPaths=true /consoleloggerparameters:NoSummary

# 發布部署
dotnet publish --configuration Release --runtime win-x64 --self-contained
```

### Test Commands
```bash
# 執行所有測試
dotnet test

# 執行單一測試類別
dotnet test --filter "FullyQualifiedName~GmtTestTool.Tests.UnitTests.ViewModels.M8322caViewModelTests"

# 執行單一測試方法
dotnet test --filter "FullyQualifiedName=GmtTestTool.Tests.UnitTests.ViewModels.M8322caViewModelTests.PwmFrequency_WhenSetFromUI_ShouldUpdateBothBits"

# 執行測試並產生覆蓋率報告
dotnet test --collect:"XPlat Code Coverage"

# 執行測試並輸出詳細記錄
dotnet test --logger "console;verbosity=detailed"
```

**測試框架**: xUnit + Moq + FluentAssertions  
**手動測試視圖**: `RegisterTestView`, `I2cTestView`, `UartTestView`, `PwmTestView`, `GpioTestView`

### Code Analysis
```bash
dotnet build /p:RunAnalyzersDuringBuild=true
dotnet build /warnaserror
```

## Code Style Guidelines

### 1. MVVM with Source Generators (MANDATORY)

**ViewModels** 必須使用 `CommunityToolkit.Mvvm` Source Generators:
```csharp
// ✅ CORRECT
[ObservableProperty]
private string _name;

[RelayCommand]
private async Task LoadData() { }

[RelayCommand(CanExecute = nameof(CanExecute))]
private async Task Execute() { }
private bool CanExecute() => IsConnected;
```

**要求**: 
- ViewModels 必須是 `partial class`
- Private fields: `_camelCase`
- Generated properties: `PascalCase`

### 2. Dependency Injection (MANDATORY)

**所有依賴項**必須透過建構子注入:
```csharp
// ✅ CORRECT
public MyViewModel(ILogger logger, IHardwareInterface hardware)
{
    _logger = logger;
    _hardware = hardware;
}
```

**Service Lifetimes**:
- **Singleton**: `ILogger`, `MainViewModel`, `I2cConfigService`
- **Transient**: Windows, child views

### 3. XAML Best Practices

**TextBox Binding** - 使用 `UpdateSourceTrigger=LostFocus`:
```xml
<!-- ✅ CORRECT -->
<TextBox Text="{Binding Value, UpdateSourceTrigger=LostFocus}"/>
```

**Layout**:
- 使用 `DockPanel` 進行主要區塊劃分
- `Grid` 巢狀最多 3 層
- 優先使用 `StaticResource`

**Performance - Heavy Controls** (預先創建 + Visibility 切換):
```xml
<Grid>
    <HeavyControl Visibility="{Binding Mode, Converter={...}, ConverterParameter=0}"/>
    <HeavyControl2 Visibility="{Binding Mode, Converter={...}, ConverterParameter=1}"/>
</Grid>
```

### 4. Asynchronous Programming

**I/O Operations** - 必須使用 `async/await`:
```csharp
// ✅ CORRECT
[RelayCommand]
private async Task ReadRegister()
{
    var result = await _hardwareService.ReadRegisterAsync(address);
}
```

**ScottPlot Refresh** - 必須非同步且使用 Background priority:
```csharp
Dispatcher.BeginInvoke(() => Plot.Refresh(), DispatcherPriority.Background);
```

### 5. Hardware Communication

**HID Reading** - 禁止使用輪詢迴圈,使用事件驅動:
```csharp
// ✅ CORRECT
var data = await _hidReportParser.WaitForCommandAsync(timeout);

// ❌ WRONG
while (true) { Thread.Sleep(10); }
```

### 6. Error Handling

```csharp
[RelayCommand]
private async Task SaveData()
{
    try
    {
        await _service.SaveAsync(data);
    }
    catch (ValidationException ex)
    {
        await _dialogService.ShowErrorAsync(ex.Message);
    }
    catch (Exception ex)
    {
        _logger.Error(ex, "儲存資料時發生錯誤");
        await _dialogService.ShowErrorAsync("儲存失敗,請稍後再試");
    }
}
```

### 7. Naming Conventions

**C#**:
- Namespaces: `GmtTestTool.{Area}.{SubArea}`
- Classes/Methods/Properties: `PascalCase`
- Private fields: `_camelCase`
- Parameters: `camelCase`

**Files**:
- ViewModels: `{Feature}ViewModel.cs`
- Views: `{Feature}Window.xaml` / `{Feature}UserControl.xaml`
- Services: `{Feature}Service.cs`
- Interfaces: `I{Feature}Service.cs`

### 8. Comments and Documentation

- **Code Comments**: 繁體中文
- **XML Documentation**: 繁體中文
- **Commit Messages**: English (conventional commits)

```csharp
/// <summary>
/// 取得硬體連線狀態
/// </summary>
public bool GetConnectionStatus() { }
```

### 9. Window Management

**Child Windows** - 禁止設定 `Owner` property:
```csharp
// ✅ CORRECT
_childWindow = _serviceProvider.GetRequiredService<ChildWindow>();
_childWindow.Closed += (s, e) => { _childWindow = null; };
_childWindow.Show();

// ❌ WRONG
_childWindow.Owner = Application.Current.MainWindow;
```

### 10. Testing

**Framework**: xUnit + Moq + FluentAssertions

**Test Naming**: `{Method}_{Scenario}_{ExpectedBehavior}`

```csharp
[Fact(DisplayName = "PwmFrequency: UI 變更應正確更新欄位")]
public async Task PwmFrequency_WhenSetFromUI_ShouldUpdateBothBits()
{
    // Arrange
    await Task.Delay(200);
    
    // Act
    _viewModel.PwmFrequency = 2;
    
    // Assert
    field0406.NumericValue.Should().Be(1u);
    field0107.NumericValue.Should().Be(0u);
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

## Quality Assurance Checklist

- [ ] Uses source generators for ViewModels (`[ObservableProperty]`, `[RelayCommand]`)
- [ ] Constructor injection for all dependencies
- [ ] Async/await for all I/O operations
- [ ] Proper error handling with try-catch
- [ ] 繁體中文 comments and documentation
- [ ] No `Owner` property on child windows
- [ ] Event-driven HID reading (no polling)
- [ ] TextBox with `UpdateSourceTrigger=LostFocus`
- [ ] Performance optimizations (pre-create + Visibility for heavy controls)

## References

- **Project Overview**: `README.md`
- **Architecture**: `WPF_DI_DataContext綁定機制.md`
- **MVVM Migration**: `CommunityToolkit_重構說明.md`
- **USB Communication**: `USB_HID自動偵測與讀寫流程.md`
- **Register System**: `REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md`

---

**Last Updated**: 2026-01-20
**Maintainer**: Development Team
