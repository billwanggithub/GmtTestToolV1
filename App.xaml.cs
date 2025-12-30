using System.Windows;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using GmtTestTool.Services;
using GmtTestTool.Views;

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
                MessageBox.Show("應用程式已經在執行中！", "GmtTestTool", MessageBoxButton.OK, MessageBoxImage.Information);
                Application.Current.Shutdown();
                return;
            }

            base.OnStartup(e);

            // 建立 DI 容器
            var services = new ServiceCollection();

            // 註冊所有應用服務（使用擴展方法）
            services.AddApplicationServices();

            // 建立服務提供者
            ServiceProvider = services.BuildServiceProvider();

            // 從 DI 容器解析並顯示主窗口
            var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }

        /// <summary>
        /// 應用程式退出時清理資源
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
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
