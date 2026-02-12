namespace GmtTestTool.Models;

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

    /// <summary>暫存器版本</summary>
    public int RegisterVersion { get; set; } = -1;

    /// <summary>UART 極性鎖定</summary>
    public bool IsUartPolarityLatched { get; set; } = false;

    /// <summary>描述</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>所屬裝置名稱（例如：M8322）</summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>通訊協定（例如：uart、spi、i2c）</summary>
    public string Protocol { get; set; } = string.Empty;

    /// <summary>唯一識別標籤</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>硬體位址（例如：0x87）</summary>
    public string Address { get; set; } = string.Empty;

    /// <summary>Is 8-bit address mode (default false, i.e. 7-bit). If true, address is used as-is without shifting.</summary>
    public bool Is8BitAddress { get; set; } = false;

    /// <summary>Chain ID（預設為 0）</summary>
    public int ChainId { get; set; } = 0;

    /// <summary>位址寬度（位元數），預設 8 位元</summary>
    public uint AddressSize { get; set; } = 8;

    /// <summary>數值寬度（位元數），預設 8 位元</summary>
    public uint ValueSize { get; set; } = 8;

    /// <summary>USB Vendor ID（用於 USB HID，例如：0x0483）</summary>
    public string? VendorId { get; set; }

    /// <summary>USB Product ID（用於 USB HID，例如：0x5750）</summary>
    public string? ProductId { get; set; }

    /// <summary>認證命令（用於 USB HID，例如：*IDN?\n）</summary>
    public string? AuthCommand { get; set; }

    /// <summary>預期認證回應（用於 USB HID，例如：HID_GMT）</summary>
    public string? AuthResponse { get; set; }

    /// <summary>Programming 選項</summary>
    public PgmOptions? PgmOptions { get; set; }

    /// <summary>顯示文字（用於 ComboBox）</summary>
    public string DisplayText => $"{Name} ({Description})";

    public override string ToString() => DisplayText;
}
