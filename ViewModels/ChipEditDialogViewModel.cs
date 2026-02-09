using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Models;

namespace GmtTestTool.ViewModels;

/// <summary>
/// Chip 編輯對話框的 ViewModel
/// </summary>
public partial class ChipEditDialogViewModel : ObservableObject
{
    /// <summary>
    /// 晶片名稱
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// 唯一識別標籤
    /// </summary>
    [ObservableProperty]
    private string _tag = string.Empty;

    /// <summary>
    /// 通訊協定
    /// </summary>
    [ObservableProperty]
    private string _protocol = "uart";

    /// <summary>
    /// 裝置位址
    /// </summary>
    [ObservableProperty]
    private string _address = "0x00";

    /// <summary>
    /// 硬體版本
    /// </summary>
    [ObservableProperty]
    private string _hardwareVersion = string.Empty;

    /// <summary>
    /// 暫存器版本
    /// </summary>
    [ObservableProperty]
    private int _registerVersion = -1;

    /// <summary>
    /// 描述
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
    /// UART 極性鎖定
    /// </summary>
    [ObservableProperty]
    private bool _isUartPolarityLatched = false;

    /// <summary>
    /// Programming Pattern
    /// </summary>
    [ObservableProperty]
    private PgmPattern _pgmPattern = PgmPattern.Legacy;

    /// <summary>
    /// Programming Cascadable
    /// </summary>
    [ObservableProperty]
    private bool _pgmCascadable = false;

    partial void OnPgmCascadableChanged(bool value)
    {
        // 如果取消勾選 Cascadable，且當前 Pattern 是 cascade，則自動切換回 modern
        if (!value && PgmPattern == PgmPattern.Cascade)
        {
            PgmPattern = PgmPattern.Modern;
        }
    }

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
    public ChipEditDialogViewModel()
    {
        IsEditMode = false;
        Name = "NewChip";
    }

    /// <summary>
    /// 建構子（編輯模式）
    /// </summary>
    /// <param name="chip">要編輯的 Chip</param>
    public ChipEditDialogViewModel(ChipModel chip)
    {
        IsEditMode = true;
        Name = chip.Name;
        Tag = chip.Tag;
        Protocol = chip.Protocol;
        Address = chip.Address;
        HardwareVersion = chip.HardwareVersion;
        RegisterVersion = chip.RegisterVersion;
        IsUartPolarityLatched = chip.IsUartPolarityLatched;
        Description = chip.Description;
        AddressSize = chip.AddressSize;
        ValueSize = chip.ValueSize;
        PgmCascadable = chip.PgmOptions?.Cascadable ?? false;
        PgmPattern = chip.PgmOptions?.Pattern ?? PgmPattern.Legacy;

        // 安全檢查：如果不支援串聯但設定為 cascade，則回退到 modern
        if (!PgmCascadable && PgmPattern == PgmPattern.Cascade)
        {
            PgmPattern = PgmPattern.Modern;
        }
    }

    /// <summary>
    /// 將資料應用到 ChipModel
    /// </summary>
    /// <param name="chip">目標 ChipModel</param>
    public void ApplyTo(ChipModel chip)
    {
        chip.Name = Name;
        chip.Tag = Tag;
        chip.Protocol = Protocol;
        chip.Address = Address;
        chip.HardwareVersion = HardwareVersion;
        chip.RegisterVersion = RegisterVersion;
        chip.IsUartPolarityLatched = IsUartPolarityLatched;
        chip.Description = Description;
        chip.AddressSize = AddressSize;
        chip.ValueSize = ValueSize;
        chip.PgmOptions = new PgmOptions { Pattern = PgmPattern, Cascadable = PgmCascadable };
    }
}
