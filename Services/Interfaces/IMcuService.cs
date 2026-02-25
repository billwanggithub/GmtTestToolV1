using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// MCU 控制服務介面
    /// 負責處理所有與 MCU 相關的通訊協議（SCPI 命令封裝）
    /// </summary>
    public interface IMcuService
    {
        /// <summary>
        /// 設定 GPIO 腳位輸出
        /// </summary>
        /// <param name="port">Port Index (0=PA, 1=PB...)</param>
        /// <param name="pin">Pin Number</param>
        /// <param name="value">0 or 1</param>
        Task SetGpioPinAsync(int port, int pin, int value, CancellationToken cancellationToken = default);

        /// <summary>
        /// 讀取 GPIO 腳位輸入
        /// </summary>
        /// <returns>True if High, False if Low, Null if failed</returns>
        Task<bool?> ReadGpioPinAsync(int port, int pin, CancellationToken cancellationToken = default);

        /// <summary>
        /// 設定 GPIO 模式
        /// </summary>
        /// <param name="port">Port Index</param>
        /// <param name="pin">Pin Number</param>
        /// <param name="mode">Mode (0-6)</param>
        /// <param name="initialState">Initial State (0/1)</param>
        Task SetGpioModeAsync(int port, int pin, int mode, int initialState, CancellationToken cancellationToken = default);

        /// <summary>
        /// 設定整個 GPIO Port 的 LSB 8-bit 值
        /// </summary>
        /// <param name="port">Port Index (0=PA, 1=PB...)</param>
        /// <param name="value">8-bit 值</param>
        Task SetGpioPortAsync(int port, byte value, CancellationToken cancellationToken = default);

        /// <summary>
        /// 設定 GPIO 模式（舊版命令，mode 0-4）
        /// </summary>
        /// <param name="port">Port Index</param>
        /// <param name="pin">Pin Number</param>
        /// <param name="mode">Mode (0-4)</param>
        /// <param name="initialState">Initial State (0/1)</param>
        Task SetGpioModeLegacyAsync(int port, int pin, int mode, int initialState, CancellationToken cancellationToken = default);

        /// <summary>
        /// 切換 GPIO 腳位狀態
        /// </summary>
        /// <param name="port">Port Index (0=PA, 1=PB...)</param>
        /// <param name="pin">Pin Number</param>
        Task ToggleGpioPinAsync(int port, int pin, CancellationToken cancellationToken = default);

        /// <summary>
        /// 發送脈衝訊號 (射後不理)
        /// </summary>
        /// <param name="port">Port Index</param>
        /// <param name="pin">Pin Number</param>
        /// <param name="durationMs">脈衝寬度 (ms)</param>
        /// <param name="invert">反轉模式 (0=正常, 1=反轉)</param>
        Task TriggerPulseAsync(int port, int pin, int durationMs, int invert = 0, CancellationToken cancellationToken = default);

        /// <summary>
        /// ISP HV 控制
        /// </summary>
        /// <param name="mode">HV 模式值</param>
        Task SetIspHvAsync(int mode, CancellationToken cancellationToken = default);

        /// <summary>
        /// ISP PWR 控制
        /// </summary>
        /// <param name="mode">PWR 模式值</param>
        Task SetIspPwrAsync(int mode, CancellationToken cancellationToken = default);

        /// <summary>
        /// 初始化 PWM (發送 PWM:init 指令 - 完整版)
        /// </summary>
        /// <param name="index">PWM Index</param>
        /// <param name="channel">Channel Index</param>
        /// <param name="frequency">頻率 (Hz)</param>
        /// <param name="duty">佔空比 (0-100)</param>
        Task InitPwmAsync(int index, int channel, decimal frequency, decimal duty, CancellationToken cancellationToken = default);

        /// <summary>
        /// 初始化 PWM (發送 PWM:init 指令 - 簡易版，使用預設值)
        /// </summary>
        /// <param name="index">PWM Index</param>
        Task InitPwmAsync(int index, CancellationToken cancellationToken = default);

        /// <summary>
        /// 設定 PWM 輸出 (通用 Timer)
        /// </summary>
        /// <param name="index">PWM Index</param>
        /// <param name="channel">Channel Index</param>
        /// <param name="frequency">頻率 (Hz)</param>
        /// <param name="duty">佔空比 (0-100)</param>
        Task SetPwmAsync(int index, int channel, decimal frequency, decimal duty, CancellationToken cancellationToken = default);

        /// <summary>
        /// 設定繼電器
        /// </summary>
        Task SetRelayAsync(bool enable, CancellationToken cancellationToken = default);

        /// <summary>
        /// 重置 MCU
        /// </summary>
        Task ResetAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 寫入 MCU 記憶體緩衝區
        /// </summary>
        Task WriteMcuBufferAsync(byte[] data, uint startAddress, CancellationToken cancellationToken = default);

        /// <summary>
        /// 讀取 Flash 內容
        /// </summary>
        Task<byte[]> ReadFlashAsync(uint address, int length, CancellationToken cancellationToken = default);
    }
}
