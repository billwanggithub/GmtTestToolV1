using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services.Interfaces;
using Newtonsoft.Json;
using Serilog;

namespace GmtTestTool.Models
{
    /// <summary>
    /// GPIO 模型類別
    /// </summary>
    public partial class GpioModel : GpioBase
    {
        [JsonIgnore]
        public string[] ModeTable { get; } = ModeMap;

        /// <summary>
        /// GPIO 硬體服務 (可選注入，用於支援實際硬體操作)
        /// </summary>
        /// <remarks>
        /// 注意：目前未使用此靜態屬性。
        /// GXXXX 系列使用 GpioPinViewModel（依賴注入 IMcuService）。
        /// 保留此屬性供未來需要在 GpioModel 層面整合硬體服務的場景使用。
        /// </remarks>
        [JsonIgnore]
        public static IGpioHardwareService? HardwareService { get; set; }

        /// <summary>
        /// 寫入 GPIO 指令
        /// </summary>
        [RelayCommand]
        private async Task WriteGpioAsync(object? parameter)
        {
            await WriteAsync();
        }

        /// <summary>
        /// 讀取 GPIO 指令
        /// </summary>
        [RelayCommand]
        private async Task ReadGpioAsync(object? parameter)
        {
            Value = await ReadAsync(this);
        }

        /// <summary>
        /// 寫入 GPIO 值
        /// </summary>
        public async Task WriteAsync(bool? value = null)
        {
            await WriteAsyncStatic(this, value);
        }

        // ===== 靜態屬性 =====
        public static bool IsEnableLog { get; set; } = false;
        public static bool IsInitialized { get; set; } = false;
        public static string[] PortMap { get; } = new[] { "PA", "PB", "PC", "PD", "PE", "PF", "PG", "PH" };
        public static string[] ModeMap { get; } = new[] { 
            "Input Floating", 
            "Input Pull-Up", 
            "Input Pull-Down", 
            "Output Push-Pull", 
            "Output Open-Drain",
            "AF Push-Pull",
            "AF Open-Drain"
        };

        // ===== 預定義 GPIO 配置 =====
        
        /// <summary>
        /// STM32F411CE 標準 GPIO 配置
        /// </summary>
        public static GpioModel[] Gpios_STM32F411CE => new GpioModel[]
        {
            new() { Port = 1, Pin = 12, Mode = 3, Value = false, Name = "NSS" },
            new() { Port = 1, Pin = 13, Mode = 3, Value = false, Name = "SCK" },
            new() { Port = 1, Pin = 14, Mode = 3, Value = false, Name = "MISO" },
            new() { Port = 1, Pin = 15, Mode = 3, Value = false, Name = "MOSI" },
            
            new() { Port = 0, Pin = 6, Mode = 3, Value = false, Name = "PA6" },
            new() { Port = 2, Pin = 15, Mode = 3, Value = false, Name = "PC15" },
            new() { Port = 1, Pin = 9, Mode = 3, Value = false, Name = "BUZZER" },
            new() { Port = 0, Pin = 7, Mode = 3, Value = false, Name = "TRIGGER" },
            
            new() { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "ENA" },
            new() { Port = 1, Pin = 2, Mode = 3, Value = false, Name = "EN_PWR" },
            new() { Port = 1, Pin = 0, Mode = 3, Value = false, Name = "EN_HV" },
            new() { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "RELAY" },
            
            new() { Port = 1, Pin = 5, Mode = 3, Value = false, Name = "TXINV" },
            new() { Port = 1, Pin = 4, Mode = 3, Value = false, Name = "RXINV" },
            new() { Port = 2, Pin = 14, Mode = 3, Value = false, Name = "LEDG" },
            new() { Port = 1, Pin = 10, Mode = 3, Value = false, Name = "LEDR" },
        };

        /// <summary>
        /// STM32H723VG GPIO 配置
        /// </summary>
        public static GpioModel[] Gpios_STM32H723VG => new GpioModel[]
        {
            // Port D output pins
            new() { Port = 3, Pin = 0, Mode = 3, Value = false, Name = "PD0" },
            new() { Port = 3, Pin = 1, Mode = 3, Value = false, Name = "PD1" },
            new() { Port = 3, Pin = 2, Mode = 3, Value = false, Name = "PD2" },
            new() { Port = 3, Pin = 3, Mode = 3, Value = false, Name = "PD3" },
            new() { Port = 3, Pin = 4, Mode = 3, Value = false, Name = "PD4" },
            new() { Port = 3, Pin = 5, Mode = 3, Value = false, Name = "PD5" },
            new() { Port = 3, Pin = 6, Mode = 3, Value = false, Name = "PD6" },
            new() { Port = 3, Pin = 7, Mode = 3, Value = false, Name = "PD7" },
            new() { Port = 3, Pin = 8, Mode = 3, Value = false, Name = "PD8" },
            new() { Port = 3, Pin = 9, Mode = 3, Value = false, Name = "PD9" },
            new() { Port = 3, Pin = 10, Mode = 3, Value = false, Name = "PD10" },
            new() { Port = 3, Pin = 11, Mode = 3, Value = false, Name = "PD11" },
            new() { Port = 3, Pin = 12, Mode = 3, Value = false, Name = "PD12" },
            new() { Port = 3, Pin = 13, Mode = 3, Value = false, Name = "PD13" },
            new() { Port = 3, Pin = 14, Mode = 3, Value = false, Name = "PD14" },
            new() { Port = 3, Pin = 15, Mode = 3, Value = false, Name = "PD15" },
            
            // Port B input pins
            new() { Port = 1, Pin = 0, Mode = 0, Value = null, Name = "PB0" },
            new() { Port = 1, Pin = 1, Mode = 0, Value = null, Name = "PB1" },
            new() { Port = 1, Pin = 2, Mode = 0, Value = null, Name = "PB2" },
            new() { Port = 1, Pin = 3, Mode = 0, Value = null, Name = "PB3" },
            new() { Port = 1, Pin = 4, Mode = 0, Value = null, Name = "PB4" },
            new() { Port = 1, Pin = 5, Mode = 0, Value = null, Name = "PB5" },
            new() { Port = 1, Pin = 6, Mode = 0, Value = null, Name = "PB6" },
            new() { Port = 1, Pin = 7, Mode = 0, Value = null, Name = "PB7" },
            new() { Port = 1, Pin = 8, Mode = 0, Value = null, Name = "PB8" },
            new() { Port = 1, Pin = 9, Mode = 0, Value = null, Name = "PB9" },
            new() { Port = 1, Pin = 10, Mode = 0, Value = null, Name = "PB10" },
            new() { Port = 1, Pin = 11, Mode = 0, Value = null, Name = "PB11" },
            new() { Port = 1, Pin = 12, Mode = 0, Value = null, Name = "PB12" },
            new() { Port = 1, Pin = 13, Mode = 0, Value = null, Name = "PB13" },
            new() { Port = 1, Pin = 14, Mode = 0, Value = null, Name = "PB14" },
            new() { Port = 1, Pin = 15, Mode = 0, Value = null, Name = "PB15" },
        };

        /// <summary>
        /// STM32F411CE G8200 專用 GPIO 配置
        /// </summary>
        public static GpioModel[] Gpios_G8200 => new GpioModel[]
        {
            new() { Port = 1, Pin = 12, Mode = 3, Value = false, Name = "PB12" },
            new() { Port = 1, Pin = 13, Mode = 3, Value = false, Name = "PB13" },
            new() { Port = 1, Pin = 14, Mode = 3, Value = false, Name = "PB14" },
            new() { Port = 1, Pin = 15, Mode = 3, Value = false, Name = "PB15" },
            
            new() { Port = 0, Pin = 8, Mode = 3, Value = false, Name = "PA8" },
            new() { Port = 0, Pin = 6, Mode = 3, Value = false, Name = "PA6" },
            new() { Port = 0, Pin = 7, Mode = 3, Value = false, Name = "PA7" },
            new() { Port = 1, Pin = 4, Mode = 3, Value = false, Name = "PB4" },
            
            new() { Port = 0, Pin = 2, Mode = 3, Value = false, Name = "PA2" },
            new() { Port = 0, Pin = 3, Mode = 3, Value = false, Name = "PA3" },
            new() { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "ENA" },
            new() { Port = 1, Pin = 2, Mode = 3, Value = false, Name = "EN_PWR" },
            
            new() { Port = 1, Pin = 0, Mode = 3, Value = false, Name = "EN_HV" },
            new() { Port = 0, Pin = 4, Mode = 3, Value = false, Name = "RELAY" },
            new() { Port = 1, Pin = 9, Mode = 3, Value = false, Name = "BUZZER" },
            new() { Port = 1, Pin = 5, Mode = 3, Value = false, Name = "TXINV" },
            
            new() { Port = 1, Pin = 4, Mode = 3, Value = false, Name = "RXINV" },
            new() { Port = 2, Pin = 14, Mode = 3, Value = false, Name = "LEDG" },
            new() { Port = 1, Pin = 10, Mode = 3, Value = false, Name = "LEDR" },
        };

        // ===== 硬體操作方法 (目前為 Stub 實作) =====
        
        /// <summary>
        /// 寫入 GPIO 腳位 (靜態方法)
        /// </summary>
        /// <remarks>
        /// 需要先設定 GpioModel.HardwareService 才能執行實際硬體操作
        /// </remarks>
        public static async Task<bool> WriteAsyncStatic(GpioBase? gpio, bool? value = null)
        {
            if (gpio is null)
                return false;
            if (gpio.Value is null && value is null)
                return false;
            if (gpio.Mode < 3)
            {
                Log.Warning("Cannot write to input GPIO: {PinName}", gpio.PinName);
                return false;
            }

            gpio.Value = value ?? gpio.Value;
            
            // 整合硬體服務（如果已注入）
            if (HardwareService != null && gpio.Value.HasValue)
            {
                try
                {
                    await HardwareService.SetGpioPinAsync(gpio.Port, gpio.Pin, gpio.Value.Value ? 1 : 0);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to write GPIO {PinName}", gpio.PinName);
                    return false;
                }
            }
            
            if (IsEnableLog)
            {
                Log.Information("[GPIO Write] {PinName} {Name}: {Value}", gpio.PinName, gpio.Name, gpio.Value);
            }
            
            return true;
        }

        /// <summary>
        /// 讀取 GPIO 腳位值
        /// </summary>
        public static async Task<bool?> ReadAsync(GpioBase? gpio)
        {
            if (gpio is null)
                return null;

            bool? oldValue = gpio.Value;
            
            // 整合硬體服務（如果已注入）
            if (HardwareService != null)
            {
                try
                {
                    gpio.Value = await HardwareService.ReadGpioPinAsync(gpio.Port, gpio.Pin);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to read GPIO {PinName}", gpio.PinName);
                    return null;
                }
            }
            
            Log.Information("[GPIO Read] {PinName} {Name}: {Value} (was: {OldValue})", 
                gpio.PinName, gpio.Name, gpio.Value, oldValue);
            
            return gpio.Value;
        }

        /// <summary>
        /// 設定 GPIO 模式
        /// </summary>
        public static async Task SetModeAsync(GpioBase? gpio)
        {
            if (gpio is null)
                return;

            if (gpio.Mode == null)
            {
                return;
            }
            else if (gpio.Mode < 3)
            {
                Log.Information("Set GPIO {PinName} as {Mode}", 
                    PortMap[gpio.Port] + gpio.Pin, ModeMap[(int)gpio.Mode]);
            }
            else
            {
                gpio.Value ??= false;
                int value = (bool)gpio.Value ? 1 : 0;
                Log.Information("Set GPIO {PinName} as {Mode}: {Value}", 
                    PortMap[gpio.Port] + gpio.Pin, ModeMap[(int)gpio.Mode], value);
            }

            // 整合硬體服務（如果已注入）
            if (HardwareService != null)
            {
                try
                {
                    await HardwareService.SetGpioModeAsync(gpio.Port, gpio.Pin, (int)gpio.Mode, gpio.Value == true ? 1 : 0);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to set GPIO mode {PinName}", gpio.PinName);
                }
            }
        }

        /// <summary>
        /// 批次讀取所有 GPIO
        /// </summary>
        public static async Task ReadAllAsync(GpioBase[] gpios)
        {
            foreach (GpioModel gpio in gpios)
            {
                await ReadAsync(gpio);
            }
        }

        /// <summary>
        /// 批次寫入所有 GPIO
        /// </summary>
        public static async Task WriteAllAsync(GpioBase[] gpios)
        {
            foreach (GpioModel gpio in gpios)
            {
                await WriteAsyncStatic(gpio);
            }
        }

        /// <summary>
        /// 初始化所有 GPIO
        /// </summary>
        public static async Task InitAsync(GpioBase[] gpios)
        {
            Log.Information("Initializing GPIO pins...");

            foreach (GpioModel gpio in gpios)
            {
                await SetModeAsync(gpio);
            }
            
            IsInitialized = true;
            Log.Information("GPIO initialization completed");
        }

        /// <summary>
        /// 根據 Port 和 Pin 查找 GPIO
        /// </summary>
        public static GpioModel? Get(GpioModel[] gpios, int port, int pin)
        {
            foreach (GpioModel gpio in gpios)
            {
                if (gpio.Port == port && gpio.Pin == pin)
                {
                    return gpio;
                }
            }
            return null;
        }

        // TODO: Load/Save 方法需要整合檔案對話框服務
    }
}
