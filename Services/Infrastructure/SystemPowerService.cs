using System.Runtime.InteropServices;

namespace GmtTestTool.Services;

/// <summary>
/// 系統電源管理服務實作
/// 使用 Windows API SetThreadExecutionState 控制電源狀態
/// </summary>
public class SystemPowerService : ISystemPowerService
{
    private readonly ILogger _logger;

    // Windows API 導入
    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern uint SetThreadExecutionState(uint esFlags);

    // 電源管理旗標
    private const uint ES_CONTINUOUS = 0x80000000;
    private const uint ES_SYSTEM_REQUIRED = 0x00000001;
    private const uint ES_DISPLAY_REQUIRED = 0x00000002;

    public SystemPowerService(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 防止系統進入睡眠模式或啟動螢幕保護程式
    /// 設置 ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED | ES_CONTINUOUS
    /// </summary>
    public void PreventSleep()
    {
        try
        {
            // 避免啟動時死鎖：不在平行任務中調用 Logger
            System.Diagnostics.Debug.WriteLine("[OPT-4] 正在設定系統電源狀態：防止休眠與螢幕保護程式");
            
            // 設定執行狀態：持續保持系統和顯示器喚醒
            uint previousState = SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);
            
            if (previousState == 0)
            {
                System.Diagnostics.Debug.WriteLine("[OPT-4] 設定系統電源狀態可能失敗 (SetThreadExecutionState returned 0)");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[OPT-4] 設定系統電源狀態時發生錯誤: {ex.Message}");
        }
    }

    /// <summary>
    /// 恢復系統正常的睡眠和螢幕保護程式行為
    /// 僅設置 ES_CONTINUOUS 清除之前的狀態
    /// </summary>
    public void RestoreSleep()
    {
        try
        {
            _logger.Information("正在恢復系統預設電源行為");
            
            // 清除之前的狀態，只保留 ES_CONTINUOUS 表示恢復系統管理
            uint previousState = SetThreadExecutionState(ES_CONTINUOUS);
            
            if (previousState == 0)
            {
                _logger.Warning("恢復系統電源狀態可能失敗 (SetThreadExecutionState returned 0)");
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"恢復系統電源狀態時發生錯誤: {ex.Message}");
        }
    }
}
