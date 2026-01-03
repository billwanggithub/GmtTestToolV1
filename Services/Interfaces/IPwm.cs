using System.Threading.Tasks;

namespace GmtTestTool.Services
{
    /// <summary>
    /// PWM 介面
    /// 定義不同類型 PWM 硬體（MCU Timer 或 Chip Register）的統一操作介面
    /// </summary>
    public interface IPwm
    {
        /// <summary>
        /// 顯示名稱
        /// </summary>
        string Name { get; set; }

        /// <summary>
        /// 通道索引
        /// </summary>
        int Channel { get; set; }

        /// <summary>
        /// 目前頻率 (Hz)
        /// </summary>
        decimal Frequency { get; set; }

        /// <summary>
        /// 目前佔空比 (0-100%)
        /// </summary>
        decimal Duty { get; set; }

        /// <summary>
        /// 是否反向輸出
        /// </summary>
        bool IsInverted { get; set; }

        /// <summary>
        /// 初始化 PWM 參數並輸出 (通常用於第一次啟動)
        /// </summary>
        Task InitializeAsync(decimal frequency, decimal duty, bool inverted = false);

        /// <summary>
        /// 設定 PWM 參數並輸出
        /// </summary>
        Task SetAsync(decimal frequency, decimal duty, bool inverted = false);

        /// <summary>
        /// 停止 PWM (Duty = 0)
        /// </summary>
        Task StopAsync();
    }
}
