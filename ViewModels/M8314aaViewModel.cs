using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using GmtTestTool.Helpers;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Interfaces;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GmtTestTool.ViewModels;

public partial class M8314aaViewModel : M8314ViewModelBase, IDisposable
{
    public override string ChipName => "M8314AA";

    private readonly ILogger _logger;
    private readonly IOperationModeService _operationModeService;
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

    #endregion

    #region Synthetic Properties

    /// <summary>
    /// DriveModeLowDuty (Synthetic 2-bit value from REG05[7] and REG02[7])
    /// bit[1] = Field0507, bit[0] = Field0207
    /// 00=SVPWM, 01=SPWM, 10=DPWM, 11=T-PWM
    /// </summary>
    [ObservableProperty] private int? _driveModeLowDuty;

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

    [ObservableProperty] private bool _isEditMode;

    [ObservableProperty] private bool _hasFields = false;

    public M8314aaViewModel(ILogger logger,
                           IMessenger messenger,
                           IOperationModeService operationModeService)
    {
        _logger = logger;
        _messenger = messenger;
        _operationModeService = operationModeService;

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
