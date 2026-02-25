using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// GPIO 硬體服務實作（整合真實硬體）
    /// </summary>
    /// <remarks>
    /// 注意：此服務目前未在 DI 容器中註冊。
    /// GXXXX 系列直接使用 GpioPinViewModel + IMcuService，
    /// 此類別保留供未來需要獨立 GPIO 服務層的場景使用。
    /// </remarks>
    public class GpioHardwareService : IGpioHardwareService
    {
        private readonly ILogger _logger;
        private readonly IMcuService _mcuService;

        public GpioHardwareService(ILogger logger, IMcuService mcuService)
        {
            _logger = logger;
            _mcuService = mcuService;
        }

        /// <summary>
        /// 設定 GPIO 腳位值
        /// </summary>
        public async Task<bool> SetGpioPinAsync(int port, int pin, int value)
        {
            try
            {
                _logger.Information($"[GPIO Set] P{GpioModel.PortMap[port]}{pin} = {value}");
                
                // 使用真實的硬體服務
                await _mcuService.SetGpioPinAsync(port, pin, value);
                
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error($"[GPIO Set] Failed: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 讀取 GPIO 腳位狀態
        /// </summary>
        public async Task<bool?> ReadGpioPinAsync(int port, int pin)
        {
            try
            {
                _logger.Information($"[GPIO Read] P{GpioModel.PortMap[port]}{pin}");
                
                // 使用真實的硬體服務
                bool? result = await _mcuService.ReadGpioPinAsync(port, pin);
                
                _logger.Debug($"[GPIO Read] Result: {result}");
                return result;
            }
            catch (Exception ex)
            {
                _logger.Error($"[GPIO Read] Failed: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 設定 GPIO 模式
        /// </summary>
        public async Task SetGpioModeAsync(int port, int pin, int mode, int value)
        {
            try
            {
                string modeName = mode < GpioModel.ModeMap.Length ? GpioModel.ModeMap[mode] : $"Mode {mode}";
                _logger.Information($"[GPIO Mode] P{GpioModel.PortMap[port]}{pin} = {modeName} (Initial: {value})");
                
                // 使用真實的硬體服務
                await _mcuService.SetGpioModeAsync(port, pin, mode, value);
            }
            catch (Exception ex)
            {
                _logger.Error($"[GPIO Mode] Failed: {ex.Message}");
            }
        }

        /// <summary>
        /// 切換 GPIO 腳位狀態
        /// </summary>
        public async Task ToggleGpioPinAsync(int port, int pin)
        {
            try
            {
                _logger.Information($"[GPIO Toggle] P{GpioModel.PortMap[port]}{pin}");
                await _mcuService.ToggleGpioPinAsync(port, pin);
            }
            catch (Exception ex)
            {
                _logger.Error($"[GPIO Toggle] Failed: {ex.Message}");
            }
        }

        /// <summary>
        /// 設定整個 GPIO Port 的 LSB 8-bit 值
        /// </summary>
        public async Task SetGpioPortAsync(int port, byte value)
        {
            try
            {
                _logger.Information($"[GPIO SetPort] P{GpioModel.PortMap[port]} = 0x{value:X2}");
                await _mcuService.SetGpioPortAsync(port, value);
            }
            catch (Exception ex)
            {
                _logger.Error($"[GPIO SetPort] Failed: {ex.Message}");
            }
        }

        /// <summary>
        /// 批次初始化 GPIO 配置
        /// </summary>
        public async Task InitializeAsync(IEnumerable<GpioModel> gpios)
        {
            _logger.Information("Initializing GPIO pins...");
            
            foreach (var gpio in gpios)
            {
                if (gpio.Mode.HasValue)
                {
                    int initialValue = gpio.Value == true ? 1 : 0;
                    await SetGpioModeAsync(gpio.Port, gpio.Pin, gpio.Mode.Value, initialValue);
                }
            }
            
            _logger.Information("GPIO initialization completed");
        }
    }
}
