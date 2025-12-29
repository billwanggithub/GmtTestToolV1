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
}
