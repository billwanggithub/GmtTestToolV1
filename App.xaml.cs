using System.Windows;
using System.Windows.Input;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using GmtTestTool.Services;
using GmtTestTool.Views;
using GmtTestTool.ViewModels;
using GmtTestTool.Models;

namespace GmtTestTool
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private static Mutex? _mutex;
        private readonly CancellationTokenSource _appShutdownCts = new();

        /// <summary>
        /// DI 服務提供者
        /// </summary>
        public IServiceProvider ServiceProvider { get; private set; } = null!;

        /// <summary>
        /// 應用程式啟動時設置 DI 容器
        /// </summary>
        protected override async void OnStartup(StartupEventArgs e)
        {
            try
            {
                // 建立 Mutex，但不立即取得所有權
                _mutex = new Mutex(false, GlobalConstants.System.AppMutexName);

                // 嘗試取得所有權 (WaitOne 回傳 true 表示取得成功)
                if (!_mutex.WaitOne(0, false))
                {
                    // 無法取得，表示已有實體在執行
                    CustomMessageBox.Show("應用程式已經在執行中！", "GmtTestTool", MsgBoxButton.OK, MsgBoxImage.Information);
                    Application.Current.Shutdown();
                    return;
                }
            }
            catch (AbandonedMutexException)
            {
                // 如果前一個實體崩潰導致 Mutex 被遺棄，我們會捕捉到這個例外
                // 此時表示我們已取得所有權，可以繼續執行
            }

            // 訂閱全域例外事件
            SetupGlobalExceptionHandling();

            // 初始化並清理 Registry
            InitializeRegistry();

            // 註冊全域熱鍵 (針對所有視窗)
            RegisterGlobalKeys();

            base.OnStartup(e);

            // 建立 DI 容器
            var services = new ServiceCollection();

            // 註冊所有應用服務（使用擴展方法）
            services.AddApplicationServices();

            // 建立服務提供者
            ServiceProvider = services.BuildServiceProvider();

            // ⚠️ 關鍵：必須在獲取任何其他服務之前初始化 Registry 快取
            // 因為 LoggerService 會間接觸發 OperationModeService 的創建，而它需要讀取 Registry
            var cacheService = ServiceProvider.GetRequiredService<IRegistryCacheService>();
            cacheService.Initialize();

            // 取得 Logger 以記錄啟動流程（Registry 快取已初始化）
            var logger = ServiceProvider.GetRequiredService<ILogger>();
            logger.Debug("[App] 初始化語言服務...");

            // 初始化語言服務（需要從 Registry 讀取語言偏好）
            var languageService = ServiceProvider.GetRequiredService<Services.Interfaces.ILanguageService>();
            logger.Debug($"[App] 語言服務初始化完成，當前語言: {languageService.CurrentLanguage}");

            // OPT-6: 初始化配置管理器（含自動遷移）
            logger.Debug("[App] 開始初始化配置...");
            var configManager = ServiceProvider.GetRequiredService<Services.Infrastructure.ConfigurationManager>();
            await configManager.InitializeAsync();
            logger.Debug("[App] 配置初始化完成");

            // 初始化 Logger 的操作模式訂閱（所有服務都已準備好）
            logger.InitializeModeSubscription();
            logger.Debug("[App] Logger 操作模式訂閱已初始化");

            logger.Information("=== 應用程式啟動：DI 容器已就緒 ===");
            logger.Information("開始執行平行化啟動任務...");

            // OPT-4: 平行化獨立啟動任務以提升啟動效能
            var startupTasks = new List<Task>();

            // 任務 2: 异步設定電源服務 (如果啟用)
            var systemSettings = SystemSettings.Load();
            if (systemSettings.PreventSleepMode)
            {
                startupTasks.Add(Task.Run(() =>
                {
                    var powerService = ServiceProvider.GetRequiredService<ISystemPowerService>();
                    powerService.PreventSleep();
                }, _appShutdownCts.Token));
            }

            // 非同步等待所有平行任務完成 (避免 UI Thread 死鎖)
            try
            {
                await Task.WhenAll(startupTasks);
                logger.Information("所有平行化啟動任務已完成");
            }
            catch (OperationCanceledException)
            {
                // 應用程式在啟動期間被取消，這是正常情況
                logger.Warning("啟動任務被取消");
            }
            catch (AggregateException ex)
            {
                logger.Error($"平行化啟動任務發生錯誤: {string.Join(", ", ex.InnerExceptions.Select(e => e.Message))}");
            }

            // 從 DI 容器解析主窗口
            logger.Information("建立主視窗...");
            var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();

            // ✅ 先顯示主窗口（確保 MainWindow 位置已設定）
            mainWindow.Show();
            logger.Information("=== 應用程式啟動完成 ===");

            // ✅ 在 MainWindow 顯示後才打開 ConsoleWindow（確保定位正確）
            var mainViewModel = ServiceProvider.GetRequiredService<MainViewModel>();
            mainViewModel.OpenConsoleCommand.Execute(null);
        }

        private void RegisterGlobalKeys()
        {
            // 為所有 Window 類別註冊 KeyDown 事件處理器
            EventManager.RegisterClassHandler(typeof(Window), Window.KeyDownEvent, new KeyEventHandler(OnGlobalKeyDown));
        }

        private void OnGlobalKeyDown(object sender, KeyEventArgs e)
        {
            // 檢查是否按下了 Ctrl + Shift + Alt
            if (Keyboard.Modifiers != (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt))
                return;

            bool isBackDoor = e.Key == Key.F11;
            bool isEngineering = e.Key == Key.F1;

            if (!isBackDoor && !isEngineering)
                return;

            // 解析操作模式服務
            // 注意：這裡使用 ServiceProvider?.GetService 避免在容器尚未建立完成前觸發異常（雖然 OnStartup 順序已確保）
            var modeService = ServiceProvider?.GetService<IOperationModeService>();
            if (modeService == null) return;

            if (isBackDoor)
            {
                // 切換 BackDoor Mode
                if (modeService.CurrentMode == OperationMode.BackDoorMode)
                {
                    modeService.CurrentMode = OperationMode.UserMode;
                }
                else
                {
                    modeService.CurrentMode = OperationMode.BackDoorMode;
                }
            }
            else // Engineering
            {
                // 切換 Engineering Mode
                if (modeService.CurrentMode == OperationMode.EngineeringMode)
                {
                    modeService.CurrentMode = OperationMode.UserMode;
                }
                else
                {
                    modeService.CurrentMode = OperationMode.EngineeringMode;
                }
            }

            e.Handled = true;
        }

        private void InitializeRegistry()
        {
            try
            {
                // 僅確保當前版本的 Registry 路徑存在
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath))
                {
                    // Just create/open it to ensure it exists
                }
            }
            catch
            {
                // Ignore registry initialization errors
            }
        }

        private void SetupGlobalExceptionHandling()
        {
            // UI 執行緒例外
            this.DispatcherUnhandledException += (s, e) =>
            {
                HandleException(e.Exception, "UI 執行緒發生未處理例外");
                e.Handled = true; // 標記為已處理，避免程式直接崩潰
            };

            // 非 UI 執行緒例外 (AppDomain)
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                {
                    HandleException(ex, "AppDomain 發生未處理例外");
                }
            };

            // Task 異步任務例外
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                HandleException(e.Exception, "TaskScheduler 發生未處理例外");
                e.SetObserved(); // 標記為已處理
            };
        }

        private void HandleException(Exception ex, string context)
        {
            try
            {
                // 嘗試從 DI 容器取得 Logger 服務
                if (ServiceProvider != null)
                {
                    var logger = ServiceProvider.GetRequiredService<ILogger>();
                    logger.Exception(context, ex);

                    // 自動開啟控制台
                    var mainViewModel = ServiceProvider.GetRequiredService<MainViewModel>();
                    if (mainViewModel.OpenConsoleCommand.CanExecute(null))
                    {
                        mainViewModel.OpenConsoleCommand.Execute(null);
                    }
                }
                else
                {
                    // 如果 DI 容器還沒準備好，則顯示 MessageBox
                    CustomMessageBox.Show($"{context}:\n{ex.Message}\n\n{ex.StackTrace}", "系統錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
                }
            }
            catch
            {
                // 最後的防線：如果記錄過程也失敗，則安靜地顯示 MessageBox
                CustomMessageBox.Show($"{context}:\n{ex.Message}", "關鍵錯誤", MsgBoxButton.OK, MsgBoxImage.Error);
            }
        }

        /// <summary>
        /// 應用程式退出時清理資源
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                // 1. 取消所有背景任務 (優先執行，避免背景執行緒繼續運行)
                if (!_appShutdownCts.IsCancellationRequested)
                {
                    _appShutdownCts.Cancel();
                }

                // 給背景任務一點時間來響應取消請求 (最多等待 500ms)
                System.Threading.Thread.Sleep(100);

                // 2. 取得 USB 管理器並強制斷線 (雙重保險，Manager 內部已有 Dispose 邏輯)
                var usbManager = ServiceProvider?.GetService<UsbDeviceManager>();
                if (usbManager != null)
                {
                    // 呼叫 Dispose 會觸發 StopGlobalMonitoring 和 DisconnectSync
                    usbManager.Dispose();
                }

                // 3. 確保所有子視窗已關閉 (雙重保險)
                // 此時 MainWindow 可能已經關閉
                var windows = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast<Window>(Application.Current.Windows));
                foreach (Window window in windows)
                {
                    if (window != Application.Current.MainWindow)
                    {
                        try { window.Close(); } catch { /* Ignore */ }
                    }
                }

                // 4. 恢復系統休眠設定
                if (ServiceProvider != null)
                {
                    var powerService = ServiceProvider.GetService<ISystemPowerService>();
                    powerService?.RestoreSleep();
                }

                // 5. 釋放 Mutex
                if (_mutex != null)
                {
                    try { _mutex.ReleaseMutex(); } catch { /* Ignore */ }
                    _mutex.Dispose();
                    _mutex = null;
                }

                // 6. 釋放 CancellationTokenSource
                _appShutdownCts.Dispose();

                // 7. 釋放 DI 容器資源 (觸發所有 Singleton 的 Dispose)
                if (ServiceProvider is IDisposable disposable)
                {
                    disposable.Dispose();
                }

                // 8. 強制垃圾回收 (確保釋放所有 Finalizer)
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();

                // 9. 最後手段：如果還有殘留進程，強制終止 (註解掉，僅在必要時啟用)
                // Environment.Exit(0);
            }
            catch
            {
                // 退出時不拋出異常，但仍強制退出
                try { Environment.Exit(0); } catch { /* Ignore */ }
            }
            finally
            {
                base.OnExit(e);
            }
        }
    }
}
