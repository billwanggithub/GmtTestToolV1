using System.Threading;
using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// 硬體初始化服務介面
    /// 定義設備連接後的自動初始化序列
    /// </summary>
    public interface IHardwareInitializationService
    {
        /// <summary>
        /// 執行完整的硬體初始化序列
        /// 順序：GPIO 初始化 → I2C 初始化 → PWM TIMER 0 初始化
        /// </summary>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>是否全部初始化成功</returns>
        Task<bool> InitializeHardwareAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 初始化 GPIO（設定所有 GPIO 模式）
        /// </summary>
        Task<bool> InitializeGpioAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 初始化 I2C（設定 I2C 參數）
        /// </summary>
        Task<bool> InitializeI2cAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 初始化 PWM TIMER 0（設定預設頻率和佔空比）
        /// </summary>
        Task<bool> InitializePwmTimer0Async(CancellationToken cancellationToken = default);
    }
}
