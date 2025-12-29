using CommunityToolkit.Mvvm.ComponentModel;

namespace GmtTestTool.Models;

/// <summary>
/// 錯誤注入配置
/// 用於測試環境模擬各種錯誤情況
/// </summary>
public partial class ErrorInjectionConfig : ObservableObject
{
    /// <summary>讀取錯誤率（0-100）</summary>
    [ObservableProperty]
    private int _readErrorRate = 0;

    /// <summary>寫入錯誤率（0-100）</summary>
    [ObservableProperty]
    private int _writeErrorRate = 0;

    /// <summary>驗證錯誤率（0-100）</summary>
    [ObservableProperty]
    private int _verifyErrorRate = 0;

    /// <summary>超時錯誤率（0-100）</summary>
    [ObservableProperty]
    private int _timeoutRate = 0;

    /// <summary>最小延遲時間（毫秒）</summary>
    [ObservableProperty]
    private int _minDelayMs = 0;

    /// <summary>最大延遲時間（毫秒）</summary>
    [ObservableProperty]
    private int _maxDelayMs = 10;

    /// <summary>是否啟用錯誤注入</summary>
    [ObservableProperty]
    private bool _enabled = false;

    /// <summary>
    /// 根據機率判斷是否應該注入讀取錯誤
    /// </summary>
    public bool ShouldInjectReadError()
    {
        if (!Enabled || ReadErrorRate <= 0)
            return false;

        return Random.Shared.Next(0, 100) < ReadErrorRate;
    }

    /// <summary>
    /// 根據機率判斷是否應該注入寫入錯誤
    /// </summary>
    public bool ShouldInjectWriteError()
    {
        if (!Enabled || WriteErrorRate <= 0)
            return false;

        return Random.Shared.Next(0, 100) < WriteErrorRate;
    }

    /// <summary>
    /// 根據機率判斷是否應該注入驗證錯誤
    /// </summary>
    public bool ShouldInjectVerifyError()
    {
        if (!Enabled || VerifyErrorRate <= 0)
            return false;

        return Random.Shared.Next(0, 100) < VerifyErrorRate;
    }

    /// <summary>
    /// 根據機率判斷是否應該注入超時錯誤
    /// </summary>
    public bool ShouldInjectTimeout()
    {
        if (!Enabled || TimeoutRate <= 0)
            return false;

        return Random.Shared.Next(0, 100) < TimeoutRate;
    }

    /// <summary>
    /// 獲取隨機延遲時間（毫秒）
    /// </summary>
    public int GetRandomDelay()
    {
        if (!Enabled || MinDelayMs >= MaxDelayMs)
            return 0;

        return Random.Shared.Next(MinDelayMs, MaxDelayMs + 1);
    }

    /// <summary>
    /// 重置所有錯誤率為 0
    /// </summary>
    public void Reset()
    {
        ReadErrorRate = 0;
        WriteErrorRate = 0;
        VerifyErrorRate = 0;
        TimeoutRate = 0;
        MinDelayMs = 0;
        MaxDelayMs = 10;
        Enabled = false;
    }
}
