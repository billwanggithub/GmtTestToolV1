# AGENTS.md - Development Guidelines for GmtTestTool

快速參考指南,用於 GmtTestTool WPF 應用程式的開發。

## Build, Lint, and Test Commands

### Build Commands
```bash
# 建置與執行
dotnet restore
dotnet build
dotnet run

# 建置時啟用完整路徑 (VS Code 預設)
dotnet build /property:GenerateFullPaths=true /consoleloggerparameters:NoSummary

# 建置特定配置
dotnet build --configuration Debug
dotnet build --configuration Release

# 清理並重建
dotnet clean
dotnet build

# 發布部署
dotnet publish --configuration Release --runtime win-x64 --self-contained
dotnet publish --configuration Release --runtime win-x64 --self-contained --output ./publish

# 檢查建置錯誤 (無警告編譯)
dotnet build /warnaserror
```

### Test Commands
```bash
# 執行所有測試
dotnet test

# 執行單一測試類別
dotnet test --filter "FullyQualifiedName~GmtTestTool.Tests.UnitTests.ViewModels.M8322caViewModelTests"

# 執行單一測試方法
dotnet test --filter "FullyQualifiedName=GmtTestTool.Tests.UnitTests.ViewModels.M8322caViewModelTests.PwmFrequency_WhenSetFromUI_ShouldUpdateBothBits"

# 執行特定命名空間的測試
dotnet test --filter "FullyQualifiedName~GmtTestTool.Tests.UnitTests.ViewModels"

# 執行測試並產生覆蓋率報告
dotnet test --collect:"XPlat Code Coverage"

# 執行測試並輸出詳細記錄
dotnet test --logger "console;verbosity=detailed"

# 執行測試並在失敗時停止
dotnet test --stoponfail
```

**測試框架**: xUnit + Moq + FluentAssertions
**測試專案結構**: `GmtTestTool.Tests/UnitTests/{ViewModels,Services}`
**測試模式**: 單元測試 + 整合測試 + 手動測試視圖
**覆蓋率工具**: coverlet.collector
**手動測試視圖**: `RegisterTestView`, `I2cTestView`, `UartTestView`, `PwmTestView`, `GpioTestView`

### Code Analysis & Quality Assurance
```bash
# 執行分析器檢查
dotnet build /p:RunAnalyzersDuringBuild=true

# 將警告視為錯誤
dotnet build /warnaserror

# 生成完整路徑以便 VS Code 問題面板定位
dotnet build /property:GenerateFullPaths=true /consoleloggerparameters:NoSummary /warnaserror
```

### VS Code Integration
```json
// .vscode/tasks.json - 建置任務
{
    "label": "build",
    "command": "dotnet",
    "args": [
        "build",
        "${workspaceFolder}/GmtTestTool.csproj",
        "/property:GenerateFullPaths=true",
        "/consoleloggerparameters:NoSummary"
    ],
    "problemMatcher": "$msCompile"
}

// .vscode/launch.json - 除錯配置
{
    "name": "C#: GmtTestTool Debug",
    "type": "coreclr",
    "request": "launch",
    "program": "${workspaceFolder}/bin/Debug/net9.0-windows/GmtTestTool.exe",
    "preLaunchTask": "build"
}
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

**智慧視窗定位與記憶** - Console 和 PWM 測試視窗具備自動定位與記憶功能：

```csharp
// 記憶欄位（僅在應用程式執行期間有效）
private double? _rememberedConsoleLeft;
private double? _rememberedConsoleTop;
private double? _rememberedConsoleWidth;
private double? _rememberedConsoleHeight;

// 首次開啟：自動定位到主視窗右側
if (!_rememberedConsoleLeft.HasValue)
{
    PositionConsoleWindowToRightOfMainWindow();
}
// 重新開啟：恢復記住的位置和大小
else
{
    _consoleWindow.Left = _rememberedConsoleLeft.Value;
    _consoleWindow.Top = _rememberedConsoleTop.Value;
    _consoleWindow.Width = _rememberedConsoleWidth.Value;
    _consoleWindow.Height = _rememberedConsoleHeight.Value;
}

// 關閉時記住當前狀態
_consoleWindow.Closed += (s, e) =>
{
    _rememberedConsoleLeft = _consoleWindow.Left;
    _rememberedConsoleTop = _consoleWindow.Top;
    _rememberedConsoleWidth = _consoleWindow.ActualWidth;
    _rememberedConsoleHeight = _consoleWindow.ActualHeight;
    _consoleWindow = null;
};
```

**視窗定位特性**：
- **首次開啟**：使用 XAML 設計大小，自動置於主視窗右側並排
- **記憶機制**：關閉時記住位置和大小，重新開啟時恢復
- **會話限定**：記憶僅在應用程式執行期間有效（私有欄位），重啟後清空
- **螢幕適應**：智慧判斷螢幕空間，右側不足時選擇左側或邊緣定位
- **適用視窗**：Console Window (900x600)、PWM Test Window (480x350)

**XAML 設定要求**：
```xml
<!-- 必須設為 Manual 才能使用自訂定位邏輯 -->
<Window WindowStartupLocation="Manual" Width="900" Height="600">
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

### 11. Design-Time Data Support

**ViewModels 必須提供設計時範例資料**:

```csharp
public partial class MyViewModel : ObservableObject
{
    public MyViewModel()
    {
        if (DesignerProperties.GetIsInDesignMode(new DependencyObject()))
        {
            // 提供範例資料供 XAML Designer 預覽
            Items.Add(new ItemModel { Name = "設計時範例項目" });
        }
    }
}
```

**XAML 設計時綁定**:
```xml
<UserControl d:DataContext="{d:DesignInstance Type=local:MyViewModel}">
```

### 12. Embedded Resources & File Management

**晶片定義檔管理**:
- JSON 檔案放在 `chips/` 資料夾
- 嵌入式資源優先級：檔案系統 → 嵌入式資源
- 開發時測試：放在 `bin/Debug/net9.0-windows/chips/`（覆蓋嵌入式）

**專案資源配置**:
```xml
<!-- 嵌入式資源 -->
<EmbeddedResource Include="chips\*.json" />

<!-- 內容檔案 -->
<None Update="firmware\*.bin">
    <CopyToOutputDirectory>Always</CopyToOutputDirectory>
</None>

<!-- 圖片資源 -->
<Resource Include="Assets\**" />
```

### 13. Technology Stack Details

| Component | Technology | Version | Purpose |
|-----------|------------|---------|---------|
| **Framework** | .NET | 9.0 Windows | Core runtime |
| **UI** | WPF | - | User interface |
| **MVVM** | CommunityToolkit.Mvvm | 8.4.0 | ObservableObject, RelayCommand |
| **DI** | Microsoft.Extensions.DI | 10.0.1 | Dependency injection |
| **Logging** | Serilog | 4.3.0 | Structured logging |
| **Serialization** | Newtonsoft.Json | 13.0.4 | JSON processing |
| **Hardware I/O** | HidSharp | 2.1.0 | USB HID communication |
| **Serial Comm** | System.IO.Ports | 9.0.0 | UART communication |
| **Plotting** | ScottPlot.WPF | 5.0.53 | Data visualization |
| **Scripting** | Roslyn Scripting | 4.12.0 | Dynamic C# evaluation |
| **Testing** | xUnit + Moq + FluentAssertions | 2.9.0 + 4.20.70 + 6.12.0 | Unit testing |
| **Coverage** | coverlet.collector | 6.0.0 | Code coverage |

## Development Workflow

### Adding New Chip Family ViewModel (OPT-2 Pattern)

**重要**: 所有新的晶片家族 ViewModel 必須繼承 `ChipFamilyViewModelBase` (參見 OPT-2 重構)

1. **建立 ViewModel** (繼承 `ChipFamilyViewModelBase`):
   ```csharp
   public partial class NewFamilyViewModel : ChipFamilyViewModelBase
   {
       // 1. Override FamilyName property
       public override string FamilyName => "NXXXX";
       
       // 2. Constructor: Call base constructor
       public NewFamilyViewModel(
           IServiceProvider serviceProvider,
           ChipDefinitionLoader chipDefinitionLoader,
           RegisterViewViewModel registerViewViewModel,
           IOperationModeService operationModeService,
           IChipStateService chipStateService,
           ILogger logger)
           : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, 
                  operationModeService, chipStateService, logger)
       {
           // Family-specific initialization (if needed)
       }
       
       // 3. Override hooks only if needed:
       // - OnAfterChipsLoadedAsync(): Custom logic after chips loaded (e.g., multi-chip mode check)
       // - OnSelectedChipChangedCoreAsync(): Custom chip switching logic (e.g., family-specific ViewModel)
   }
   ```

2. **註冊 DI**:
   - Add to `ServiceCollectionExtensions.AddApplicationServices()`:
     ```csharp
     services.AddTransient<ViewModels.Families.NewFamilyViewModel>();
     ```

3. **更新 MainViewModel**:
   - Add routing logic in `RouteToChipFamilyAsync()`:
     ```csharp
     else if (string.Equals(chipFamily, "NXXXX", StringComparison.OrdinalIgnoreCase))
     {
         CurrentFamilyViewModel = _serviceProvider.GetRequiredService<NewFamilyViewModel>();
     }
     ```
   - Ensure `InitializeAsync()` is called after instantiation

4. **測試**: 執行測試場景驗證自動選擇功能

**參考文件**: `docs/OPT2_README.md`, `docs/OPT2_TESTING_GUIDE.md`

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

### AI Tool Integration

**CLAUDE.md**: Comprehensive development guide with project conventions, architecture patterns, and workflow guidelines.

**Available Slash Commands**:
- `/wpf-plan` - WPF project planning and implementation guide
- `/delete-reserved-files` - Auto-clean Windows reserved filenames (NUL, CON, PRN, etc.)
- `/handoff` - Update project status and prepare handoff documentation
- `/add-new-chip` - Automated chip implementation workflow
- `/build-and-fix` - Automated build and compilation error fixing
- `/code-review` - Parallel multi-agent code review workflow
- `/commit-push-pr` - Complete PR workflow: branch, commit, push, auto-create PR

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
- **OPT-2 Architecture**: `docs/OPT2_README.md` (Template Method Pattern)
- **OPT-2 Testing**: `docs/OPT2_TESTING_GUIDE.md`

---

**Last Updated**: 2026-01-26
**Maintainer**: Development Team
