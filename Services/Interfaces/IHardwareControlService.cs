using GmtTestTool.Models;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 統一硬體控制服務介面
    /// 整合 MCU 直接控制（GPIO, Memory...）與 PWM 管理功能
    /// </summary>
    public interface IHardwareControlService : IMcuService, IPwmService
    {
        /// <summary>
        /// 創建特定協議的硬體服務實例
        /// </summary>
        /// <param name="protocol">協議類型 (UART, I2C, USB_HID)</param>
        /// <param name="useMock">是否使用 Mock 服務</param>
        /// <param name="deviceAddress">設備地址（用於 I2C）</param>
        /// <returns>硬體服務實例</returns>
        IHardwareInterface CreateProtocolService(
            ProtocolType protocol,
            bool useMock = true,
            string? deviceAddress = null);
    }
}
