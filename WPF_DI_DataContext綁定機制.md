# WPF 應用中的 DI 與 DataContext 綁定機制

**作者**: Bill Wang
**日期**: 2025-12-24
**專案**: GmtTestTool - STM32 暫存器檢視器

---

## 概述

本文檔詳細說明專案中如何使用 **Microsoft.Extensions.DependencyInjection** 實現依賴注入（DI），以及 MainViewModel 如何透過 DI 自動分配給 MainWindow 的 DataContext。

---

## 核心問題解答

### Q: MainViewModel 在哪裡被分配給 MainWindow 的 DataContext？

**A**: 在 `MainWindow.xaml.cs` 建構函式的第 20 行：

```csharp
public MainWindow(MainViewModel viewModel)
{
    InitializeComponent();

    DataContext = viewModel;  // ← 這裡！

    RegisterView.ViewModel = viewModel;
}
```

### Q: MainViewModel 實例是如何傳遞到 MainWindow 建構函式的？

**A**: 透過 **依賴注入容器** 自動解析和注入。當 `ServiceProvider.GetRequiredService<MainWindow>()` 被調用時，DI 容器會：
1. 檢查 MainWindow 建構函式的參數
2. 發現需要一個 `MainViewModel` 類型的參數
3. 從已註冊的服務中找到 MainViewModel（Singleton）
4. 創建或取得現有的 MainViewModel 實例
5. 將實例注入到 MainWindow 建構函式中

---

## 完整的實作流程

### 步驟 1: 註冊服務到 DI 容器

**檔案**: `Services/ServiceCollectionExtensions.cs`

```csharp
using Microsoft.Extensions.DependencyInjection;
using GmtTestTool.ViewModels;
using GmtTestTool.Views;

namespace GmtTestTool.Services;

/// <summary>
/// DI 容器註冊擴展方法
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 註冊所有應用服務
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // 註冊日誌服務（Singleton - 全應用唯一）
        services.AddSingleton<ILogger, LoggerService>();

        // 註冊 ViewModels（Singleton - UI 組件唯一）
        services.AddSingleton<ConsoleViewModel>();
        services.AddSingleton<MainViewModel>();

        // 註冊 Windows（Transient - 按需創建）
        services.AddTransient<MainWindow>();
        services.AddTransient<ConsoleWindow>();

        return services;
    }
}
```

**關鍵概念**：
- **Singleton**: 整個應用生命週期內只有一個實例（ViewModels、Logger）
- **Transient**: 每次請求都創建新實例（Windows）

---

### 步驟 2: 應用程式啟動時建立 DI 容器

**檔案**: `App.xaml.cs`

```csharp
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using GmtTestTool.Services;
using GmtTestTool.Views;

namespace GmtTestTool
{
    public partial class App : Application
    {
        /// <summary>
        /// DI 服務提供者
        /// </summary>
        public IServiceProvider ServiceProvider { get; private set; } = null!;

        /// <summary>
        /// 應用程式啟動時設置 DI 容器
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 1. 建立 DI 容器
            var services = new ServiceCollection();

            // 2. 註冊所有應用服務（使用擴展方法）
            services.AddApplicationServices();

            // 3. 建立服務提供者
            ServiceProvider = services.BuildServiceProvider();

            // 4. 從 DI 容器解析並顯示主窗口
            var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }

        /// <summary>
        /// 應用程式退出時清理資源
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
            if (ServiceProvider is IDisposable disposable)
            {
                disposable.Dispose();
            }

            base.OnExit(e);
        }
    }
}
```

---

### 步驟 3: MainViewModel 的建構函式（接收注入的服務）

**檔案**: `ViewModels/MainViewModel.cs`

```csharp
public partial class MainViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private IHardwareInterface _hardwareService;

    /// <summary>
    /// 建構函式：使用 DI 注入所需服務
    /// </summary>
    public MainViewModel(ILogger logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;

        // 初始化硬體服務（使用模擬服務）
        _hardwareService = new MockHardwareService();

        // 設定初始狀態訊息
        StatusMessage = "就緒";

        _logger.Information("應用程式已啟動");
        _logger.Debug($"使用硬體服務: {_hardwareService.GetType().Name}");
    }

    // ... 其他方法 ...
}
```

**依賴項**：
- `ILogger logger` - 日誌服務（來自 DI 容器的 LoggerService Singleton）
- `IServiceProvider serviceProvider` - 服務提供者（用於動態取得其他服務，如 ConsoleWindow）

---

### 步驟 4: MainWindow 的建構函式（接收注入的 ViewModel）

**檔案**: `MainWindow.xaml.cs`

```csharp
using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool;

/// <summary>
/// MainWindow.xaml 的互動邏輯
/// 主視窗僅作為承載 RegisterViewUserControl 的容器
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>
    /// 建構函式：使用 DI 注入 MainViewModel
    /// </summary>
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();

        // 設置 DataContext（啟用 XAML 數據綁定）
        DataContext = viewModel;

        // 將 ViewModel 傳遞給 RegisterViewUserControl
        RegisterView.ViewModel = viewModel;

        // 視窗載入後自動打開控制台
        Loaded += MainWindow_Loaded;

        // 視窗關閉時自動關閉控制台
        Closing += MainWindow_Closing;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // 取得 MainViewModel 並自動打開控制台
        if (DataContext is MainViewModel viewModel)
        {
            // 延遲一點點時間以確保主視窗完全載入
            Dispatcher.InvokeAsync(() =>
            {
                viewModel.OpenConsoleCommand.Execute(null);
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // 取得 MainViewModel 並關閉控制台窗口
        if (DataContext is MainViewModel viewModel)
        {
            var consoleWindow = viewModel.GetConsoleWindow();
            if (consoleWindow != null && consoleWindow.IsLoaded)
            {
                consoleWindow.Close();
            }
        }
    }
}
```

---

## 完整的依賴關係解析樹

```
應用啟動
  ↓
App.OnStartup()
  ↓
ServiceProvider.GetRequiredService<MainWindow>()
  ↓
DI 容器解析 MainWindow 建構函式
  ├─ 需要參數: MainViewModel viewModel
  ↓
DI 容器解析 MainViewModel 建構函式
  ├─ 需要參數 1: ILogger logger
  │   └─ 從容器取得 LoggerService 的 Singleton 實例
  ├─ 需要參數 2: IServiceProvider serviceProvider
  │   └─ 注入 DI 容器本身
  ↓
DI 容器創建 MainViewModel 實例（第一次，之後重複使用）
  ↓
DI 容器創建 MainWindow 實例
  ├─ 注入 MainViewModel 實例到建構函式
  ↓
MainWindow 建構函式執行
  ├─ DataContext = viewModel  ← 這裡綁定！
  ├─ RegisterView.ViewModel = viewModel
  └─ 註冊事件處理器
  ↓
mainWindow.Show()
  ↓
應用程式運行
```

---

## 動態創建 ConsoleWindow 的流程

ConsoleWindow 不是在應用啟動時創建，而是由 MainViewModel 動態創建：

**檔案**: `ViewModels/MainViewModel.cs`

```csharp
/// <summary>
/// 打開控制台窗口
/// </summary>
[RelayCommand]
private void OpenConsole()
{
    if (_consoleWindow == null || !_consoleWindow.IsLoaded)
    {
        // 從 DI 容器獲取 ConsoleWindow
        _consoleWindow = _serviceProvider.GetRequiredService<ConsoleWindow>();

        // 設置主窗口為 Owner
        _consoleWindow.Owner = System.Windows.Application.Current.MainWindow;

        _consoleWindow.Closed += (s, e) =>
        {
            _logger.UnregisterConsole();
            _logger.Information("控制台窗口已關閉");
            _consoleWindow = null;
        };
        _consoleWindow.Show();

        // 註冊日誌服務
        _logger.RegisterConsole(_consoleWindow.ViewModel);

        _logger.Notice("控制台已啟動");
        _logger.Information("日誌系統已就緒，所有除錯訊息將顯示在此");
    }
    else
    {
        _consoleWindow.Activate();
    }
}
```

**ConsoleWindow 建構函式**：

```csharp
/// <summary>
/// 建構函式：使用 DI 注入 ConsoleViewModel
/// </summary>
public ConsoleWindow(ConsoleViewModel viewModel)
{
    InitializeComponent();
    ViewModel = viewModel;

    // 將 ViewModel 傳遞給 UserControl
    ConsoleControl.ViewModel = viewModel;

    Loaded += OnLoaded;
}
```

---

## 服務生命週期總結

| 組件 | 生命週期 | 註冊方式 | 用途 | 創建時機 |
|------|---------|---------|------|----------|
| `LoggerService` | Singleton | `AddSingleton<ILogger, LoggerService>()` | 全應用日誌輸出 | 首次被請求時 |
| `MainViewModel` | Singleton | `AddSingleton<MainViewModel>()` | 主視窗業務邏輯 | MainWindow 被創建時 |
| `ConsoleViewModel` | Singleton | `AddSingleton<ConsoleViewModel>()` | 控制台視窗業務邏輯 | ConsoleWindow 被創建時 |
| `MainWindow` | Transient | `AddTransient<MainWindow>()` | 主視窗 UI | 應用啟動時 |
| `ConsoleWindow` | Transient | `AddTransient<ConsoleWindow>()` | 控制台視窗 UI | OpenConsole 命令執行時 |

---

## 與傳統方式的比較

### 傳統方式（不使用 DI）

```csharp
// App.xaml.cs
protected override void OnStartup(StartupEventArgs e)
{
    base.OnStartup(e);

    var logger = new LoggerService();
    var viewModel = new MainViewModel(logger);
    var mainWindow = new MainWindow();
    mainWindow.DataContext = viewModel;
    mainWindow.Show();
}
```

**缺點**：
- 手動管理所有依賴關係
- 難以替換實作（例如用 Mock 測試）
- 違反依賴反轉原則
- 不易擴展

### DI 方式（本專案使用）

```csharp
// 註冊階段（ServiceCollectionExtensions.cs）
services.AddSingleton<ILogger, LoggerService>();
services.AddSingleton<MainViewModel>();
services.AddTransient<MainWindow>();

// 使用階段（App.xaml.cs）
var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
mainWindow.Show();
```

**優點**：
- ✅ 自動解析依賴關係
- ✅ 容易替換實作（例如 `ILogger` 可以替換為不同的實作）
- ✅ 遵循 SOLID 原則
- ✅ 便於單元測試（可注入 Mock 服務）
- ✅ 集中管理服務生命週期

---

## 時序圖

```mermaid
sequenceDiagram
    participant App as App.OnStartup()
    participant DI as DI Container
    participant MW as MainWindow
    participant MVM as MainViewModel
    participant Logger as LoggerService

    App->>DI: AddApplicationServices()
    DI-->>DI: 註冊 LoggerService (Singleton)
    DI-->>DI: 註冊 MainViewModel (Singleton)
    DI-->>DI: 註冊 MainWindow (Transient)

    App->>DI: BuildServiceProvider()
    App->>DI: GetRequiredService<MainWindow>()

    DI->>DI: 檢查 MainWindow 建構函式
    DI->>DI: 需要 MainViewModel 參數
    DI->>DI: 檢查 MainViewModel 建構函式
    DI->>DI: 需要 ILogger 參數

    DI->>Logger: 創建 LoggerService 實例
    DI->>MVM: 創建 MainViewModel(logger, serviceProvider)
    DI->>MW: 創建 MainWindow(mainViewModel)

    MW->>MW: DataContext = viewModel
    MW-->>DI: 返回 MainWindow 實例
    DI-->>App: 返回 MainWindow 實例

    App->>MW: Show()
    MW->>MVM: OpenConsoleCommand.Execute()
```

---

## 常見問題 (FAQ)

### Q1: 為什麼 MainViewModel 要註冊為 Singleton，而 MainWindow 是 Transient？

**A**:
- **MainViewModel (Singleton)**: 主視窗的業務邏輯應該在整個應用生命週期中保持唯一，維護應用狀態
- **MainWindow (Transient)**: 技術上只會創建一次，但註冊為 Transient 提供了靈活性（未來可能需要多個實例）

### Q2: 如何在 XAML 中綁定 MainViewModel 的屬性？

**A**: 因為 DataContext 已經設置為 MainViewModel，可以直接在 XAML 中綁定：

```xaml
<TextBlock Text="{Binding StatusMessage}" />
<Button Command="{Binding LoadSvdFileCommand}" Content="載入 SVD 檔案" />
```

### Q3: 如果需要替換 MockHardwareService 為 SerialPortService，該怎麼做？

**A**: 在 `ServiceCollectionExtensions.cs` 中註冊介面：

```csharp
services.AddSingleton<IHardwareInterface, SerialPortService>();
```

然後在 MainViewModel 建構函式中注入：

```csharp
public MainViewModel(ILogger logger, IServiceProvider serviceProvider, IHardwareInterface hardwareService)
{
    _logger = logger;
    _serviceProvider = serviceProvider;
    _hardwareService = hardwareService;  // 不再 new，而是使用注入的實例
}
```

### Q4: 為什麼需要注入 IServiceProvider？

**A**: 因為 MainViewModel 需要動態創建 ConsoleWindow，而 ConsoleWindow 也是從 DI 容器中解析的：

```csharp
_consoleWindow = _serviceProvider.GetRequiredService<ConsoleWindow>();
```

這允許 ConsoleWindow 及其依賴（ConsoleViewModel）也能享受 DI 的好處。

---

## 最佳實踐建議

1. **所有服務都應該透過 DI 註冊和解析**，避免在代碼中直接 `new` 創建依賴對象
2. **優先使用介面（Interface）註冊服務**，便於替換實作和單元測試
3. **ViewModel 通常註冊為 Singleton**（如果只有一個實例）或 Scoped（如果有多個獨立的實例）
4. **Window/View 通常註冊為 Transient**，每次顯示時可能需要新實例
5. **避免在 ViewModel 中直接依賴具體的 Window 類型**，使用事件或命令模式解耦

---

## 參考資源

- [Microsoft.Extensions.DependencyInjection 官方文檔](https://learn.microsoft.com/zh-tw/dotnet/core/extensions/dependency-injection)
- [WPF MVVM 模式指南](https://learn.microsoft.com/zh-tw/dotnet/desktop/wpf/data/)
- [CommunityToolkit.Mvvm 文檔](https://learn.microsoft.com/zh-tw/dotnet/communitytoolkit/mvvm/)

---

## 結論

本專案採用了現代化的 **MVVM + DI** 架構：

- ✅ **清晰的職責分離**: View (XAML) - ViewModel (邏輯) - Model (資料)
- ✅ **自動依賴管理**: DI 容器自動解析和注入依賴
- ✅ **易於測試**: 可以輕鬆注入 Mock 服務進行單元測試
- ✅ **鬆耦合設計**: 透過介面和依賴注入降低組件間的耦合度
- ✅ **可維護性高**: 集中管理服務註冊，易於擴展和修改

這種架構為專案的長期維護和擴展提供了堅實的基礎。
