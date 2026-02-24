using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Interfaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GmtTestTool.ViewModels;

public partial class M8314aaViewModel : M8314ViewModelBase, ISpeedCurveViewModel, IDisposable
{
    public override string ChipName => "M8314AA";

    private readonly ILogger _logger;
    private readonly IOperationModeService _operationModeService;
    private readonly IMxxxxConfigService _mxxxxConfigService;
    private readonly IMessenger _messenger;
    private bool _isDisposed = false;
    private string? _lastBoundChip = null;
    private CancellationTokenSource? _bindingCts;

    public bool IsUserMode => _operationModeService.CurrentMode == OperationMode.UserMode;
    public bool IsBackDoorOrEngineeringMode => _operationModeService.CurrentMode != OperationMode.UserMode;

    #region Field Bindings

    [ObservableProperty] private RegisterItemViewModel? _field0000; // 驅動頻率 (addr 0x00, bit [1:0], 2-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0002; // Floating time high duty頻率選擇 (addr 0x00, bit [3:2], 2-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0004; // Pattern low duty頻率選擇 (addr 0x00, bit [5:4], 2-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0006; // Pattern high duty頻率選擇 (addr 0x00, bit [7:6], 2-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0A00; // 輸出頻率切換點 (addr 0x0A, bit [2:0], 3-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0A03; // 輸出頻率切換點補償 (addr 0x0A, bit [6:3], 4-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0A07; // High duty驅動模式[0] (addr 0x0A, bit 7)
    [ObservableProperty] private RegisterItemViewModel? _field0B00; // 驅動波形切換點 (addr 0x0B, bit [2:0], 3-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0B03; // 驅動波形切換點補償 (addr 0x0B, bit [6:3], 4-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0B07; // High duty驅動模式[1] (addr 0x0B, bit 7)
    [ObservableProperty] private RegisterItemViewModel? _field0100; // 自動相角 (addr 0x01, bit 0)
    [ObservableProperty] private RegisterItemViewModel? _field0103; // Floating option [1] (addr 0x01, bit 3)
    [ObservableProperty] private RegisterItemViewModel? _field0101; // LA_sel / Opening phase (addr 0x01, bit 1)
    [ObservableProperty] private RegisterItemViewModel? _field0207; // Pattern sel low duty[0] (addr 0x02, bit 7)
    [ObservableProperty] private RegisterItemViewModel? _field0407; // 死區補償 (addr 0x04, bit 7)
    [ObservableProperty] private RegisterItemViewModel? _field0507; // Pattern sel low duty[1] (addr 0x05, bit 7)
    [ObservableProperty] private RegisterItemViewModel? _field0706; // FR Direction (addr 0x07, bit 6)
    [ObservableProperty] private RegisterItemViewModel? _field0707; // 開關速度 (addr 0x07, bit 7)
    [ObservableProperty] private RegisterItemViewModel? _field0300; // SO value / Drive frequency (addr 0x03, bit 0)
    [ObservableProperty] private RegisterItemViewModel? _field0907; // 順風啟動偵測 (addr 0x09, bit 7)

    // Output Pin fields
    [ObservableProperty] private RegisterItemViewModel? _field0202; // FG follow sine pattern (addr 0x02, bit 2)

    // Input Pin fields
    [ObservableProperty] private RegisterItemViewModel? _field0906; // PWM pullup current (addr 0x09, bit 6)
    [ObservableProperty] private RegisterItemViewModel? _field0107; // PWM Isolation (addr 0x01, bit 7)

    // Protection fields
    [ObservableProperty] private RegisterItemViewModel? _field0106; // OLT mode (addr 0x01, bit 6)

    // Startup Parameters fields
    [ObservableProperty] private RegisterItemViewModel? _field0200; // 占空比改变斜率 (addr 0x02, bit [1:0], 2-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0203; // AS speed per step (addr 0x02, bit [5:3], 3-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0206; // 弦波启动电流 (addr 0x02, bit 6)
    [ObservableProperty] private RegisterItemViewModel? _field0505; // Start duty設定 (addr 0x05, bit 5)
    [ObservableProperty] private RegisterItemViewModel? _field0506; // option_start_duty (addr 0x05, bit 6)
    [ObservableProperty] private RegisterItemViewModel? _field0605; // 弦波启动周期次数 (addr 0x06, bit [7:5], 3-bit)

    // Speed Curve fields
    [ObservableProperty] private RegisterItemViewModel? _field0303; // XP1(%) (addr 0x03, bit 3, 5-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0400; // SpeedCurve Mode (addr 0x04, bit 0, 2-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0402; // XP2(%) (addr 0x04, bit 2, 4-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0406; // XP1 Shutdown/min (addr 0x04, bit 6)
    [ObservableProperty] private RegisterItemViewModel? _field0500; // YP1(%) (addr 0x05, bit 0, 5-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0600; // YP2(%) (addr 0x06, bit 0, 5-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0700; // RP1(%) (addr 0x07, bit 0, 6-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0800; // RP2(%) (addr 0x08, bit 0, 6-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0806; // XP1 Shutdown mode (addr 0x08, bit 6, 2-bit)
    [ObservableProperty] private RegisterItemViewModel? _field0900; // FG Ratio (addr 0x09, bit 0, 6-bit)

    #endregion

    #region Synthetic Properties

    /// <summary>
    /// DriveModeLowDuty (Synthetic 2-bit value from REG05[7] and REG02[7])
    /// bit[1] = Field0507, bit[0] = Field0207
    /// 00=SVPWM, 01=SPWM, 10=DPWM, 11=T-PWM
    /// </summary>
    [ObservableProperty] private int? _driveModeLowDuty;

    protected override void OnCloseLoopRpmSelectionChanged()
    {
        var value = RpmSettingCloseLoopSelectedIndex;
        if (value == null) return;
        // 在 COO(0)/CCO(1)/CCC(3) 模式下寫入 FG Ratio 暫存器（OOO(2) 除外）
        uint mode = Field0400?.Field?.NumericValue ?? 0;
        if (value != 0 && mode != 2)
        {
            if (Field0900?.Field != null)
                Field0900.Field.NumericValue = value.Value;
        }

        // 推送閉環轉速到配置服務（供 Online RPM 公式使用）
        var item = RpmSettingCloseLoop?.FirstOrDefault(x => x.Index == value.Value);
        if (item?.Value != null)
            _mxxxxConfigService.CurrentConfig.CloseLoopRpm = Convert.ToDouble(item.Value);

        ThrottleUpdateRpmSettings();
        ThrottleUpdateSpeedCurvePoints();
    }

    protected override void OnOpenLoopRpmSelectionChanged()
    {
        var value = RpmSettingOpenLoopSelectedIndex;
        if (value == null) return;
        // 僅在 OOO(2) 模式下寫入 FG Ratio 暫存器
        uint mode = Field0400?.Field?.NumericValue ?? 0;
        if (value != 0 && mode == 2)
        {
            if (Field0900?.Field != null)
                Field0900.Field.NumericValue = value.Value;
        }

        // 推送開環轉速到配置服務（供 Online RPM 公式使用）
        var item = RpmSettingOpenLoop?.FirstOrDefault(x => x.Index == value.Value);
        if (item?.Value != null)
            _mxxxxConfigService.CurrentConfig.OpenLoopRpm = Convert.ToDouble(item.Value);

        ThrottleUpdateRpmSettings();
        ThrottleUpdateSpeedCurvePoints();
    }

    private bool _isUpdatingDriveMode = false;

    partial void OnDriveModeLowDutyChanged(int? value)
    {
        if (_isUpdatingDriveMode || value == null) return;
        _isUpdatingDriveMode = true;
        try
        {
            if (Field0507?.Field != null) Field0507.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0207?.Field != null) Field0207.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingDriveMode = false; }
    }

    /// <summary>
    /// DriveModeHighDuty (Synthetic 2-bit value from REG0B[7] and REG0A[7])
    /// bit[1] = Field0B07, bit[0] = Field0A07
    /// 00=SVPWM, 01=SPWM, 10=DPWM, 11=T-PWM
    /// </summary>
    [ObservableProperty] private int? _driveModeHighDuty;

    private bool _isUpdatingDriveModeHigh = false;

    partial void OnDriveModeHighDutyChanged(int? value)
    {
        if (_isUpdatingDriveModeHigh || value == null) return;
        _isUpdatingDriveModeHigh = true;
        try
        {
            if (Field0B07?.Field != null) Field0B07.Field.NumericValue = (value.Value & 0x02) == 0x02 ? 1u : 0u;
            if (Field0A07?.Field != null) Field0A07.Field.NumericValue = (value.Value & 0x01) == 0x01 ? 1u : 0u;
        }
        finally { _isUpdatingDriveModeHigh = false; }
    }

    /// <summary>
    /// 超高頻驅動 toggle — swaps the ComboBoxList of REG00 frequency fields (DriveParametersControl).
    /// Off: [0]=32k 三角, [2]=64k 鋸齒, [3]=32k 鋸齒  (index 1 "禁用" hidden)
    /// On:  [0]=128k 三角, [1]=64k 三角, [2]=256k 鋸齒, [3]=128k 鋸齒
    /// </summary>
    [ObservableProperty] private bool _isUltraHighFreqDrive;

    /// <summary>
    /// 超高頻輸出 toggle — swaps the ComboBoxList of SO type field (OutputPinControl).
    /// </summary>
    [ObservableProperty] private bool _isUltraHighFreqOutput;

    private static readonly List<ComboBoxDataModel> NormalFreqComboOptions = [
        new(0, "32k 三角"), new(2, "64k 鋸齒"), new(3, "32k 鋸齒")
    ];
    private static readonly List<ComboBoxDataModel> UltraHighFreqComboOptions = [
        new(0, "128k 三角"), new(1, "64k 三角"), new(2, "256k 鋸齒"), new(3, "128k 鋸齒")
    ];

    private static readonly List<ComboBoxDataModel> NormalSoOptions = [
        new(0, "4"), new(1, "6"), new(2, "8"), new(3, "10"), new(4, "12")
    ];
    private static readonly List<ComboBoxDataModel> UltraHighSoOptions = [
        new(5, "2"), new(6, "4"), new(7, "8")
    ];

    private static readonly int[] RpmMultipliers = [4, 8, 12, 16, 20, 24, 28, 32];
    private static readonly int[] CycleValues = [8, 12, 16, 20, 24, 28, 32, 36];

    private void UpdateStartupSpeedList()
    {
        var field0605 = Field0605?.Field;
        var field0203 = Field0203?.Field;
        if (field0605 == null || field0203 == null) return;

        int cycleIndex = (int)field0605.NumericValue;
        int cycle = (cycleIndex >= 0 && cycleIndex < CycleValues.Length)
            ? CycleValues[cycleIndex]
            : CycleValues[0];

        field0203.ItemList = RpmMultipliers
            .Select(m => (object?)(cycle * 6 * m))
            .ToList();
        field0203.Refresh();
    }

    partial void OnIsUltraHighFreqDriveChanged(bool value)
    {
        var options = value ? UltraHighFreqComboOptions : NormalFreqComboOptions;

        foreach (var fieldVm in new[] { Field0000, Field0002, Field0004, Field0006 })
        {
            var field = fieldVm?.Field;
            if (field == null) continue;
            field.ItemList = null;
            field.ComboBoxList = options;
            field.Refresh();
        }
    }

    partial void OnIsUltraHighFreqOutputChanged(bool value)
    {
        UpdateSoValueOptions(value);
    }

    private void UpdateSoValueOptions(bool isUltraHigh)
    {
        var field = Field0300?.Field;
        if (field == null) return;

        field.ComboBoxList = isUltraHigh ? UltraHighSoOptions : NormalSoOptions;

        if (isUltraHigh && field.NumericValue < 5)
            field.NumericValue = 5;
        else if (!isUltraHigh && field.NumericValue > 4)
            field.NumericValue = 0;

        field.Refresh();
    }

    #endregion

    #region Speed Curve Properties

    [ObservableProperty] private string? _rpm1Setting;
    [ObservableProperty] private string? _rpm2Setting;
    [ObservableProperty] private string? _xp1Setting;
    [ObservableProperty] private string? _xp2Setting;
    [ObservableProperty] private string? _yp1Setting;
    [ObservableProperty] private string? _yp2Setting;
    [ObservableProperty] private string? _minDutySetting;
    [ObservableProperty] private decimal? _runStartPoint;
    [ObservableProperty] private decimal? _runStopPoint;
    [ObservableProperty] private decimal? _close2OpenPoint;
    [ObservableProperty] private decimal? _open2ClosePoint;
    [ObservableProperty] private bool _isShowCursor;
    [ObservableProperty] private string _cursorStatusText = "";

    /// <summary>
    /// OOO 速度曲線的 XP/YP 順序警告訊息（XP3>XP2>XP1, YP3>YP2>YP1）
    /// </summary>
    [ObservableProperty] private string? _oooSpeedCurveWarning;

    /// <summary>
    /// CCC 速度曲線的順序警告訊息（XP2>=XP1, RP3>=RP2>=RP1）
    /// </summary>
    [ObservableProperty] private string? _cccSpeedCurveWarning;

    /// <summary>
    /// COO 速度曲線的順序警告訊息（YP2>=YP1>=RP1, XP 順序依模式而定）
    /// </summary>
    [ObservableProperty] private string? _cooSpeedCurveWarning;

    /// <summary>
    /// CCO 速度曲線的順序警告訊息（YP2>=RP2>=YP1>=RP1, XP 順序依模式而定）
    /// </summary>
    [ObservableProperty] private string? _ccoSpeedCurveWarning;
    [ObservableProperty] private List<ComboBoxDataModel>? _rpmSettingCloseLoop;
    [ObservableProperty] private List<ComboBoxDataModel>? _rpmSettingOpenLoop;

    public event Action? RequestPlotUpdate;

    private bool _isPlotUpdatePending;
    private bool _isRpmUpdatePending;
    private bool _isSpeedCurveUpdatePending;
    private bool _isUpdatingSpeedCurveLists;
    private bool _isUpdatingFgRatio;
    private bool _isInitialLoading;

    #endregion

    [ObservableProperty] private bool _isEditMode;

    [ObservableProperty] private bool _hasFields = false;

    public M8314aaViewModel(ILogger logger,
                           IMessenger messenger,
                           IOperationModeService operationModeService,
                           IMxxxxConfigService mxxxxConfigService)
    {
        _logger = logger;
        _messenger = messenger;
        _operationModeService = operationModeService;
        _mxxxxConfigService = mxxxxConfigService;

        _operationModeService.PropertyChanged += OnOperationModeServicePropertyChanged;

        // Listen for chip loaded messages
        _messenger.Register<ChipLoadedMessage>(this, (r, m) =>
        {
            if (_lastBoundChip == m.Value) return;
            _logger.Debug($"[M8314AA] Received message: {m.Value}, executing binding");

            Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
            {
                if (!_isDisposed) UpdateBinding(m.Value);
            }));
        });

        _messenger.Register<EditModeChangedMessage>(this, (r, m) =>
        {
            IsEditMode = m.Value;
        });

        // Check if chip is already loaded
        var currentSelectedChip = RegisterView?.SelectedChip;
        if (currentSelectedChip != null)
        {
            Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
            {
                if (!_isDisposed)
                    UpdateBinding(currentSelectedChip.Tag);
            }), System.Windows.Threading.DispatcherPriority.DataBind);
        }

        _logger.Information("[M8314AA] ViewModel initialized.");
    }

    public override async Task OnPostLoadActionAsync()
    {
        _logger.Information("[M8314AA] Snapshot loaded, performing post-load actions...");
        await InitializeDynamicBindingsAsync();
        _logger.Information("[M8314AA] Post-load actions completed.");
    }

    private void OnOperationModeServicePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
        {
            OnPropertyChanged(nameof(IsUserMode));
            OnPropertyChanged(nameof(IsBackDoorOrEngineeringMode));
        }
    }

    #region Binding

    public async void UpdateBinding(string? chipName = null)
    {
        if (RegisterView == null || _isDisposed) return;

        _bindingCts?.Cancel();
        _bindingCts?.Dispose();
        _bindingCts = new CancellationTokenSource();
        var token = _bindingCts.Token;

        try
        {
            string selectedChip = chipName ?? RegisterView.SelectedChip?.Tag ?? string.Empty;

            int retryCount = 0;
            int found = 0;

            while (retryCount < 3)
            {
                if (token.IsCancellationRequested || _isDisposed) return;

                var tree = RegisterView.RegisterTree;

                bool isM8314aa = !string.IsNullOrEmpty(selectedChip) &&
                                 selectedChip.Contains("m8314", StringComparison.OrdinalIgnoreCase);

                _logger.Debug($"[M8314AA] Binding attempt ({retryCount + 1}): Chip={selectedChip}, Nodes={tree?.Count ?? 0}");

                if (!isM8314aa || tree == null || !tree.Any())
                {
                    if (retryCount < 2 && !_isDisposed)
                    {
                        retryCount++;
                        await Task.Delay(200, token);
                        continue;
                    }
                    if (_isDisposed) return;
                    _logger.Warning($"[M8314AA] Binding terminated: Match={isM8314aa}, TreeEmpty={tree?.Count == 0}");
                    ClearAllFields();
                    HasFields = false;
                    return;
                }

                try
                {
                    DoBinding(tree);
                    found = CountActiveFields();
                    if (found > 0) break;
                }
                catch (Exception ex)
                {
                    _logger.Error($"[M8314AA] Binding exception: {ex.Message}");
                }

                retryCount++;
                if (retryCount < 3) await Task.Delay(200, token);
            }

            if (token.IsCancellationRequested || _isDisposed) return;

            HasFields = found > 0;
            _lastBoundChip = found > 0 ? selectedChip : null;
            _logger.Debug($"[M8314AA] Final binding result: found {found} fields");

            if (found > 0)
            {
                await InitializeDynamicBindingsAsync();
                _logger.Information($"[M8314AA] Initialization complete, bound {found} fields");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.Error($"[M8314AA] UpdateBinding error: {ex.Message}");
        }
    }

    private void DoBinding(ObservableCollection<RegisterItemViewModel> tree)
    {
        Field0000 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x00, 0);
        Field0002 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x00, 2);
        Field0004 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x00, 4);
        Field0006 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x00, 6);
        Field0A00 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0A, 0);
        Field0A03 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0A, 3);
        Field0A07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0A, 7);
        Field0B00 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0B, 0);
        Field0B03 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0B, 3);
        Field0B07 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x0B, 7);
        Field0100 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x01, 0);
        Field0103 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x01, 3);
        Field0101 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x01, 1);
        Field0207 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 7);
        Field0407 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 7);
        Field0507 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 7);
        Field0706 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x07, 6);
        Field0707 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x07, 7);
        Field0300 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x03, 0);
        Field0907 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x09, 7);

        // Output Pin
        Field0202 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 2);

        // Input Pin
        Field0906 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x09, 6);
        Field0107 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x01, 7);

        // Protection
        Field0106 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x01, 6);

        // Startup Parameters
        Field0200 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 0);
        Field0203 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 3);
        Field0206 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x02, 6);
        Field0505 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 5);
        Field0506 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 6);
        Field0605 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x06, 5);

        // Speed Curve
        Field0303 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x03, 3);
        Field0400 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 0);
        Field0402 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 2);
        Field0406 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x04, 6);
        Field0500 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x05, 0);
        Field0600 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x06, 0);
        Field0700 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x07, 0);
        Field0800 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x08, 0);
        Field0806 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x08, 6);
        Field0900 = RegisterLookupHelper.FindFieldViewModelByAddressAndBitOffset(tree, 0x09, 0);
    }

    private async Task InitializeDynamicBindingsAsync()
    {
        _logger.Debug("[M8314AA] Initializing dynamic synthetic properties...");

        await Task.Yield();

        // DriveModeLowDuty (Bit1=REG05[7], Bit0=REG02[7])
        _isUpdatingDriveMode = true;
        try
        {
            bool bit1 = Field0507?.Field?.NumericValue == 1;
            bool bit0 = Field0207?.Field?.NumericValue == 1;
            DriveModeLowDuty = (bit1 ? 2 : 0) | (bit0 ? 1 : 0);
        }
        finally { _isUpdatingDriveMode = false; }

        // DriveModeHighDuty (Bit1=REG0B[7], Bit0=REG0A[7])
        _isUpdatingDriveModeHigh = true;
        try
        {
            bool hBit1 = Field0B07?.Field?.NumericValue == 1;
            bool hBit0 = Field0A07?.Field?.NumericValue == 1;
            DriveModeHighDuty = (hBit1 ? 2 : 0) | (hBit0 ? 1 : 0);
        }
        finally { _isUpdatingDriveModeHigh = false; }

        // DriveFrequency (REG00[1:0]) — apply initial ItemList based on checkbox state
        OnIsUltraHighFreqDriveChanged(IsUltraHighFreqDrive);

        // SO value (REG03[2:0]) — dynamic ComboBoxList based on ultra-high freq toggle
        UpdateSoValueOptions(IsUltraHighFreqOutput);

        // Startup speed (REG02[5:3]) — dynamic ItemList based on cycle count (REG06[7:5])
        if (Field0605?.Field != null)
        {
            Field0605.Field.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(FieldModel.NumericValue))
                    UpdateStartupSpeedList();
            };
        }
        UpdateStartupSpeedList();

        // Speed Curve: 訂閱欄位變更事件
        _isInitialLoading = true;
        try
        {
            var speedCurveFields = new RegisterItemViewModel?[]
            {
                Field0303, Field0400, Field0402, Field0406,
                Field0500, Field0600, Field0700, Field0800,
                Field0806, Field0900, Field0300
            };
            foreach (var fieldVm in speedCurveFields)
            {
                if (fieldVm?.Field != null)
                {
                    fieldVm.Field.PropertyChanged += OnSpeedCurveFieldPropertyChanged;
                }
            }

            UpdateFgRatioList();          // 先建立已排序的 RPM 列表
            UpdateSpeedCurveLists();      // 模式相關標籤 + 自動指派 RPM（列表已就緒）

            await Task.Delay(100);
            UpdateSpeedCurvePoints();
            UpdateRpmSettings();
        }
        finally { _isInitialLoading = false; }
    }

    private void ClearAllFields()
    {
        Field0000 = null; Field0002 = null; Field0004 = null; Field0006 = null;
        Field0A00 = null; Field0A03 = null; Field0A07 = null;
        Field0B00 = null; Field0B03 = null; Field0B07 = null;
        Field0100 = null; Field0103 = null; Field0101 = null;
        Field0207 = null; Field0407 = null; Field0507 = null;
        Field0706 = null; Field0707 = null; Field0300 = null;
        Field0907 = null; Field0202 = null;
        Field0906 = null; Field0107 = null; Field0106 = null;
        Field0200 = null; Field0203 = null; Field0206 = null;
        Field0505 = null; Field0506 = null; Field0605 = null;
        // Speed Curve
        Field0303 = null; Field0400 = null; Field0402 = null; Field0406 = null;
        Field0500 = null; Field0600 = null; Field0700 = null;
        Field0800 = null; Field0806 = null; Field0900 = null;
    }

    private int CountActiveFields()
    {
        var props = this.GetType().GetProperties()
            .Where(p => p.Name.StartsWith("Field") && p.PropertyType == typeof(RegisterItemViewModel));
        int count = 0;
        foreach (var p in props)
        {
            if (p.GetValue(this) != null) count++;
        }
        return count;
    }

    #endregion

    #region Speed Curve Methods

    /// <summary>
    /// 節流後的繪圖更新請求
    /// </summary>
    public void ThrottleRequestPlotUpdate()
    {
        if (_isDisposed || _isPlotUpdatePending) return;

        _isPlotUpdatePending = true;
        Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
        {
            _isPlotUpdatePending = false;
            if (!_isDisposed)
            {
                _logger.Debug("[M8314AA] 執行繪圖更新 Invoke");
                RequestPlotUpdate?.Invoke();
            }
        }), System.Windows.Threading.DispatcherPriority.DataBind);
    }

    private void ThrottleUpdateRpmSettings()
    {
        if (_isDisposed || _isRpmUpdatePending) return;

        _isRpmUpdatePending = true;
        Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
        {
            _isRpmUpdatePending = false;
            if (!_isDisposed)
            {
                UpdateRpmSettings();
            }
        }), System.Windows.Threading.DispatcherPriority.DataBind);
    }

    private void UpdateRpmSettings()
    {
        if (_isInitialLoading || _isDisposed) return;
        try
        {
            uint rp1 = Field0700?.Field?.NumericValue ?? 0;
            uint rp2 = Field0800?.Field?.NumericValue ?? 0;

            // 透過暫存器值查詢對應的 RPM（已排序列表，不能用陣列索引）
            decimal closeLoopRpm = 0;
            uint closeLoopIdx = RpmSettingCloseLoopSelectedIndex ?? 0;
            var item = RpmSettingCloseLoop?.FirstOrDefault(x => x.Index == closeLoopIdx);
            if (item?.Value != null)
            {
                closeLoopRpm = Convert.ToDecimal(item.Value);
            }

            // RP1 = 閉環轉速 * RP1(%) / 100, where RP1(%) = rp1 * 0.782
            decimal val1 = (rp1 * 0.782m * closeLoopRpm / 100m);
            Rpm1Setting = Math.Round(val1, 2).ToString("F2", CultureInfo.InvariantCulture);

            // RP2 = 閉環轉速 * RP2(%) / 100, where RP2(%) = rp2 * 0.782 + offset
            // CCC 模式偏移量為 25.71；COO/CCO 模式為 50.73
            uint fanCurveMode = Field0400?.Field?.NumericValue ?? 0;
            bool isCccMode = (fanCurveMode == 3);
            decimal rp2Offset = isCccMode ? 25.71m : 50.73m;
            decimal val2 = ((rp2 * 0.782m + rp2Offset) * closeLoopRpm / 100m);
            Rpm2Setting = Math.Round(val2, 2).ToString("F2", CultureInfo.InvariantCulture);

            _logger.Debug($"[M8314AA] RPM Settings: RP1={Rpm1Setting}, RP2={Rpm2Setting}");
        }
        catch { }
    }

    private void ThrottleUpdateSpeedCurvePoints()
    {
        if (_isDisposed || _isSpeedCurveUpdatePending) return;

        _isSpeedCurveUpdatePending = true;
        Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
        {
            _isSpeedCurveUpdatePending = false;
            if (!_isDisposed)
            {
                UpdateSpeedCurvePoints();
            }
        }), System.Windows.Threading.DispatcherPriority.DataBind);
    }

    private void UpdateSpeedCurvePoints()
    {
        if (_isInitialLoading || _isDisposed) return;

        try
        {
            uint xp1 = Field0303?.Field?.NumericValue ?? 0;
            uint xp2 = Field0402?.Field?.NumericValue ?? 0;
            uint yp1 = Field0500?.Field?.NumericValue ?? 0;
            uint yp2 = Field0600?.Field?.NumericValue ?? 0;

            Xp1Setting = FormattableString.Invariant($"{xp1 * 1.564:F2}%");
            Xp2Setting = FormattableString.Invariant($"{xp2 * 3.128 + 53.08:F2}%");
            Yp1Setting = FormattableString.Invariant($"{yp1 * 1.564:F2}%");
            Yp2Setting = FormattableString.Invariant($"{yp2 * 1.564 + 51.52:F2}%");

            // Min. Duty(%) = YP1(%) * 0.5 = yp1 * 1.564 * 0.5 = yp1 * 0.782
            MinDutySetting = FormattableString.Invariant($"{yp1 * 0.782:F2}");

            UpdateSpeedCurveStartStopInfo();

            _logger.Debug($"[M8314AA] Speed Curve Points: XP1={Xp1Setting}, XP2={Xp2Setting}, YP1={Yp1Setting}, YP2={Yp2Setting}");

            ThrottleRequestPlotUpdate();
        }
        catch { }
    }

    private void UpdateSpeedCurveStartStopInfo()
    {
        try
        {
            double xp1 = 0, xp1Mode = 0, xp2 = 0;
            if (!string.IsNullOrEmpty(Xp1Setting) && double.TryParse(Xp1Setting.Replace("%", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double dx1)) xp1 = dx1;
            if (!string.IsNullOrEmpty(Xp2Setting) && double.TryParse(Xp2Setting.Replace("%", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double dx2)) xp2 = dx2;

            if (Field0806?.Field?.ItemList != null &&
                Field0806.Field.NumericValue < Field0806.Field.ItemList.Count)
            {
                string? valStr = Field0806.Field.ItemList[(int)Field0806.Field.NumericValue]?.ToString();
                if (!double.TryParse(valStr, NumberStyles.Any, CultureInfo.InvariantCulture, out xp1Mode))
                {
                    xp1Mode = (Field0806.Field.NumericValue) * 3.125;
                }
            }
            else
            {
                xp1Mode = (Field0806?.Field?.NumericValue ?? 0) * 3.125;
            }

            bool isMinMode = Field0406?.Field?.NumericValue == 1;
            uint fanCurveMode = Field0400?.Field?.NumericValue ?? 0;

            RunStartPoint = 0;
            RunStopPoint = null;
            Close2OpenPoint = null;
            Open2ClosePoint = null;

            if (xp1 >= 0)
            {
                if (!isMinMode)
                {
                    // Shutdown 模式：依 xp1Mode 值決定起轉點/停轉點
                    if (xp1Mode > 0)
                    {
                        RunStartPoint = (decimal?)Math.Round(xp1Mode + 1.2, 3);
                        RunStopPoint = (decimal?)Math.Round(xp1Mode, 3);
                    }
                    else
                    {
                        // xp1Mode = 0：起轉點為 0，停轉點隱藏
                        RunStartPoint = 0;
                        RunStopPoint = null;
                    }
                }

                switch (fanCurveMode)
                {
                    case 0: // COO
                        if (!isMinMode && xp1Mode == 0 && xp1 == 0)
                        {
                            // Shutdown ③：xp1Mode=0, XP1=0
                            Close2OpenPoint = 0;
                            Open2ClosePoint = null;
                        }
                        else
                        {
                            // Shutdown ①②、Minimum
                            Close2OpenPoint = (decimal?)(xp1 + 1.2);
                            Open2ClosePoint = (decimal?)xp1;
                        }
                        break;
                    case 1: // CCO
                        Close2OpenPoint = (decimal?)(xp2 + 1.2);
                        Open2ClosePoint = (decimal?)xp2;
                        break;
                    case 3: // CCC — 全閉環，無 Close/Open 切換
                        Close2OpenPoint = null;
                        Open2ClosePoint = null;
                        break;
                }
            }
        }
        catch { }
    }

    private void UpdateSpeedCurveLists()
    {
        if (_isUpdatingSpeedCurveLists || Field0400?.Field == null) return;
        _isUpdatingSpeedCurveLists = true;
        try
        {
            // XP1 (Field0303): 5-bit, 0-31, val×1.564
            if (Field0303?.Field != null && (Field0303.Field.ItemList == null || !Field0303.Field.ItemList.Any()))
            {
                Field0303.Field.ItemList = Enumerable.Range(0, 32).Select(i => (object?)FormattableString.Invariant($"{i * 1.564:F2}")).ToList();
                Field0303.Field.Refresh();
            }
            // XP2 (Field0402): 4-bit, 0-15, val×3.128+53.08
            if (Field0402?.Field != null && (Field0402.Field.ItemList == null || !Field0402.Field.ItemList.Any()))
            {
                Field0402.Field.ItemList = Enumerable.Range(0, 16).Select(i => (object?)FormattableString.Invariant($"{i * 3.128 + 53.08:F2}")).ToList();
                Field0402.Field.Refresh();
            }
            // YP1 (Field0500): 5-bit, 0-31, val×1.564
            if (Field0500?.Field != null && (Field0500.Field.ItemList == null || !Field0500.Field.ItemList.Any()))
            {
                Field0500.Field.ItemList = Enumerable.Range(0, 32).Select(i => (object?)FormattableString.Invariant($"{i * 1.564:F2}")).ToList();
                Field0500.Field.Refresh();
            }

            uint mode = Field0400.Field.NumericValue;
            bool isOOO = (mode == 2);
            bool isCCC = (mode == 3);
            bool isCooCop = (mode == 0);

            // 推送 Speed Curve 模式到配置服務（供 Online RPM 公式使用）
            _mxxxxConfigService.CurrentConfig.SpeedCurveMode = (int)mode;

            // 清除非當前模式的速度曲線警告
            if (mode != 0) CooSpeedCurveWarning = null; // COO = 0
            if (mode != 1) CcoSpeedCurveWarning = null; // CCO = 1
            if (!isOOO) OooSpeedCurveWarning = null;     // OOO = 2
            if (!isCCC) CccSpeedCurveWarning = null;     // CCC = 3

            if (isOOO)
            {
                _logger.Information("[M8314AA] Switching to OOO Mode: Updating XP3/YP3 labels and formulas");

                // RP1 → XP3(%): 6-bit, 0-63, val×0.782+50.73
                if (Field0700?.Field != null)
                {
                    Field0700.Field.Name = "XP3(%)";
                    Field0700.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{i * 0.782 + 50.73:F2}")).ToList();
                    Field0700.Field.Refresh();
                }
                // RP2 → YP3(%): 6-bit, 0-62, val×0.782+50.73
                if (Field0800?.Field != null)
                {
                    Field0800.Field.Name = "YP3(%)";
                    Field0800.Field.ItemList = Enumerable.Range(0, 63).Select(i => (object?)FormattableString.Invariant($"{i * 0.782 + 50.73:F2}")).ToList();
                    Field0800.Field.Refresh();
                }

                // YP2 formula change for OOO: 5-bit, 0-31, val×1.564+26.49
                if (Field0600?.Field != null)
                {
                    Field0600.Field.ItemList = Enumerable.Range(0, 32).Select(i => (object?)FormattableString.Invariant($"{i * 1.564 + 26.49:F2}")).ToList();
                    Field0600.Field.Refresh();
                }

                // XP2 formula change for OOO: 4-bit, 0-15, val×3.128+28.05
                if (Field0402?.Field != null)
                {
                    Field0402.Field.ItemList = Enumerable.Range(0, 16).Select(i => (object?)FormattableString.Invariant($"{i * 3.128 + 28.05:F2}")).ToList();
                    Field0402.Field.Refresh();
                }

                if (Field0500?.Field != null)
                {
                    Field0500.Field.Name = "YP1(%)";
                }
            }
            else
            {

                // Restore Standard Mode
                if (Field0700?.Field != null)
                {
                    Field0700.Field.Name = "RP1(%)";
                    Field0700.Field.ItemList = Enumerable.Range(0, 64).Select(i => (object?)FormattableString.Invariant($"{i * 0.782:F2}")).ToList();
                    Field0700.Field.Refresh();
                }
                if (Field0800?.Field != null)
                {
                    Field0800.Field.Name = "RP2(%)";
                    // CCC 模式使用不同偏移量：25.71；COO/CCO 模式使用 50.73
                    double rp2Offset = isCCC ? 25.71 : 50.73;
                    Field0800.Field.ItemList = Enumerable.Range(0, 63).Select(i => (object?)FormattableString.Invariant($"{i * 0.782 + rp2Offset:F2}")).ToList();
                    Field0800.Field.Refresh();
                }

                // YP2/RP3 restore: 5-bit, 0-31, val×1.564+51.52
                if (Field0600?.Field != null)
                {
                    Field0600.Field.Name = isCCC ? "RP3(%)" : "YP2(%)";
                    Field0600.Field.ItemList = Enumerable.Range(0, 32).Select(i => (object?)FormattableString.Invariant($"{i * 1.564 + 51.52:F2}")).ToList();
                    Field0600.Field.Refresh();
                }

                // XP2 restore: 4-bit, 0-15, val×3.128+53.08
                if (Field0402?.Field != null)
                {
                    Field0402.Field.ItemList = Enumerable.Range(0, 16).Select(i => (object?)FormattableString.Invariant($"{i * 3.128 + 53.08:F2}")).ToList();
                    Field0402.Field.Refresh();
                }

                if (Field0500?.Field != null)
                {
                    Field0500.Field.Name = "YP1(%)";
                }
            }

            // 動態計算 XP1 Shutdown Mode(%) 下拉選單（所有模式共用）
            // 根據目前 XP1 值，計算四個選項：XP1, XP1-3.125, XP1-6.25, XP1-9.375（最小值為 0）
            if (Field0806?.Field != null && Field0303?.Field != null)
            {
                double xp1Val = Field0303.Field.NumericValue * 1.564;
                Field0806.Field.ItemList = new List<object?>
                {
                    FormattableString.Invariant($"{xp1Val:F2}"),
                    FormattableString.Invariant($"{Math.Max(0, Math.Round(xp1Val - 3.125, 2)):F2}"),
                    FormattableString.Invariant($"{Math.Max(0, Math.Round(xp1Val - 6.25, 2)):F2}"),
                    FormattableString.Invariant($"{Math.Max(0, Math.Round(xp1Val - 9.375, 2)):F2}")
                };
                Field0806.Field.Refresh();
            }

            // 模式切換時自動指派預設 RPM 選項
            AutoAssignRpmSelections(mode);
        }
        catch (Exception ex) { _logger.Error($"[M8314AA] UpdateSpeedCurveLists Error: {ex.Message}"); }
        finally
        {
            _isUpdatingSpeedCurveLists = false;
        }
    }

    /// <summary>
    /// 模式切換時自動指派預設 RPM 選項（選擇最高 RPM 值）
    /// </summary>
    private void AutoAssignRpmSelections(uint mode)
    {
        if (RpmSettingCloseLoop == null || RpmSettingCloseLoop.Count == 0) return;
        uint lastIndex = RpmSettingCloseLoop.Last().Index;

        // 確保兩個下拉選單都有預設值（最大 RPM）
        if (RpmSettingCloseLoopSelectedIndex == null || RpmSettingCloseLoopSelectedIndex == 0)
            RpmSettingCloseLoopSelectedIndex = lastIndex;
        if (RpmSettingOpenLoopSelectedIndex == null || RpmSettingOpenLoopSelectedIndex == 0)
            RpmSettingOpenLoopSelectedIndex = lastIndex;

        // 模式特定邏輯：COO/CCC 模式下開環跟隨閉環
        switch (mode)
        {
            case 0: // COO
            case 3: // CCC
                RpmSettingOpenLoopSelectedIndex = RpmSettingCloseLoopSelectedIndex;
                break;
        }
    }

    private void UpdateFgRatioList()
    {
        if (_isUpdatingFgRatio || Field0900?.Field == null) return;
        _isUpdatingFgRatio = true;
        try
        {
            // M8314AA 固定使用 soValue=4
            decimal soValue = 4;

            // 建立原始表格（分段公式 + i==0/i==0x20 為 null）
            var rawTable = new List<ComboBoxDataModel>();
            for (uint i = 0; i < 64; i++)
            {
                if (i == 0x00 || i == 0x20)
                {
                    rawTable.Add(new ComboBoxDataModel(i, null));
                }
                else if (i < 0x20)
                {
                    decimal val = Math.Round(30690m * i * 4 / 31m / soValue, 1);
                    rawTable.Add(new ComboBoxDataModel(i, val));
                }
                else
                {
                    decimal val = Math.Round(30690m * 4 / (i - 0x20) / soValue, 1);
                    rawTable.Add(new ComboBoxDataModel(i, val));
                }
            }

            // 過濾 null 項目並依 RPM 值排序
            var sortedTable = rawTable
                .Where(x => x.Value != null)
                .OrderBy(x => Convert.ToDecimal(x.Value))
                .ToList();

            // 更新 FG Ratio 暫存器下拉選單
            Field0900.Field.ComboBoxList = sortedTable;
            Field0900.Field.Refresh();

            RpmSettingCloseLoop = new List<ComboBoxDataModel>(sortedTable);
            RpmSettingOpenLoop = new List<ComboBoxDataModel>(sortedTable);

            _logger.Debug($"[M8314AA] FG Ratio List updated (soValue={soValue}, entries={sortedTable.Count})");
        }
        catch (Exception ex) { _logger.Error($"[M8314AA] UpdateFgRatioList Error: {ex.Message}"); }
        finally
        {
            _isUpdatingFgRatio = false;
        }
    }

    /// <summary>
    /// Speed Curve 欄位值變更事件處理
    /// </summary>
    private void OnSpeedCurveFieldPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FieldModel.NumericValue) || _isDisposed) return;

        // RPM 計算
        if (sender == Field0700?.Field || sender == Field0800?.Field || sender == Field0900?.Field)
        {
            ThrottleUpdateRpmSettings();
        }

        // Speed Curve 座標計算
        if (sender == Field0303?.Field || sender == Field0402?.Field ||
            sender == Field0500?.Field || sender == Field0600?.Field ||
            sender == Field0700?.Field || sender == Field0800?.Field ||
            sender == Field0406?.Field || sender == Field0806?.Field)
        {
            ThrottleUpdateSpeedCurvePoints();
        }

        // Speed Curve 列表與標籤更新（模式切換或 XP1 值變更時觸發）
        if (!_isUpdatingSpeedCurveLists &&
            (sender == Field0400?.Field || sender == Field0303?.Field))
        {
            UpdateSpeedCurveLists();
            ThrottleRequestPlotUpdate();
        }

        // FG Ratio 列表更新
        if (!_isUpdatingFgRatio && sender == Field0300?.Field)
        {
            UpdateFgRatioList();
        }
    }

    #endregion

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        _logger.Information("[M8314AA] Disposing ViewModel resources...");

        _bindingCts?.Cancel();
        _bindingCts?.Dispose();
        _bindingCts = null;

        _messenger.UnregisterAll(this);
        _operationModeService.PropertyChanged -= OnOperationModeServicePropertyChanged;

        _logger.Information("[M8314AA] ViewModel resources released.");
        GC.SuppressFinalize(this);
    }
}
