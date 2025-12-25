using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;

namespace GmtTestTool.ViewModels;

/// <summary>
/// Device 編輯對話框的 ViewModel
/// </summary>
public partial class DeviceEditDialogViewModel : ObservableObject
{
    /// <summary>
    /// 裝置名稱
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// 是否為編輯模式（false 表示新增模式）
    /// </summary>
    public bool IsEditMode { get; private set; }

    /// <summary>
    /// 驗證輸入是否有效
    /// </summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(Name);

    /// <summary>
    /// 建構子（新增模式）
    /// </summary>
    public DeviceEditDialogViewModel()
    {
        IsEditMode = false;
        Name = "NewDevice";
    }

    /// <summary>
    /// 建構子（編輯模式）
    /// </summary>
    /// <param name="device">要編輯的 Device</param>
    public DeviceEditDialogViewModel(DeviceModel device)
    {
        IsEditMode = true;
        Name = device.Name;
    }

    /// <summary>
    /// 將資料應用到 DeviceModel
    /// </summary>
    /// <param name="device">目標 DeviceModel</param>
    public void ApplyTo(DeviceModel device)
    {
        device.Name = Name;
    }
}
