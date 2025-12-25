using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace GmtTestTool.Models;

/// <summary>
/// 代表一個裝置（Device），包含多個晶片（Chips）
/// </summary>
public partial class DeviceModel : ObservableObject
{
    /// <summary>
    /// 裝置名稱（例如：M8322, M8421）
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// 此裝置下的所有晶片
    /// </summary>
    public ObservableCollection<ChipModel> Chips { get; set; } = new();

    /// <summary>
    /// 建構子
    /// </summary>
    public DeviceModel()
    {
    }

    /// <summary>
    /// 帶參數的建構子
    /// </summary>
    /// <param name="name">裝置名稱</param>
    public DeviceModel(string name)
    {
        Name = name;
    }
}
