namespace WpfApp1.Models;

/// <summary>
/// Chip 資訊類別
/// 用於 ComboBox 選擇不同的晶片版本
/// </summary>
public class ChipInfo
{
    /// <summary>Chip 名稱（例如：M8322AB）</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>硬體版本（例如：AB、CA）</summary>
    public string HardwareVersion { get; set; } = string.Empty;

    /// <summary>描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>所屬裝置名稱（例如：M8322）</summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>顯示文字（用於 ComboBox）</summary>
    public string DisplayText => $"{Name} ({Description})";

    public override string ToString() => DisplayText;
}
