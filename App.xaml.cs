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

        /// <summary>
        /// DI 服務提供者
        /// </summary>
        public IServiceProvider ServiceProvider { get; private set; } = null!;

        /// <summary>
        /// 應用程式啟動時設置 DI 容器
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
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

            // OPT-4: 平行化獨立啟動任務以提升啟動效能
            // 簡化方案：使用同步 Wait() 但避免死鎖
            var startupTasks = new List<Task>();

            // 任務 1: 异步初始化 Registry 快取
            startupTasks.Add(Task.Run(async () =>
            {
                try
                {
                    var cacheService = ServiceProvider.GetRequiredService<IRegistryCacheService>();
                    await cacheService.InitializeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    var logger = ServiceProvider.GetRequiredService<ILogger>();
                    logger.Error($"Registry 快取初始化失敗: {ex.Message}");
                }
            }));

            // 任務 2: 异步設定電源服務 (如果啟用)
            var systemSettings = SystemSettings.Load();
            if (systemSettings.PreventSleepMode)
            {
                startupTasks.Add(Task.Run(() =>
                {
                    try
                    {
                        var powerService = ServiceProvider.GetRequiredService<ISystemPowerService>();
                        powerService.PreventSleep();
                    }
                    catch (Exception ex)
                    {
                        var logger = ServiceProvider.GetRequiredService<ILogger>();
                        logger.Error($"電源服務設定失敗: {ex.Message}");
                    }
                }));
            }

            // 同步等待所有平行任務完成
            try
            {
                Task.WaitAll(startupTasks.ToArray());
                var logger = ServiceProvider.GetRequiredService<ILogger>();
                logger.Information("OPT-4: 所有平行啟動任務已完成");
            }
            catch (AggregateException ex)
            {
                var logger = ServiceProvider.GetRequiredService<ILogger>();
                foreach (var innerEx in ex.InnerExceptions)
                {
                    logger.Error($"OPT-4 啟動任務失敗: {innerEx.Message}");
                }
                logger.Warning("OPT-4: 部分啟動任務失敗，但應用程式將繼續啟動");
            }

            // 從 DI 容器解析主窗口 (但先不顯示)
            var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();

            // OPT-1: 提早開啟 Console Window 以捕捉初始化日誌
            // 在主窗口顯示之前先開啟控制台,讓使用者可以看到完整的啟動日誌
            var mainViewModel = ServiceProvider.GetRequiredService<MainViewModel>();
            mainViewModel.OpenConsoleCommand.Execute(null);

            // 顯示主窗口
            mainWindow.Show();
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
                // 1. 取得 USB 管理器並強制斷線 (雙重保險，Manager 內部已有 Dispose 邏輯)
                var usbManager = ServiceProvider?.GetService<UsbDeviceManager>();
                if (usbManager != null)
                {
                    // 呼叫 Dispose 會觸發 StopGlobalMonitoring 和 DisconnectSync
                    usbManager.Dispose();
                }

                // 2. 確保所有子視窗已關閉 (雙重保險)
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

                // 6. 釋放 DI 容器資源 (觸發所有 Singleton 的 Dispose)
                if (ServiceProvider is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
            catch
            {
                // 退出時不拋出異常
            }
            finally
            {
                base.OnExit(e);
            }
        }
    }
}
