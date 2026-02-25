using GmtTestTool.Models;

namespace GmtTestTool.Services.Interfaces
{
    /// <summary>
    /// GPIO 硬體服務介面
    /// </summary>
    /// <remarks>
    /// 提供 GPIO 硬體操作的抽象層，支援：
    /// - 設定 GPIO 模式（輸入/輸出）
    /// - 讀取 GPIO 腳位狀態
    /// - 寫入 GPIO 腳位值
    /// - 批次初始化 GPIO 配置
    /// 
    /// 注意：此服務目前未在 DI 容器中註冊。
    /// GXXXX 系列使用 GpioPinViewModel + IMcuService 的統一架構。
    /// 保留此介面供未來需要獨立 GPIO 服務層的場景使用。
    /// </remarks>
    public interface IGpioHardwareService
    {
        /// <summary>
        /// 設定 GPIO 腳位值
        /// </summary>
        /// <param name="port">Port 編號 (0=PA, 1=PB, ...)</param>
        /// <param name="pin">Pin 編號 (0-15)</param>
        /// <param name="value">0=LOW, 1=HIGH</param>
        /// <returns>是否成功</returns>
        Task<bool> SetGpioPinAsync(int port, int pin, int value);

        /// <summary>
        /// 讀取 GPIO 腳位狀態
        /// </summary>
        /// <param name="port">Port 編號</param>
        /// <param name="pin">Pin 編號</param>
        /// <returns>null=失敗, false=LOW, true=HIGH</returns>
        Task<bool?> ReadGpioPinAsync(int port, int pin);

        /// <summary>
        /// 設定 GPIO 模式
        /// </summary>
        /// <param name="port">Port 編號</param>
        /// <param name="pin">Pin 編號</param>
        /// <param name="mode">模式 (0=Input Floating, 1=Input Pull-Up, 2=Input Pull-Down, 3=Output Push-Pull, ...)</param>
        /// <param name="value">初始值 (0=LOW, 1=HIGH)</param>
        Task SetGpioModeAsync(int port, int pin, int mode, int value);

        /// <summary>
        /// 切換 GPIO 腳位狀態
        /// </summary>
        /// <param name="port">Port 編號 (0=PA, 1=PB, ...)</param>
        /// <param name="pin">Pin 編號 (0-15)</param>
        Task ToggleGpioPinAsync(int port, int pin);

        /// <summary>
        /// 設定整個 GPIO Port 的 LSB 8-bit 值
        /// </summary>
        /// <param name="port">Port 編號 (0=PA, 1=PB, ...)</param>
        /// <param name="value">8-bit 值</param>
        Task SetGpioPortAsync(int port, byte value);

        /// <summary>
        /// 批次初始化 GPIO 配置
        /// </summary>
        /// <param name="gpios">GPIO 集合</param>
        Task InitializeAsync(IEnumerable<GpioModel> gpios);
    }
}
