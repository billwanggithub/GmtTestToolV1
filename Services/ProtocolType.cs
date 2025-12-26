namespace GmtTestTool.Services;

/// <summary>
/// 硬體通訊協議類型
/// </summary>
public enum ProtocolType
{
    /// <summary>未知或未指定協議</summary>
    Unknown,

    /// <summary>UART 串列通訊協議</summary>
    UART,

    /// <summary>I2C 通訊協議</summary>
    I2C,

    /// <summary>USB HID 通訊協議</summary>
    USB_HID
}

/// <summary>
/// 協議類型擴展方法
/// </summary>
public static class ProtocolTypeExtensions
{
    /// <summary>
    /// 將字串轉換為 ProtocolType 枚舉
    /// </summary>
    /// <param name="protocolString">協議字串（不區分大小寫）</param>
    /// <returns>對應的 ProtocolType 枚舉值</returns>
    public static ProtocolType ToProtocolType(this string? protocolString)
    {
        if (string.IsNullOrWhiteSpace(protocolString))
            return ProtocolType.Unknown;

        return protocolString.Trim().ToLowerInvariant() switch
        {
            "uart" => ProtocolType.UART,
            "i2c" => ProtocolType.I2C,
            "usb" or "usb_hid" => ProtocolType.USB_HID,
            _ => ProtocolType.Unknown
        };
    }

    /// <summary>
    /// 將 ProtocolType 枚舉轉換為顯示字串
    /// </summary>
    public static string ToDisplayString(this ProtocolType protocol)
    {
        return protocol switch
        {
            ProtocolType.UART => "UART",
            ProtocolType.I2C => "I2C",
            ProtocolType.USB_HID => "USB HID",
            ProtocolType.Unknown => "未知",
            _ => "未知"
        };
    }
}
