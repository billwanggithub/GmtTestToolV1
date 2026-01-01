using System.Windows;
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
        // 全域唯一的 Mutex 名稱，建議使用 GUID 或專案專屬名稱
        private const string UniqueMutexName = "Global\\GmtTestTool_9B2E1D3C-4F5A-4B2E-8A1C-5C6D7E8F9A0B";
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
            // 檢查是否已有實體在執行
            _mutex = new Mutex(true, UniqueMutexName, out bool createdNew);

            if (!createdNew)
            {
                // 已有實體在執行，顯示提示並關閉
                CustomMessageBox.Show("應用程式已經在執行中！", "GmtTestTool", MsgBoxButton.OK, MsgBoxImage.Information);
                Application.Current.Shutdown();
                return;
            }

            // 訂閱全域例外事件
            SetupGlobalExceptionHandling();

            // 初始化並清理 Registry
            InitializeRegistry();

            base.OnStartup(e);

            // 建立 DI 容器
            var services = new ServiceCollection();

            // 註冊所有應用服務（使用擴展方法）
            services.AddApplicationServices();

            // 建立服務提供者
            ServiceProvider = services.BuildServiceProvider();

            // 防止系統休眠
            var powerService = ServiceProvider.GetRequiredService<ISystemPowerService>();
            powerService.PreventSleep();

            // 從 DI 容器解析並顯示主窗口
            var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }

        private void InitializeRegistry()
        {
            try
            {
                // Ensure current registry path exists
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(GlobalConstants.RegistryPath))
                {
                    // Just create/open it to ensure it exists
                }

                // Cleanup old registry paths
                using (var softwareKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software", true))
                {
                    if (softwareKey != null)
                    {
                        var subKeyNames = softwareKey.GetSubKeyNames();
                        foreach (var name in subKeyNames)
                        {
                            if (name.Contains("GmtTestTool") && 
                                !name.Equals(GlobalConstants.RegistryAppName, StringComparison.OrdinalIgnoreCase))
                            {
                                try
                                {
                                    softwareKey.DeleteSubKeyTree(name);
                                }
                                catch
                                {
                                    // Ignore errors during cleanup
                                }
                            }
                        }
                    }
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
            // 恢復系統休眠設定
            if (ServiceProvider != null)
            {
                var powerService = ServiceProvider.GetService<ISystemPowerService>();
                powerService?.RestoreSleep();
            }

            // 釋放 Mutex
            if (_mutex != null)
            {
                _mutex.ReleaseMutex();
                _mutex.Dispose();
            }

            // 釋放 DI 容器資源
            if (ServiceProvider is IDisposable disposable)
            {
                disposable.Dispose();
            }

            base.OnExit(e);
        }
    }
}
