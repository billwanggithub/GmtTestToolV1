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
        if (RegisterView == null) return;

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
                    if (retryCount < 2)
                    {
                        retryCount++;
                        await Task.Delay(200, token);
                        continue;
                    }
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
    }

    private void ClearAllFields()
    {
        Field0100 = null; Field0103 = null; Field0101 = null;
        Field0207 = null; Field0407 = null; Field0507 = null;
        Field0706 = null; Field0707 = null; Field0300 = null;
        Field0907 = null;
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
