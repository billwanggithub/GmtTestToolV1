using System.Collections.Generic;

namespace GmtTestTool.Services
{
    /// <summary>
    /// PWM 服務介面
    /// 提供對所有可用 PWM 實例的存取
    /// </summary>
    public interface IPwmService
    {
        /// <summary>
        /// 取得所有可用的 PWM 實例
        /// </summary>
        IEnumerable<IPwm> Pwms { get; }
    }
}
