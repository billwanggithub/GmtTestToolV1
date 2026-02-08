using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace GmtTestTool.Models;

/// <summary>
/// 代表一個晶片（Chip），包含通訊協定、硬體版本等資訊，以及多個周邊模組（Peripherals）
/// </summary>
public partial class ChipModel : ObservableObject
{
    /// <summary>
    /// 晶片名稱（例如：M8322CA, M8322AB）
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// 唯一識別標籤
    /// </summary>
    [ObservableProperty]
    private string _tag = string.Empty;

    /// <summary>
    /// 通訊協定（例如：uart, i2c, spi）
    /// </summary>
    [ObservableProperty]
    private string _protocol = "uart";

    /// <summary>
    /// 裝置位址（例如：0x87）
    /// </summary>
    [ObservableProperty]
    private string _address = "0x00";

    /// <summary>
    /// 硬體版本（例如：CA, AB）
    /// </summary>
    [ObservableProperty]
    private string _hardwareVersion = string.Empty;

    /// <summary>
    /// 暫存器版本
    /// </summary>
    [ObservableProperty]
    private int _registerVersion = -1;

    /// <summary>
    /// UART 極性鎖定
    /// </summary>
    [ObservableProperty]
    private bool _isUartPolarityLatched = false;

    /// <summary>
    /// 晶片描述
    /// </summary>
    [ObservableProperty]
    private string _description = string.Empty;

    /// <summary>
    /// 位址寬度（位元數），預設 8 位元
    /// </summary>
    [ObservableProperty]
    private uint _addressSize = 8;

    /// <summary>
    /// 數值寬度（位元數），預設 8 位元
    /// </summary>
    [ObservableProperty]
    private uint _valueSize = 8;

    /// <summary>
    /// Programming 選項
    /// </summary>
    [ObservableProperty]
    private PgmOptions? _pgmOptions;

    /// <summary>
    /// 此晶片下的所有周邊模組
    /// </summary>
    public ObservableCollection<PeripheralModel> Peripherals { get; set; } = new();

    /// <summary>
    /// 父級 Device 的引用（用於雙向導航）
    /// </summary>
    public DeviceModel? ParentDevice { get; set; }

    /// <summary>
    /// 建構子
    /// </summary>
    public ChipModel()
    {
    }

    /// <summary>
    /// 帶參數的建構子
    /// </summary>
    /// <param name="name">晶片名稱</param>
    public ChipModel(string name)
    {
        Name = name;
    }
}
