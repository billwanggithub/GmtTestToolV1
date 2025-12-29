using CommunityToolkit.Mvvm.ComponentModel;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 進度視窗 ViewModel
/// 用於顯示 USB 自動偵測進度
/// </summary>
public partial class ProgressViewModel : ObservableObject
{
    /// <summary>進度訊息</summary>
    [ObservableProperty]
    private string _message = "正在偵測 USB 裝置...";

    /// <summary>進度百分比 (0-100)</summary>
    [ObservableProperty]
    private int _progressValue = 0;

    /// <summary>是否不確定的進度（無限循環）</summary>
    [ObservableProperty]
    private bool _isIndeterminate = true;

    /// <summary>剩餘秒數</summary>
    [ObservableProperty]
    private int _remainingSeconds = 5;

    /// <summary>是否顯示剩餘時間（僅用於 USB 自動偵測）</summary>
    [ObservableProperty]
    private bool _showRemainingTime = true;

    /// <summary>
    /// 更新進度訊息
    /// </summary>
    public void UpdateMessage(string message)
    {
        Message = message;
    }

    /// <summary>
    /// 更新進度百分比
    /// </summary>
    public void UpdateProgress(int value)
    {
        ProgressValue = value;
        IsIndeterminate = false;
    }

    /// <summary>
    /// 更新剩餘秒數
    /// </summary>
    public void UpdateRemainingSeconds(int seconds)
    {
        RemainingSeconds = seconds;
        Message = $"正在偵測 USB 裝置... ({seconds} 秒)";
    }

    /// <summary>
    /// 設定為滾動進度模式（無超時，用於 JSON 載入）
    /// </summary>
    public void SetRollingMode(string initialMessage = "正在處理...")
    {
        IsIndeterminate = true;
        ShowRemainingTime = false;
        Message = initialMessage;
    }

    /// <summary>
    /// 設定為超時模式（用於 USB 自動偵測）
    /// </summary>
    public void SetTimeoutMode(int timeoutSeconds = 5)
    {
        IsIndeterminate = true;
        ShowRemainingTime = true;
        RemainingSeconds = timeoutSeconds;
        Message = $"正在偵測 USB 裝置... ({timeoutSeconds} 秒)";
    }
}
