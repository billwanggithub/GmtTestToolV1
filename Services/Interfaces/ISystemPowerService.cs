namespace GmtTestTool.Services;

/// <summary>
/// 系統電源管理服務介面
/// 用於控制系統休眠和螢幕保護程式行為
/// </summary>
public interface ISystemPowerService
{
    /// <summary>
    /// 防止系統進入睡眠模式或啟動螢幕保護程式
    /// </summary>
    void PreventSleep();

    /// <summary>
    /// 恢復系統正常的睡眠和螢幕保護程式行為
    /// </summary>
    void RestoreSleep();
}
