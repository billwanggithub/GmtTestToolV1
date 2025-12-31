using System;

namespace GmtTestTool.Models;

/// <summary>
/// 命令記錄模型
/// 用於記錄所有硬體通訊命令的詳細資訊
/// </summary>
public class CommandLog
{
    /// <summary>時間戳記</summary>
    public DateTime Timestamp { get; set; } = DateTime.Now;

    /// <summary>命令類型（Read/Write/ReadMulti/WriteMulti）</summary>
    public string CommandType { get; set; } = string.Empty;

    /// <summary>協議類型（UART/I2C/USB_HID）</summary>
    public string Protocol { get; set; } = string.Empty;

    /// <summary>命令字串（實際發送的命令）</summary>
    public string Command { get; set; } = string.Empty;

    /// <summary>回應內容</summary>
    public string Response { get; set; } = string.Empty;

    /// <summary>是否成功</summary>
    public bool Success { get; set; } = true;

    /// <summary>執行時間（毫秒）</summary>
    public int DurationMs { get; set; }

    /// <summary>錯誤訊息（如果失敗）</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>格式化的時間字串</summary>
    public string FormattedTime => Timestamp.ToString("HH:mm:ss.fff");

    /// <summary>格式化的日誌行</summary>
    public string FormattedLog
    {
        get
        {
            string statusIcon = Success ? "✓" : "✗";
            string duration = $"{DurationMs}ms";

            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                return $"{FormattedTime} [{Protocol}] {CommandType} {statusIcon} {duration} - ERROR: {ErrorMessage}";
            }

            if (!string.IsNullOrEmpty(Response))
            {
                return $"{FormattedTime} [{Protocol}] {CommandType} {Command} → {Response} {statusIcon} {duration}";
            }

            return $"{FormattedTime} [{Protocol}] {CommandType} {Command} {statusIcon} {duration}";
        }
    }

    /// <summary>日誌顏色（根據成功/失敗）</summary>
    public string LogColor => Success ? "#00C853" : "#FF5252";  // 綠色：成功，紅色：失敗
}