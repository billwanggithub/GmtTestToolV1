using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Models;
using GmtTestTool.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace GmtTestTool.ViewModels
{
    public partial class G8201ViewModel : SpecificChipViewModelBase, IDisposable
    {
        public override string ChipName => "G8201";
        private readonly ILogger _logger;
        private readonly II2cService _i2cService;
        private readonly IOperationModeService _operationModeService;

        [ObservableProperty]
        private bool _isBackdoorControlsVisible;

        [ObservableProperty]
        private string _backDoorStatus = "Unknown";

        [ObservableProperty]
        private Brush _backDoorStatusColor = Brushes.Gray;

        // --- Voltage Controls (使用 Helper 簡化) ---
        private readonly Dictionary<string, VoltageControlHelper> _voltageControls = new();

        [ObservableProperty] public int _vpos1Value;
        [ObservableProperty] public List<decimal> _vpos1ItemList = new();

        [ObservableProperty] public int _vpos2Value;
        [ObservableProperty] public List<decimal> _vpos2ItemList = new();

        [ObservableProperty] public int _vpos3Value;
        [ObservableProperty] public List<decimal> _vpos3ItemList = new();

        [ObservableProperty] public int _vneg1Value;
        [ObservableProperty] public List<decimal> _vneg1ItemList = new();

        [ObservableProperty] public int _vneg2Value;
        [ObservableProperty] public List<decimal> _vneg2ItemList = new();

        [ObservableProperty] public int _vneg3Value;
        [ObservableProperty] public List<decimal> _vneg3ItemList = new();

        [ObservableProperty] public int _vghValue;
        [ObservableProperty] public List<decimal> _vghItemList = new();

        [ObservableProperty] public int _vglValue;
        [ObservableProperty] public List<decimal> _vglItemList = new();

        // --- Voltage Lists (grouped) ---
        [ObservableProperty] private List<RegisterItemViewModel> _vcomVarList = new();
        [ObservableProperty] private List<RegisterItemViewModel> _vpddVarList = new();
        [ObservableProperty] private List<RegisterItemViewModel> _vglDisThVarList = new();
        [ObservableProperty] private List<RegisterItemViewModel> _vddVarList = new();

        // --- Flags ---
        [ObservableProperty] private List<FieldModel> _faultFlagList = new();
        [ObservableProperty] private int _faultLoopValue;
        private bool _isMonitorFaultFlag;
        private int _readErrorCount = 0;

        [ObservableProperty] private bool _isFaultMonitorError = false;
        [ObservableProperty] private string _faultMonitorErrorMessage = string.Empty;

        [ObservableProperty] private List<FieldModel> _bypassBitList = new();

        // --- PG Sel ---
        [ObservableProperty] private List<string> _pgSelItemList = new();
        [ObservableProperty] private int _pgSelValue;
        private RegisterItemViewModel? _pgSelReg;

        // --- AllowEditReadOnly proxy for register templates ---
        public bool AllowEditReadOnly => RegisterView is RegisterViewViewModel rv && rv.AllowEditReadOnly;

        // --- Initialization Guard ---
        private bool _isInitializing = false;
        private bool _isInitialized = false;

        public G8201ViewModel(ILogger logger, II2cService i2cService, IOperationModeService operationModeService)
        {
            _logger = logger;
            _i2cService = i2cService;
            _operationModeService = operationModeService;

            IsBackdoorControlsVisible = _operationModeService.CurrentMode != Models.OperationMode.UserMode;
            _operationModeService.PropertyChanged += OnOperationModeChanged;

            InitializeVoltageControlHelpers();

            _logger.Information($"[G8201] ViewModel initialized. Mode: {_operationModeService.CurrentMode}, IsBackdoorControlsVisible: {IsBackdoorControlsVisible}");
        }

        private void InitializeVoltageControlHelpers()
        {
            _voltageControls["vpos1"] = new VoltageControlHelper("VPOS1", 2.0m, 0.01m);
            _voltageControls["vpos2"] = new VoltageControlHelper("VPOS2", 5.0m, 0.015m);
            _voltageControls["vpos3"] = new VoltageControlHelper("VPOS3", 9.0m, 0.021m);
            _voltageControls["vneg1"] = new VoltageControlHelper("VNEG1", -2.0m, -0.01m);
            _voltageControls["vneg2"] = new VoltageControlHelper("VNEG2", -5.0m, -0.015m);
            _voltageControls["vneg3"] = new VoltageControlHelper("VNEG3", -9.0m, -0.021m);
            _voltageControls["vgh"] = new VoltageControlHelper("VGH", 10.0m, 0.06m, lsbBits: 1);
            _voltageControls["vgl"] = new VoltageControlHelper("VGL", -10.0m, -0.06m, lsbBits: 1);
        }

        private void OnOperationModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
            {
                IsBackdoorControlsVisible = _operationModeService.CurrentMode != Models.OperationMode.UserMode;
            }
        }

        protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.PropertyName == nameof(RegisterView))
            {
                UnsubscribeRegisterTreeEvents();
                _isInitialized = false;

                if (RegisterView?.RegisterTree != null)
                {
                    RegisterView.RegisterTree.CollectionChanged += RegisterTree_CollectionChanged;
                }

                InitializeBindings();
            }
        }

        private System.Collections.ObjectModel.ObservableCollection<RegisterItemViewModel>? _previousRegisterTree = null;

        private void UnsubscribeRegisterTreeEvents()
        {
            if (_previousRegisterTree != null)
            {
                _previousRegisterTree.CollectionChanged -= RegisterTree_CollectionChanged;
                _previousRegisterTree = null;
            }

            if (RegisterView?.RegisterTree != null)
            {
                _previousRegisterTree = RegisterView.RegisterTree;
            }
        }

        private void RegisterTree_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add ||
                e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
            {
                InitializeBindings();
            }
        }

        private void InitializeBindings()
        {
            if (RegisterView == null) return;

            if (RegisterView.RegisterTree == null || RegisterView.RegisterTree.Count == 0)
            {
                _logger.Debug("[G8201] RegisterTree not yet loaded, delaying initialization");
                return;
            }

            if (_isInitialized)
            {
                _logger.Debug("[G8201] Already initialized, skipping");
                return;
            }

            _isInitializing = true;
            _logger.Debug("[G8201] Initializing bindings...");

            InitializeVoltageControls();
            InitializeVoltageVarList();
            InitializeFaultFlags();
            InitializeBypassFlags();
            InitializePgSelControl();

            _isInitializing = false;
            _isInitialized = true;
            _logger.Information("[G8201] Bindings initialized successfully (manual read required).");
        }

        private void InitializeVoltageControls()
        {
            // VPOS1: LSB=0x01, MSB=0x02
            var vpos1 = _voltageControls["vpos1"];
            vpos1.Lsb = FindRegisterItem(0x01);
            vpos1.Msb = FindRegisterItem(0x02);
            Vpos1ItemList = vpos1.GenerateItemList();
            Vpos1Value = vpos1.SyncFromRegisters();
            vpos1.SubscribeToChanges(() => Vpos1Value = vpos1.SyncFromRegisters());

            // VPOS2: LSB=0x05, MSB=0x06
            var vpos2 = _voltageControls["vpos2"];
            vpos2.Lsb = FindRegisterItem(0x05);
            vpos2.Msb = FindRegisterItem(0x06);
            Vpos2ItemList = vpos2.GenerateItemList();
            Vpos2Value = vpos2.SyncFromRegisters();
            vpos2.SubscribeToChanges(() => Vpos2Value = vpos2.SyncFromRegisters());

            // VPOS3: LSB=0x09, MSB=0x0A
            var vpos3 = _voltageControls["vpos3"];
            vpos3.Lsb = FindRegisterItem(0x09);
            vpos3.Msb = FindRegisterItem(0x0A);
            Vpos3ItemList = vpos3.GenerateItemList();
            Vpos3Value = vpos3.SyncFromRegisters();
            vpos3.SubscribeToChanges(() => Vpos3Value = vpos3.SyncFromRegisters());

            // VNEG1: LSB=0x03, MSB=0x04
            var vneg1 = _voltageControls["vneg1"];
            vneg1.Lsb = FindRegisterItem(0x03);
            vneg1.Msb = FindRegisterItem(0x04);
            Vneg1ItemList = vneg1.GenerateItemList();
            Vneg1Value = vneg1.SyncFromRegisters();
            vneg1.SubscribeToChanges(() => Vneg1Value = vneg1.SyncFromRegisters());

            // VNEG2: LSB=0x07, MSB=0x08
            var vneg2 = _voltageControls["vneg2"];
            vneg2.Lsb = FindRegisterItem(0x07);
            vneg2.Msb = FindRegisterItem(0x08);
            Vneg2ItemList = vneg2.GenerateItemList();
            Vneg2Value = vneg2.SyncFromRegisters();
            vneg2.SubscribeToChanges(() => Vneg2Value = vneg2.SyncFromRegisters());

            // VNEG3: LSB=0x0B, MSB=0x0C
            var vneg3 = _voltageControls["vneg3"];
            vneg3.Lsb = FindRegisterItem(0x0B);
            vneg3.Msb = FindRegisterItem(0x0C);
            Vneg3ItemList = vneg3.GenerateItemList();
            Vneg3Value = vneg3.SyncFromRegisters();
            vneg3.SubscribeToChanges(() => Vneg3Value = vneg3.SyncFromRegisters());

            // VGH: LSB=0x0F (bit[0]), MSB=0x10
            var vgh = _voltageControls["vgh"];
            vgh.Lsb = FindRegisterItem(0x0F);
            vgh.Msb = FindRegisterItem(0x10);
            VghItemList = vgh.GenerateItemList();
            VghValue = vgh.SyncFromRegisters();
            vgh.SubscribeToChanges(() => VghValue = vgh.SyncFromRegisters());

            // VGL: LSB=0x11 (bit[0]), MSB=0x12
            var vgl = _voltageControls["vgl"];
            vgl.Lsb = FindRegisterItem(0x11);
            vgl.Msb = FindRegisterItem(0x12);
            VglItemList = vgl.GenerateItemList();
            VglValue = vgl.SyncFromRegisters();
            vgl.SubscribeToChanges(() => VglValue = vgl.SyncFromRegisters());
        }

        private void InitializeVoltageVarList()
        {
            List<RegisterItemViewModel> GetFields(uint addr) =>
                FindRegisterItem(addr)?.Children
                    .Where(c => c.Type == RegisterItemViewModel.ItemType.Field
                             && !(c.Field?.Name == "RESERVED"))
                    .ToList() ?? new();

            VcomVarList = GetFields(0x0D);
            VpddVarList = GetFields(0x0E);
            VglDisThVarList = GetFields(0x13);
            VddVarList = GetFields(0x14);
        }

        private void InitializeFaultFlags()
        {
            var fault1 = FindRegisterItem(0x22);
            var fault2 = FindRegisterItem(0x23);
            var list = new List<FieldModel>();
            if (fault1?.Register?.Fields != null) list.AddRange(fault1.Register.Fields);
            if (fault2?.Register?.Fields != null) list.AddRange(fault2.Register.Fields);
            FaultFlagList = list;
        }

        private void InitializeBypassFlags()
        {
            var bypass1 = FindRegisterItem(0x1E);
            var bypass2 = FindRegisterItem(0x1F);
            var bypassList = new List<FieldModel>();
            if (bypass1?.Register?.Fields != null) bypassList.AddRange(bypass1.Register.Fields);
            if (bypass2?.Register?.Fields != null) bypassList.AddRange(bypass2.Register.Fields);
            BypassBitList = bypassList;
        }

        private void InitializePgSelControl()
        {
            _pgSelReg = FindRegisterItem(0xE0);
            InitializePgSelList();
            if (_pgSelReg?.Register != null)
            {
                PgSelValue = (int)_pgSelReg.Register.Value;
                _pgSelReg.Register.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(RegisterModel.Value))
                    {
                        PgSelValue = (int)(_pgSelReg.Register?.Value ?? 0);
                    }
                };
            }
        }

        private RegisterItemViewModel? FindRegisterItem(uint address)
        {
            if (RegisterView?.RegisterTree == null) return null;

            foreach (var peripheral in RegisterView.RegisterTree)
            {
                if (peripheral.Type != RegisterItemViewModel.ItemType.Peripheral) continue;

                foreach (var regItem in peripheral.Children)
                {
                    if (regItem.Type == RegisterItemViewModel.ItemType.Register && regItem.Register != null)
                    {
                        uint regAddr = peripheral.Peripheral!.BaseAddress + regItem.Register.AddressOffset;
                        if (regAddr == address) return regItem;
                    }
                }
            }
            return null;
        }

        #region Voltage Value Change Handlers
        partial void OnVpos1ValueChanged(int value) =>
            _voltageControls["vpos1"].UpdateRegisters(value, _isInitializing);

        partial void OnVpos2ValueChanged(int value) =>
            _voltageControls["vpos2"].UpdateRegisters(value, _isInitializing);

        partial void OnVpos3ValueChanged(int value) =>
            _voltageControls["vpos3"].UpdateRegisters(value, _isInitializing);

        partial void OnVneg1ValueChanged(int value) =>
            _voltageControls["vneg1"].UpdateRegisters(value, _isInitializing);

        partial void OnVneg2ValueChanged(int value) =>
            _voltageControls["vneg2"].UpdateRegisters(value, _isInitializing);

        partial void OnVneg3ValueChanged(int value) =>
            _voltageControls["vneg3"].UpdateRegisters(value, _isInitializing);

        partial void OnVghValueChanged(int value) =>
            _voltageControls["vgh"].UpdateRegisters(value, _isInitializing);

        partial void OnVglValueChanged(int value) =>
            _voltageControls["vgl"].UpdateRegisters(value, _isInitializing);
        #endregion

        #region Commands
        [RelayCommand]
        private async Task ReadTwoBytesVoltage(string voltageName)
        {
            if (_voltageControls.TryGetValue(voltageName.ToLower(), out var helper))
            {
                await helper.ReadAsync();
            }
        }

        [RelayCommand]
        private async Task WriteTwoBytesVoltage(string voltageName)
        {
            if (_voltageControls.TryGetValue(voltageName.ToLower(), out var helper))
            {
                await helper.WriteAsync();
            }
        }

        [RelayCommand]
        private async Task StartReadFault(string mode)
        {
            _isMonitorFaultFlag = (mode == "continuous");
            _readErrorCount = 0;
            ClearFaultMonitorError();

            _logger.Information($"[G8201] Start Read Fault ({mode})");

            var fault1 = FindRegisterItem(0x22);
            var fault2 = FindRegisterItem(0x23);

            if (fault1 == null && fault2 == null) return;

            await Task.Run(async () =>
            {
                while (_isMonitorFaultFlag || mode == "once")
                {
                    UpdateFaultProgressUI();

                    var (hasError, errorMessage) = await ReadFaultRegistersAsync(fault1, fault2);

                    if (hasError)
                    {
                        HandleFaultMonitorError(errorMessage);
                        break;
                    }

                    _readErrorCount = 0;

                    if (mode == "once") break;
                    if (!_isMonitorFaultFlag) break;

                    await Task.Delay(1000);
                }

                ResetFaultProgressUI();
            });
        }

        private void ClearFaultMonitorError()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                IsFaultMonitorError = false;
                FaultMonitorErrorMessage = string.Empty;
            });
        }

        private void UpdateFaultProgressUI()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                FaultLoopValue = (FaultLoopValue + 2) % 12;
            });
        }

        private void ResetFaultProgressUI()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                FaultLoopValue = 0;
            });
        }

        private async Task<(bool hasError, string errorMessage)> ReadFaultRegistersAsync(
            RegisterItemViewModel? fault1,
            RegisterItemViewModel? fault2)
        {
            const int TimeoutMs = 1800;

            if (fault1 != null)
            {
                var (success, message) = await ReadSingleFaultRegisterAsync(fault1, "FLT1", TimeoutMs);
                if (!success) return (true, message);
            }

            if (fault2 != null)
            {
                var (success, message) = await ReadSingleFaultRegisterAsync(fault2, "FLT2", TimeoutMs);
                if (!success) return (true, message);
            }

            return (false, string.Empty);
        }

        private async Task<(bool success, string message)> ReadSingleFaultRegisterAsync(
            RegisterItemViewModel register,
            string registerName,
            int timeoutMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            if (register.ReadRegisterAction != null)
            {
                await register.ReadRegisterAction(register, System.Threading.CancellationToken.None);
            }

            sw.Stop();

            if (sw.ElapsedMilliseconds > timeoutMs)
            {
                var errorMessage = $"{registerName} 讀取超時 ({sw.ElapsedMilliseconds}ms)";
                _logger.Warning($"[G8201] {errorMessage}");
                return (false, errorMessage);
            }

            return (true, string.Empty);
        }

        private void HandleFaultMonitorError(string errorMessage)
        {
            _readErrorCount++;
            _logger.Warning($"[G8201] 監控旗標讀取錯誤（第 {_readErrorCount} 次）");

            _isMonitorFaultFlag = false;

            Application.Current.Dispatcher.Invoke(() =>
            {
                IsFaultMonitorError = true;
                FaultMonitorErrorMessage = "I2C 讀取錯誤";

                MessageBox.Show(
                    $"監控旗標時發生 I2C 讀取錯誤，已停止監控。\n\n錯誤: {errorMessage}",
                    "監控錯誤",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            });
        }

        [RelayCommand]
        private void StopReadFault()
        {
            _isMonitorFaultFlag = false;
            _readErrorCount = 0;
            IsFaultMonitorError = false;
            FaultMonitorErrorMessage = string.Empty;
            _logger.Information("[G8201] Stop Read Fault");
        }

        [RelayCommand]
        private async Task WriteBypassRegister()
        {
            var bypass1 = FindRegisterItem(0x1E);
            var bypass2 = FindRegisterItem(0x1F);

            if (bypass1 != null && bypass1.WriteRegisterCommand.CanExecute(null)) await bypass1.WriteRegisterCommand.ExecuteAsync(null);
            if (bypass2 != null && bypass2.WriteRegisterCommand.CanExecute(null)) await bypass2.WriteRegisterCommand.ExecuteAsync(null);
        }

        #endregion

        #region Backdoor / PG Sel

        [RelayCommand]
        private async Task EnterBackDoor()
        {
            try
            {
                _logger.Information("[G8201] Entering BackDoor Mode...");
                byte deviceAddress = GetI2cAddress(0x48);
                byte targetRegister = 0xF0;

                if (!await _i2cService.WriteBytesAsync(deviceAddress, targetRegister, new byte[] { 0xAB }))
                {
                    UpdateStatus("NACK (Step 1)", Brushes.Red); return;
                }
                await Task.Delay(50);
                if (!await _i2cService.WriteBytesAsync(deviceAddress, targetRegister, new byte[] { 0xBA }))
                {
                    UpdateStatus("NACK (Step 2)", Brushes.Red); return;
                }
                UpdateStatus("BackDoor", Brushes.Blue);
            }
            catch (Exception ex) { _logger.Error(ex.Message); UpdateStatus("Error", Brushes.Red); }
        }

        [RelayCommand]
        private async Task ExitBackDoor()
        {
            try
            {
                _logger.Information("[G8201] Exiting BackDoor Mode...");
                byte deviceAddress = GetI2cAddress(0x48);
                if (!await _i2cService.WriteBytesAsync(deviceAddress, 0xF0, new byte[] { 0x00 }))
                {
                    UpdateStatus("NACK", Brushes.Red); return;
                }
                UpdateStatus("General", Brushes.Green);
            }
            catch (Exception ex) { _logger.Error(ex.Message); UpdateStatus("Error", Brushes.Red); }
        }

        partial void OnPgSelValueChanged(int value)
        {
            if (_pgSelReg?.Register != null && _pgSelReg.Register.Value != value)
            {
                _pgSelReg.Register.Value = (uint)value;
                if (_pgSelReg.WriteRegisterCommand.CanExecute(null))
                    _ = _pgSelReg.WriteRegisterCommand.ExecuteAsync(null);
            }
        }

        private void InitializePgSelList()
        {
            if (_pgSelReg?.Register?.Fields == null || _pgSelReg.Register.Fields.Count == 0)
            {
                PgSelItemList = new List<string>();
                return;
            }

            var pgSelField = _pgSelReg.Register.Fields[0]; // PGSel[7:0] is the only field
            if (pgSelField.ItemList != null)
            {
                PgSelItemList = pgSelField.ItemList
                    .Select(item => item?.ToString() ?? string.Empty)
                    .ToList();
            }
            else
            {
                PgSelItemList = new List<string>();
            }
        }

        private byte GetI2cAddress(byte defaultAddress7Bit)
        {
            if (RegisterView?.SelectedChip != null && !string.IsNullOrEmpty(RegisterView.SelectedChip.Address))
            {
                string addrStr = RegisterView.SelectedChip.Address.Replace("0x", "", StringComparison.OrdinalIgnoreCase);
                try
                {
                    byte addr = Convert.ToByte(addrStr, 16);
                    return !RegisterView.SelectedChip.Is8BitAddress ? (byte)(addr << 1) : addr;
                }
                catch { }
            }
            return (byte)(defaultAddress7Bit << 1);
        }

        private void UpdateStatus(string status, Brush color)
        {
            BackDoorStatus = status;
            BackDoorStatusColor = color;
        }
        #endregion

        public void Dispose()
        {
            StopReadFault();
            UnsubscribeRegisterTreeEvents();
            if (_operationModeService != null)
                _operationModeService.PropertyChanged -= OnOperationModeChanged;
            _logger.Information("[G8201] Disposed.");
        }
    }
}
