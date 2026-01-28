# WPF 應用中的 DI 與 DataContext 綁定機制

**作者**: Bill Wang
**日期**: 2026-01-28
**專案**: GmtTestTool - 微控制器暫存器檢視器

---

## 概述

本文檔詳細說明專案中如何使用 **Microsoft.Extensions.DependencyInjection** 實現依賴注入（DI），以及 MainViewModel 如何透過 DI 自動分配給 MainWindow 的 DataContext。

---

## 核心問題解答

### Q: MainViewModel 在哪裡被分配給 MainWindow 的 DataContext？

**A**: 在 `MainWindow.xaml.cs` 建構函式：

```csharp
public MainWindow(MainViewModel mainViewModel)
{
    InitializeComponent();

    // MainWindow 使用 MainViewModel
    DataContext = mainViewModel;  // ← 這裡！

    // 訂閱視窗事件
    Loaded += MainWindow_Loaded;
    Closing += MainWindow_Closing;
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

**檔案**: `Views/MainWindow.xaml.cs`

```csharp
using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// MainWindow.xaml 的互動邏輯
/// 主視窗包含工具列和應用程式入口
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>
    /// 建構函式：使用 DI 注入 MainViewModel
    /// </summary>
    public MainWindow(MainViewModel mainViewModel)
    {
        InitializeComponent();

        // MainWindow 使用 MainViewModel
        DataContext = mainViewModel;  // ← 設置 DataContext（啟用 XAML 數據綁定）

        // 訂閱視窗事件
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    /// <summary>
    /// 視窗載入時設定固定位置 (左上角)
    /// </summary>
    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // 固定位置在螢幕左上角
        const int margin = 50; // 與螢幕邊緣保持 50px 距離
        Left = SystemParameters.VirtualScreenLeft + margin;
        Top = SystemParameters.VirtualScreenTop + margin;
    }

    /// <summary>
    /// 視窗關閉時清理子視窗
    /// </summary>
    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // 調用原有的 CleanupCommand（透過 ViewModel）
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.CloseAllChildWindows();
        }
    }
}
```

**關鍵變更**：
- 視窗位置管理簡化：移除持久化機制，改為固定啟動位置（左上角 + 50px margin）
- 建構子參數：僅需 `MainViewModel`（移除 `UserPreferencesService`）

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

        // 註冊關閉事件
        _consoleWindow.Closed += (s, e) =>
        {
            _logger.UnregisterConsole();
            _logger.Information("控制台窗口已關閉");
            _consoleWindow = null;
        };
        
        // 顯示視窗
        _consoleWindow.Show();

        // 三重觸發定位機制 (OPT-6: 確保定位到 MainWindow 右側)
        PositionConsoleWindowToRightOfMainWindow(); // 1. 立即執行
        
        void OnConsoleLoaded(object? sender, RoutedEventArgs e) // 2. Loaded 事件
        {
            PositionConsoleWindowToRightOfMainWindow();
            _consoleWindow.Loaded -= OnConsoleLoaded;
        }
        _consoleWindow.Loaded += OnConsoleLoaded;
        
        _consoleWindow.Dispatcher.BeginInvoke(new Action(() => // 3. 延遲執行 (備援)
        {
            PositionConsoleWindowToRightOfMainWindow();
        }), System.Windows.Threading.DispatcherPriority.ContextIdle);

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

/// <summary>
/// 定位 ConsoleWindow 到 MainWindow 右側 (10px 間距)
/// 智慧定位策略：優先右側 → 回退左側 → 螢幕邊緣
/// </summary>
private void PositionConsoleWindowToRightOfMainWindow()
{
    if (_consoleWindow == null) return;

    const int spacing = 10;
    var mainWindow = Application.Current.MainWindow;
    
    if (mainWindow != null && mainWindow.IsLoaded)
    {
        var screenLeft = SystemParameters.VirtualScreenLeft;
        var screenWidth = SystemParameters.VirtualScreenWidth;
        var screenTop = SystemParameters.VirtualScreenTop;
        var screenHeight = SystemParameters.VirtualScreenHeight;
        
        // 策略 1: 嘗試定位在 MainWindow 右側
        double rightSideLeft = mainWindow.Left + mainWindow.ActualWidth + spacing;
        double rightSideRight = rightSideLeft + _consoleWindow.ActualWidth;
        
        if (rightSideRight <= screenLeft + screenWidth)
        {
            // 右側有足夠空間
            _consoleWindow.Left = rightSideLeft;
            _consoleWindow.Top = mainWindow.Top;
            _logger.Debug($"ConsoleWindow 定位在 MainWindow 右側: Left={rightSideLeft}, Top={mainWindow.Top}");
        }
        else
        {
            // 策略 2: 右側空間不足，嘗試左側
            double leftSideLeft = mainWindow.Left - _consoleWindow.ActualWidth - spacing;
            if (leftSideLeft >= screenLeft)
            {
                _consoleWindow.Left = leftSideLeft;
                _consoleWindow.Top = mainWindow.Top;
                _logger.Debug($"ConsoleWindow 定位在 MainWindow 左側: Left={leftSideLeft}");
            }
            else
            {
                // 策略 3: 左右都沒空間，緊貼螢幕右邊緣
                _consoleWindow.Left = screenLeft + screenWidth - _consoleWindow.ActualWidth - spacing;
                _consoleWindow.Top = mainWindow.Top;
                _logger.Debug($"ConsoleWindow 緊貼螢幕右邊緣: Left={_consoleWindow.Left}");
            }
        }
        
        // 垂直方向邊界檢查
        if (_consoleWindow.Top + _consoleWindow.ActualHeight > screenTop + screenHeight)
        {
            _consoleWindow.Top = screenTop + screenHeight - _consoleWindow.ActualHeight - spacing;
        }
        if (_consoleWindow.Top < screenTop)
        {
            _consoleWindow.Top = screenTop + spacing;
        }
    }
}
```

**ConsoleWindow 建構函式**：

```csharp
using System.Windows;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Views;

/// <summary>
/// 建構函式：使用 DI 注入 ConsoleViewModel
/// </summary>
public ConsoleWindow(ConsoleViewModel viewModel)
{
    InitializeComponent();
    ViewModel = viewModel;

    // 將 ViewModel 傳遞給 UserControl
    ConsoleControl.ViewModel = viewModel;
}
```

**重要變更 (OPT-6)**:
- ConsoleWindow 的定位邏輯已從建構子/Loaded 事件移至 `MainViewModel.PositionConsoleWindowToRightOfMainWindow()`
- 採用**三重觸發機制**確保定位成功：
  1. `Show()` 後立即執行
  2. `Loaded` 事件觸發時執行
  3. `Dispatcher.BeginInvoke` 延遲執行（備援）
- 此設計解決了 ConsoleWindow 在 MainWindow 位置未確定時定位失敗的問題

**視窗定位策略 (OPT-6: 時序修復)**：

**問題根源**:
- 原先 `App.xaml.cs` 在 MainWindow 創建之前就執行 `OpenConsoleCommand`
- ConsoleWindow 嘗試定位時，MainWindow 尚未顯示或位置未確定
- 導致 ConsoleWindow 定位到錯誤位置（螢幕右上角或重疊）

**解決方案**:
1. **啟動順序調整**: `App.xaml.cs` 中先 `mainWindow.Show()`，再執行 `OpenConsoleCommand`
2. **MainWindow 固定定位**: 建構子中立即設定位置 (50, 50)，`WindowStartupLocation="Manual"`
3. **三重觸發定位**: ConsoleWindow 使用三個時機點嘗試定位，確保成功

**智慧定位邏輯**:
- **優先右側**: 嘗試定位在 MainWindow 右側（10px 間距）
- **回退左側**: 右側空間不足時，嘗試左側
- **強制邊緣**: 左右都沒空間時，緊貼螢幕右邊緣
- **邊界檢查**: 確保視窗完全在螢幕可見範圍內

**實作位置**:
- ConsoleWindow 不設定 `Owner` property（避免關閉主視窗時強制關閉子視窗）
- 定位邏輯在 `MainViewModel.PositionConsoleWindowToRightOfMainWindow()` 中實現
- 在 `OpenConsole()` 命令中觸發三次（立即 + Loaded + Dispatcher 延遲）

**OPT-6.1: 視窗位置和大小記憶** (2026-01-26):
- **記憶機制**: 關閉視窗時記住位置和大小，重新開啟時恢復
- **會話限定**: 使用私有欄位（`_rememberedConsoleLeft` 等），應用程式重啟後清空
- **適用視窗**: Console Window (900x600)、PWM Test Window (480x350)
- **智慧判斷**: 首次開啟使用自動定位，重新開啟使用記憶值
```

---

## 服務生命週期總結

| 組件 | 生命週期 | 註冊方式 | 用途 | 創建時機 |
|------|---------|---------|------|----------|
| `LoggerService` | Singleton | `AddSingleton<ILogger, LoggerService>()` | 全應用日誌輸出 | 首次被請求時 |
| `UserPreferencesService` | Singleton | `AddSingleton<UserPreferencesService>()` | 管理 USB 連接、韌體版本、晶片配置等持久化設定 | 首次被請求時 |
| `MainViewModel` | Singleton | `AddSingleton<MainViewModel>()` | 主視窗業務邏輯 | MainWindow 被創建時 |
| `ConsoleViewModel` | Singleton | `AddSingleton<ConsoleViewModel>()` | 控制台視窗業務邏輯 | ConsoleWindow 被創建時 |
| `MainWindow` | Transient | `AddTransient<MainWindow>()` | 主視窗 UI | 應用啟動時 |
| `ConsoleWindow` | Transient | `AddTransient<ConsoleWindow>()` | 控制台視窗 UI | OpenConsole 命令執行時 |

**注意**：
- `UserPreferencesService` 用於管理 `appsettings.json` 配置檔案，包括 USB 連接參數、韌體版本、晶片選擇等
- **視窗位置持久化功能已移除**：MainWindow 和 ConsoleWindow 使用固定位置策略，不再依賴 UserPreferencesService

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
<Button Command="{Binding LoadFileCommand}" Content="載入晶片定義" />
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
