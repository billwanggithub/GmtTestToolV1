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
        services.AddSingleton<RegisterViewViewModel>();  // 暫存器檢視器 ViewModel
        services.AddSingleton<ConsoleViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<ChipsEditorViewModel>();

        // 註冊 Windows（Transient - 按需創建）
        services.AddTransient<MainWindow>();
        services.AddTransient<ConsoleWindow>();
        services.AddTransient<ChipsEditorWindow>();
        services.AddTransient<RegisterViewWindow>();  // 獨立的暫存器檢視器窗口

        return services;
    }
}
