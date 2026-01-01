using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;

namespace GmtTestTool.ViewModels;

/// <summary>
/// Peripheral 編輯對話框的 ViewModel
/// </summary>
public partial class PeripheralEditDialogViewModel : ObservableObject
{
    /// <summary>
    /// 周邊模組名稱
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// 標籤（Tag）
    /// </summary>
    [ObservableProperty]
    private string _tag = string.Empty;

    /// <summary>
    /// 群組名稱
    /// </summary>
    [ObservableProperty]
    private string _groupName = string.Empty;

    /// <summary>
    /// 基底位址
    /// </summary>
    [ObservableProperty]
    private string _baseAddressHex = "0x00000000";

    /// <summary>
    /// I2C 設備地址（8-bit 格式）
    /// </summary>
    [ObservableProperty]
    private string _i2cDeviceAddressHex = "";

    /// <summary>
    /// 描述
    /// </summary>
    [ObservableProperty]
    private string _description = string.Empty;

    /// <summary>
    /// 是否為編輯模式（false 表示新增模式）
    /// </summary>
    public bool IsEditMode { get; private set; }

    /// <summary>
    /// 驗證輸入是否有效
    /// </summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(Name) && IsValidHexAddress(BaseAddressHex);

    /// <summary>
    /// 建構子（新增模式）
    /// </summary>
    public PeripheralEditDialogViewModel()
    {
        IsEditMode = false;
        Name = "NewPeripheral";
    }

    /// <summary>
    /// 建構子（編輯模式）
    /// </summary>
    /// <param name="peripheral">要編輯的 Peripheral</param>
    public PeripheralEditDialogViewModel(PeripheralModel peripheral)
    {
        IsEditMode = true;
        Name = peripheral.Name;
        Tag = peripheral.Tag;
        GroupName = peripheral.GroupName;
        BaseAddressHex = $"0x{peripheral.BaseAddress:X8}";
        I2cDeviceAddressHex = peripheral.I2cDeviceAddress.HasValue 
            ? $"0x{peripheral.I2cDeviceAddress.Value:X2}" 
            : "";
        Description = peripheral.Description;
    }

    /// <summary>
    /// 將資料應用到 PeripheralModel
    /// </summary>
    /// <param name="peripheral">目標 PeripheralModel</param>
    public void ApplyTo(PeripheralModel peripheral)
    {
        peripheral.Name = Name;
        peripheral.Tag = Tag;
        peripheral.GroupName = GroupName;
        peripheral.BaseAddress = ParseHexAddress(BaseAddressHex);
        peripheral.I2cDeviceAddress = ParseI2cDeviceAddress(I2cDeviceAddressHex);
        peripheral.Description = Description;
    }

    /// <summary>
    /// 驗證十六進位位址格式
    /// </summary>
    private bool IsValidHexAddress(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        var cleanHex = hex.Trim().Replace("0x", "").Replace("0X", "");
        return uint.TryParse(cleanHex, System.Globalization.NumberStyles.HexNumber, null, out _);
    }

    /// <summary>
    /// 解析十六進位位址
    /// </summary>
    private uint ParseHexAddress(string hex)
    {
        var cleanHex = hex.Trim().Replace("0x", "").Replace("0X", "");
        return uint.TryParse(cleanHex, System.Globalization.NumberStyles.HexNumber, null, out var result) ? result : 0;
    }

    /// <summary>
    /// 解析 I2C 設備地址（可選）
    /// </summary>
    /// <param name="hex">十六進位字串（例如 "0x90"）</param>
    /// <returns>I2C 設備地址，若為空或無效則返回 null</returns>
    private byte? ParseI2cDeviceAddress(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return null;

        var cleanHex = hex.Trim().Replace("0x", "").Replace("0X", "");
        if (byte.TryParse(cleanHex, System.Globalization.NumberStyles.HexNumber, null, out var result))
            return result;

        return null;
    }
}
