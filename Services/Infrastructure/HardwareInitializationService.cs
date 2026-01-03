using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 硬體初始化服務實現
    /// 負責在 USB 設備連接後執行自動初始化序列
    /// </summary>
    public class HardwareInitializationService : IHardwareInitializationService
    {
        private readonly IMcuService _mcuService;
        private readonly UsbDeviceManager _usbDeviceManager;
        private readonly ILogger _logger;

        // GPIO 預設配置（來自 GpioTestViewModel）
        private readonly (int Port, int Pin, int Mode, int InitialState, string Name)[] _defaultGpios = new[]
        {
            (1, 12, 3, 0, "NSS"),      // PB12
            (1, 13, 3, 0, "SCK"),      // PB13
            (1, 14, 3, 0, "MISO"),     // PB14
            (1, 15, 3, 0, "MOSI"),     // PB15
            (0, 6, 3, 0, "PA6"),       // PA6
            (2, 15, 3, 0, "PC15"),     // PC15
            (1, 9, 3, 0, "BUZZER"),    // PB9
            (0, 7, 3, 0, "TRIGGER"),   // PA7
            (0, 4, 3, 0, "ENA"),       // PA4
            (1, 2, 3, 0, "EN_PWR"),    // PB2
            (1, 0, 3, 0, "EN_HV"),     // PB0
            (0, 4, 3, 0, "RELAY"),     // PA4 (重複，但保留原始配置)
            (1, 5, 3, 0, "TXINV"),     // PB5
            (1, 4, 3, 0, "RXINV"),     // PB4
            (2, 14, 3, 0, "LEDG"),     // PC14
            (1, 10, 3, 0, "LEDR"),     // PB10
        };

        public HardwareInitializationService(
            IMcuService mcuService,
            UsbDeviceManager usbDeviceManager,
            ILogger logger)
        {
            _mcuService = mcuService ?? throw new ArgumentNullException(nameof(mcuService));
            _usbDeviceManager = usbDeviceManager ?? throw new ArgumentNullException(nameof(usbDeviceManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 執行完整的硬體初始化序列
        /// 順序：GPIO 初始化 → I2C 初始化 → PWM TIMER 0 初始化
        /// </summary>
        public async Task<bool> InitializeHardwareAsync(CancellationToken cancellationToken = default)
        {
            if (!_usbDeviceManager.IsConnected)
            {
                _logger.Warning("硬體初始化失敗：USB 設備未連接");
                return false;
            }

            _logger.Information("開始執行硬體初始化序列...");

            try
            {
                // 步驟 1: 初始化 GPIO
                _logger.Information("步驟 1/3: 初始化 GPIO...");
                bool gpioSuccess = await InitializeGpioAsync(cancellationToken);
                if (!gpioSuccess)
                {
                    _logger.Warning("GPIO 初始化失敗，繼續執行後續步驟");
                }

                // 步驟 2: 初始化 I2C
                _logger.Information("步驟 2/3: 初始化 I2C...");
                bool i2cSuccess = await InitializeI2cAsync(cancellationToken);
                if (!i2cSuccess)
                {
                    _logger.Warning("I2C 初始化失敗，繼續執行後續步驟");
                }

                // 步驟 3: 初始化 PWM TIMER 0
                _logger.Information("步驟 3/3: 初始化 PWM TIMER 0...");
                bool pwmSuccess = await InitializePwmTimer0Async(cancellationToken);
                if (!pwmSuccess)
                {
                    _logger.Warning("PWM TIMER 0 初始化失敗");
                }

                bool allSuccess = gpioSuccess && i2cSuccess && pwmSuccess;
                if (allSuccess)
                {
                    _logger.Information("硬體初始化序列完成：全部成功 ✓");
                }
                else
                {
                    _logger.Warning($"硬體初始化序列完成：部分失敗 (GPIO:{gpioSuccess}, I2C:{i2cSuccess}, PWM:{pwmSuccess})");
                }

                return allSuccess;
            }
            catch (Exception ex)
            {
                _logger.Error($"硬體初始化序列發生錯誤：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 初始化 GPIO（設定所有 GPIO 模式）
        /// </summary>
        public async Task<bool> InitializeGpioAsync(CancellationToken cancellationToken = default)
        {
            if (!_usbDeviceManager.IsConnected)
            {
                _logger.Warning("GPIO 初始化失敗：USB 設備未連接");
                return false;
            }

            try
            {
                // 嘗試從 gpioconfig.json 載入配置
                string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "gpioconfig.json");
                bool loadedFromFile = false;
                System.Collections.Generic.List<GpioConfigDto>? gpioConfigs = null;

                if (File.Exists(configPath))
                {
                    try
                    {
                        string json = File.ReadAllText(configPath);
                        gpioConfigs = Newtonsoft.Json.JsonConvert.DeserializeObject<System.Collections.Generic.List<GpioConfigDto>?>(json);
                        
                        if (gpioConfigs != null && gpioConfigs.Count > 0)
                        {
                            loadedFromFile = true;
                            _logger.Information($"從設定檔載入 {gpioConfigs.Count} 個 GPIO 配置");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Warning($"讀取 GPIO 設定檔失敗: {ex.Message}，將使用預設值");
                    }
                }

                if (loadedFromFile && gpioConfigs != null)
                {
                    _logger.Debug($"開始初始化 {gpioConfigs.Count} 個 GPIO (來自設定檔)...");
                    foreach (var gpio in gpioConfigs)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        await _mcuService.SetGpioModeAsync(
                            gpio.Port,
                            gpio.Pin,
                            gpio.Mode,
                            gpio.Value ? 1 : 0,
                            cancellationToken);

                        _logger.Debug($"GPIO 初始化：{gpio.Name} (Port={gpio.Port}, Pin={gpio.Pin}, Mode={gpio.Mode})");
                    }
                }
                else
                {
                    _logger.Debug($"開始初始化 {_defaultGpios.Length} 個 GPIO (使用預設值)...");

                    foreach (var gpio in _defaultGpios)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        await _mcuService.SetGpioModeAsync(
                            gpio.Port,
                            gpio.Pin,
                            gpio.Mode,
                            gpio.InitialState,
                            cancellationToken);

                        _logger.Debug($"GPIO 初始化：{gpio.Name} (Port={gpio.Port}, Pin={gpio.Pin}, Mode={gpio.Mode})");
                    }
                }

                _logger.Information("GPIO 初始化完成");
                return true;
            }
            catch (OperationCanceledException)
            {
                _logger.Warning("GPIO 初始化被取消");
                return false;
            }
            catch (Exception ex)
            {
                _logger.Error($"GPIO 初始化失敗：{ex.Message}");
                return false;
            }
        }

        private class GpioConfigDto
        {
            public int Port { get; set; }
            public int Pin { get; set; }
            public int Mode { get; set; }
            public bool Value { get; set; }
            public string Name { get; set; } = "";
        }

        /// <summary>
        /// 初始化 I2C（設定 I2C 參數）
        /// </summary>
        public async Task<bool> InitializeI2cAsync(CancellationToken cancellationToken = default)
        {
            if (!_usbDeviceManager.IsConnected)
            {
                _logger.Warning("I2C 初始化失敗：USB 設備未連接");
                return false;
            }

            try
            {
                // I2C 參數由 I2cConfigService 管理，此處不需要額外初始化
                // 僅記錄日誌表示已準備好
                _logger.Information("I2C 初始化完成（參數由 I2cConfigService 管理）");

                // 可選：驗證 I2C 配置已載入
                await Task.CompletedTask;
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error($"I2C 初始化失敗：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 初始化 PWM TIMER 0（從 pwmconfig.json 讀取頻率和佔空比）
        /// </summary>
        public async Task<bool> InitializePwmTimer0Async(CancellationToken cancellationToken = default)
        {
            if (!_usbDeviceManager.IsConnected)
            {
                _logger.Warning("PWM TIMER 0 初始化失敗：USB 設備未連接");
                return false;
            }

            try
            {
                // 從 pwmconfig.json 載入配置
                string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "pwmconfig.json");
                PwmConfig pwmConfig = PwmConfig.LoadFromFile(configPath);

                decimal frequency = (decimal)pwmConfig.Frequency;
                decimal duty = (decimal)pwmConfig.Duty;

                _logger.Debug($"初始化 PWM TIMER 0（從 pwmconfig.json）：頻率={frequency}Hz, 佔空比={duty}%");

                await _mcuService.InitPwmAsync(
                    index: 0,
                    channel: 0,  // PWM TIMER 0 使用 channel 0
                    frequency: frequency,
                    duty: duty,
                    cancellationToken);

                _logger.Information($"PWM TIMER 0 初始化完成：{frequency}Hz, {duty}%");
                return true;
            }
            catch (OperationCanceledException)
            {
                _logger.Warning("PWM TIMER 0 初始化被取消");
                return false;
            }
            catch (Exception ex)
            {
                _logger.Error($"PWM TIMER 0 初始化失敗：{ex.Message}");
                return false;
            }
        }
    }
}
