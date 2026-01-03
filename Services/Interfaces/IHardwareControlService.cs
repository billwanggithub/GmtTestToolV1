namespace GmtTestTool.Services
{
    /// <summary>
    /// 統一硬體控制服務介面
    /// 整合 MCU 直接控制（GPIO, Memory...）與 PWM 管理功能
    /// </summary>
    public interface IHardwareControlService : IMcuService, IPwmService
    {
    }
}
