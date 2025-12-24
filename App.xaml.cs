using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using WpfApp1.Services;
using WpfApp1.Views;

namespace WpfApp1
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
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

            // 建立 DI 容器
            var services = new ServiceCollection();

            // 註冊所有應用服務（使用擴展方法）
            services.AddApplicationServices();

            // 建立服務提供者
            ServiceProvider = services.BuildServiceProvider();

            // 設定靜態 Logger 橋接器（讓 Model 可以存取日誌服務）
            var loggerService = ServiceProvider.GetRequiredService<ILogger>();
            Logger.SetLoggerService(loggerService);

            // 從 DI 容器解析並顯示主窗口
            var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }

        /// <summary>
        /// 應用程式退出時清理資源
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
            // 釋放 DI 容器資源
            if (ServiceProvider is IDisposable disposable)
            {
                disposable.Dispose();
            }

            base.OnExit(e);
        }
    }
}
