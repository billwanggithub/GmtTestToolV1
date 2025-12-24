using System;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace GmtTestTool.Models;

/// <summary>
/// 控制台訊息級別
/// </summary>
public enum LogLevel
{
    Information,  // 藍色
    Notice,       // 綠色
    Warning,      // 橙色
    Error         // 紅色
}

/// <summary>
/// 控制台訊息模型
/// </summary>
public partial class ConsoleMessage : ObservableObject
{
    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private LogLevel _level;

    [ObservableProperty]
    private DateTime _timestamp;

    [ObservableProperty]
    private Brush _foreground;

    [ObservableProperty]
    private double _fontSize;

    [ObservableProperty]
    private string _fontFamily;

    [ObservableProperty]
    private bool _showTimestamp;

    /// <summary>
    /// 顯示文字（包含時間戳）
    /// </summary>
    public string DisplayText => ShowTimestamp
        ? $"[{Timestamp:HH:mm:ss.fff}] {Text}"
        : Text;

    public ConsoleMessage(string text, LogLevel level, bool showTimestamp = true,
        double fontSize = 12, string fontFamily = "Consolas")
    {
        _text = text;
        _level = level;
        _timestamp = DateTime.Now;
        _showTimestamp = showTimestamp;
        _fontSize = fontSize;
        _fontFamily = fontFamily;
        _foreground = GetBrushForLevel(level);
    }

    /// <summary>
    /// 根據日誌級別取得顏色
    /// </summary>
    private static Brush GetBrushForLevel(LogLevel level)
    {
        return level switch
        {
            LogLevel.Error => new SolidColorBrush(Colors.Red),
            LogLevel.Warning => new SolidColorBrush(Colors.Orange),
            LogLevel.Notice => new SolidColorBrush(Colors.LimeGreen),
            LogLevel.Information => new SolidColorBrush(Colors.DeepSkyBlue),
            _ => new SolidColorBrush(Colors.White)
        };
    }

    /// <summary>
    /// 更新前景色（當級別改變時）
    /// </summary>
    partial void OnLevelChanged(LogLevel value)
    {
        Foreground = GetBrushForLevel(value);
    }

    /// <summary>
    /// 當時間戳顯示設定改變時，通知 DisplayText 更新
    /// </summary>
    partial void OnShowTimestampChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplayText));
    }

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(DisplayText));
    }
}
