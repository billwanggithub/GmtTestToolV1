using Microsoft.Extensions.DependencyInjection;
using GmtTestTool.ViewModels;
using GmtTestTool.Views;
using GmtTestTool.Models;
using GmtTestTool.Interfaces;
using GmtTestTool.Services.Infrastructure;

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

        // 註冊 Registry 快取服務 (Singleton)
        services.AddSingleton<IRegistryCacheService, RegistryCacheService>();

        // 註冊語言服務 (Singleton - 全應用唯一)
        services.AddSingleton<GmtTestTool.Services.Interfaces.ILanguageService, LanguageService>();

        // 註冊解析器服務（Singleton - 輕量級無狀態服務）
        services.AddSingleton<JsonParser>();

        // 註冊數據抽取優化服務
        services.AddSingleton<GmtTestTool.Services.Interfaces.IDecimationService, GmtTestTool.Services.Data.MinMaxDecimationService>();

        // 註冊 USB 裝置管理器（Singleton - 全應用唯一）
        services.AddSingleton<UsbDeviceManager>();

        // 註冊 UART 通道鎖（Singleton - MxxxxProtocolService 和 UartOverHidService 共用）
        services.AddSingleton<UartChannelLock>();

        // 註冊傳輸層（Transient - 依賴 UsbDeviceManager）
        services.AddTransient<ITransportLayer, UsbHidTransport>();
        services.AddTransient<UsbCdcTransport>();

        // 註冊 I2C 協議服務 (Transient)
        services.AddTransient<II2cService, I2cOverHidService>();

        // 註冊 UART 協議服務 (Transient)
        services.AddTransient<IUartProtocolService, UartOverHidService>();
        services.AddTransient<UartOverCdcService>();

        // 註冊統一硬體控制服務 (Singleton)
        // NOTE: HardwareControlService 代表實際硬體存取層，應在整個應用程序中保持單一實例，
        // 避免因多個 scope/單例相互解析而產生多次初始化（例如在單例服務中注入時）
        services.AddSingleton<IHardwareControlService, HardwareControlService>();

        // 映射舊有介面到統一實例（Singleton 映射）
        services.AddSingleton<IMcuService>(sp => sp.GetRequiredService<IHardwareControlService>());
        services.AddSingleton<IPwmService>(sp => sp.GetRequiredService<IHardwareControlService>());

        // 註冊 GPIO 硬體服務 (Singleton)
        // NOTE: 目前未使用，保留供未來擴展
        // GXXXX 系列使用 GpioPinViewModel + IMcuService 架構
        // services.AddSingleton<GmtTestTool.Services.Interfaces.IGpioHardwareService, GmtTestTool.Services.GpioHardwareService>();

        // 註冊晶片定義載入器
        services.AddSingleton<GmtTestTool.Services.Data.ChipDefinitionLoader>();
        
        // 註冊晶片定義快取服務 (Singleton - 確保 RegisterModel 在多視窗間共享)
        services.AddSingleton<GmtTestTool.Services.Data.ChipModelCacheService>();

        // 註冊韌體更新服務 (Singleton - 全應用唯一)
        services.AddSingleton<IFirmwareUpdateService, FirmwareUpdateService>();

        // 註冊配置服務（Singleton - OPT-6: 配置整合）
        services.AddSingleton<I2cConfigService>();
        services.AddSingleton<UartConfigService>();
        services.AddSingleton<PwmConfigService>();
        services.AddSingleton<IMxxxxConfigService, MxxxxConfigService>();
        services.AddSingleton<ConfigurationManager>();

        // 註冊使用者偏好設定服務（Singleton - 管理 USB 連接、韌體版本、晶片配置等持久化設定）
        // 注意：視窗位置持久化已移除，改為固定位置策略
        services.AddSingleton<UserPreferencesService>();

        // 註冊操作模式服務 (Singleton - 全域存取)
        services.AddSingleton<IOperationModeService, OperationModeService>();

        // 註冊系統電源管理服務（Singleton - 用於防止系統休眠）
        services.AddSingleton<ISystemPowerService, SystemPowerService>();

        // 註冊硬體初始化服務（Singleton - 統一管理硬體啟動序列）
        services.AddSingleton<IHardwareInitializationService, HardwareInitializationService>();

        // 註冊 Phase 1 簡化輔助服務 (Singleton - 輕量級無狀態工具類別)
        services.AddSingleton<GmtTestTool.Helpers.RegisterTreeFilter>();
        services.AddSingleton<GmtTestTool.Helpers.I2cAddressResolver>();
        services.AddSingleton<JsonExportService>();

        // 註冊 Phase 2 批次操作服務 (Singleton - 無狀態批次處理引擎)
        services.AddSingleton<RegisterBatchOperationService>();

        // 註冊 Phase 3 工具輔助服務 (Singleton - CRC 計算和格式化工具)
        services.AddSingleton<GmtTestTool.Helpers.RegisterViewHelper>();

        // 註冊快照服務 (Singleton)
        services.AddSingleton<GmtTestTool.Services.Interfaces.ISnapshotService, GmtTestTool.Services.Data.SnapshotService>();
        services.AddSingleton<GmtTestTool.Services.Interfaces.IChipSnapshotService, GmtTestTool.Services.Data.ChipSnapshotService>();
        services.AddSingleton<GmtTestTool.Services.Interfaces.ICsvSnapshotService, GmtTestTool.Services.Data.CsvSnapshotService>();

        // 註冊全域晶片狀態服務 (Singleton)
        services.AddSingleton<GmtTestTool.Services.Interfaces.IChipStateService, GmtTestTool.Services.Data.ChipStateService>();

        // 註冊繪圖服務 (Singleton - 全局繪圖 API)
        services.AddSingleton<GmtTestTool.Services.Interfaces.IPlotService, GmtTestTool.Services.Data.PlotService>();
        services.AddSingleton<CommunityToolkit.Mvvm.Messaging.IMessenger>(CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default);

        // 註冊佈局序列化服務 (Singleton)
        services.AddSingleton<GmtTestTool.Services.Infrastructure.LayoutSerializationService>();

        // 註冊 Python 腳本服務 (Singleton)
        services.AddSingleton<IPythonService, GmtTestTool.Services.Infrastructure.IronPythonService>();

        // 註冊 ViewModels（Singleton - UI 組件唯一）
        services.AddTransient<RegisterViewViewModel>();  // 暫存器檢視器 ViewModel (Transient for multi-window support)
        services.AddTransient<IRegisterViewViewModel>(sp => sp.GetRequiredService<RegisterViewViewModel>()); // Map interface to concrete implementation
        services.AddSingleton<ConsoleViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<ChipsEditorViewModel>();
        services.AddSingleton<UsbConnectionViewModel>();  // USB 連線管理 ViewModel
        services.AddSingleton<RegisterTestViewModel>(); // 測試視窗 ViewModel
        services.AddSingleton<RegisterAccessDemoViewModel>(); // 程式化存取示範 ViewModel

        // 註冊 ViewModels（Transient - 每次建立新實例）
        services.AddTransient<ProgressViewModel>();  // 進度視窗 ViewModel
        services.AddTransient<I2cTestViewModel>();  // I2C 測試 ViewModel
        services.AddTransient<HidTestViewModel>();  // HID 測試 ViewModel
                services.AddTransient<UartTestViewModel>(); // UART 測試 ViewModel
                services.AddTransient<UartCdcViewModel>(); // UART CDC 測試 ViewModel
                services.AddSingleton<PwmTestViewModel>(); // PWM 測試 ViewModel (Singleton - shared between PwmTestWindow & CaptureTestWindow)
                services.AddTransient<CaptureTestViewModel>(); // Capture 測試 ViewModel
        
                    services.AddSingleton<GpioTestViewModel>(); // GPIO 測試 ViewModel (Singleton - shared pin state)
                    services.AddTransient<TaggedFieldsViewModel>(); // 欄位監控 ViewModel (用於 TaggedFieldsDemoViewModel)
                            services.AddTransient<TaggedFieldsDemoViewModel>(); // Demo 視窗 ViewModel
                            services.AddTransient<FirmwareUpdateViewModel>(); // 韌體更新 ViewModel
                            services.AddSingleton<PlotViewModel>(); // Plot Module ViewModel (Singleton for API consistency)
                            services.AddTransient<PlotTestViewModel>(); // Plot Module Test ViewModel
                            services.AddTransient<PlotApiDemoViewModel>(); // Plot API Demo ViewModel
                            services.AddTransient<PlotBatchUpdateDemoViewModel>(); // Plot Batch Update Demo ViewModel
                            
                            // 註冊 View
                            services.AddTransient<MainWindow>();                                services.AddTransient<ProgressWindow>();
                                services.AddTransient<ConsoleWindow>();                    services.AddTransient<ChipsEditorWindow>();
                    services.AddTransient<UsbConnectionWindow>();
                    services.AddTransient<I2cTestWindow>();  // I2C 測試視窗
                    services.AddTransient<HidTestWindow>();  // HID 測試視窗
                    services.AddTransient<UartTestWindow>();  // UART 測試視窗
                    services.AddTransient<UartCdcWindow>();  // UART CDC 測試視窗
                    services.AddTransient<PwmTestWindow>();  // PWM 測試視窗
                    services.AddTransient<CaptureTestWindow>();  // Capture 測試視窗
                    services.AddTransient<GpioTestWindow>();  // GPIO 測試視窗
                    services.AddTransient<GpioControlWindow>();  // GPIO 控制面板視窗 (GXXXX)
                    services.AddTransient<RegisterTestWindow>(); // 註冊測試視窗
                    services.AddTransient<RegisterViewWindow>(); // 暫存器檢視器視窗
                    services.AddTransient<RegisterAccessDemoWindow>(); // 程式化存取示範視窗        services.AddTransient<TaggedFieldsDemoWindow>(); // Tagged Fields Demo 視窗
        services.AddTransient<FirmwareUpdateWindow>(); // 韌體更新視窗
        services.AddTransient<PlotTestWindow>(); // Plot Module Test 視窗
        services.AddTransient<RpmPlotWindow>(); // RPM 繪圖視窗 (MXXXX Online Mode)
        services.AddTransient<M8322caViewModel>(); // M8322CA 專用 ViewModel
        services.AddTransient<M8322bbViewModel>(); // M8322BB 專用 ViewModel
        services.AddTransient<M8322bcViewModel>(); // M8322BC 專用 ViewModel
        services.AddTransient<M8421aaViewModel>(); // M8421AA 專用 ViewModel
        services.AddTransient<M8421baViewModel>(); // M8421BA 專用 ViewModel
        services.AddTransient<M8314aaViewModel>(); // M8314AA 專用 ViewModel
        services.AddTransient<M8160aaViewModel>(); // M8160AA 專用 ViewModel
        services.AddTransient<UartHidApiTestViewModel>(); // UART HID API 測試 ViewModel
        services.AddTransient<M8322caTestWindow>(); // M8322CA 專用測試視窗
        services.AddTransient<UartHidApiTestWindow>(); // UART HID API 測試視窗
        services.AddTransient<UartHidApiTestUserControl>(); // UART HID API 測試 UserControl
        services.AddTransient<LayoutPreviewViewModel>(); // 佈局預覽 ViewModel

        services.AddTransient<MxxxxApiTestViewModel>(); // M8XXX API 測試 ViewModel
        services.AddTransient<MxxxxApiTestUserControl>(); // M8XXX API 測試 UserControl
        services.AddTransient<MxxxxApiTestWindow>(); // M8XXX API 測試視窗
        services.AddTransient<ProgrammingModeWindow>(); // PGM 模式視窗
        services.AddTransient<ProgrammingModeViewModel>(); // PGM 模式 ViewModel
        services.AddTransient<IMxxxxProtocolService, MxxxxProtocolService>(); // M8XXX 專屬協議服務
        services.AddTransient<ICaptureService, CaptureService>(); // Capture 服務（CAP:xxx 命令）
        services.AddSingleton<IMxxxxOperationService, MxxxxOperationService>(); // MXXXX 操作模式服務

        // 註冊系列 ViewModel
        // MxxxxViewModel 取代舊的 M8322ViewModel
        services.AddTransient<ViewModels.Families.MxxxxViewModel>();
        
        // 註冊 G-Series ViewModels
        services.AddTransient<ViewModels.Families.GxxxxViewModel>();
        services.AddTransient<ViewModels.G8201ViewModel>();
        services.AddTransient<ViewModels.G8202lViewModel>();
        services.AddTransient<ViewModels.G8202pViewModel>();
        services.AddTransient<ViewModels.G8203ViewModel>();
        services.AddTransient<ViewModels.PatternGeneratorViewModel>();
        
        services.AddTransient<ViewModels.Families.GenericChipFamilyViewModel>();
        services.AddTransient<ViewModels.Chips.GenericSpecificChipViewModel>();

        return services;
    }
}