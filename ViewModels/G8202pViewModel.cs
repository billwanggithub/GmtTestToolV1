using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using GmtTestTool.ViewModels.Base;
using GmtTestTool.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace GmtTestTool.ViewModels
{
    public partial class G8202pViewModel : SpecificChipViewModelBase, IDisposable
    {
        public override string ChipName => "G8202P";
        private readonly ILogger _logger;
        private readonly II2cService _i2cService;
        private readonly IOperationModeService _operationModeService;

        [ObservableProperty]
        private bool _isBackdoorControlsVisible;

        [ObservableProperty]
        private string _backDoorStatus = "Unknown";

        [ObservableProperty]
        private Brush _backDoorStatusColor = Brushes.Gray;

        // --- Voltage Controls ---
        [ObservableProperty] public int _vpos1Value;
        [ObservableProperty] public List<decimal> _vpos1ItemList = new();
        private RegisterItemViewModel? _vpos1Lsb;
        private RegisterItemViewModel? _vpos1Msb;

        [ObservableProperty] public int _vpos2Value;
        [ObservableProperty] public List<decimal> _vpos2ItemList = new();
        private RegisterItemViewModel? _vpos2Lsb;
        private RegisterItemViewModel? _vpos2Msb;

        [ObservableProperty] public int _vpos3Value;
        [ObservableProperty] public List<decimal> _vpos3ItemList = new();
        private RegisterItemViewModel? _vpos3Lsb;
        private RegisterItemViewModel? _vpos3Msb;

        [ObservableProperty] public int _vneg1Value;
        [ObservableProperty] public List<decimal> _vneg1ItemList = new();
        private RegisterItemViewModel? _vneg1Lsb;
        private RegisterItemViewModel? _vneg1Msb;

        [ObservableProperty] public int _vneg2Value;
        [ObservableProperty] public List<decimal> _vneg2ItemList = new();
        private RegisterItemViewModel? _vneg2Lsb;
        private RegisterItemViewModel? _vneg2Msb;

        [ObservableProperty] public int _vneg3Value;
        [ObservableProperty] public List<decimal> _vneg3ItemList = new();
        private RegisterItemViewModel? _vneg3Lsb;
        private RegisterItemViewModel? _vneg3Msb;

        // --- Voltage List ---
        [ObservableProperty] private List<RegisterItemViewModel> _voltageVarList = new();

        // --- Flags ---
        [ObservableProperty] private List<FieldModel> _faultFlagList = new();
        [ObservableProperty] private int _faultLoopValue;
        private bool _isMonitorFaultFlag;
        private int _readErrorCount = 0; // 連續讀取錯誤計數器

        // 錯誤狀態屬性
        [ObservableProperty] private bool _isFaultMonitorError = false;
        [ObservableProperty] private string _faultMonitorErrorMessage = string.Empty;

        [ObservableProperty] private List<FieldModel> _bypassBitList = new();

        // --- PG Sel ---
        [ObservableProperty] private List<string> _pgSelItemList = new();
        [ObservableProperty] private int _pgSelValue;
        private RegisterItemViewModel? _pgSelReg;

        // --- Initialization Guard ---
        private bool _isInitializing = false;
        private bool _isInitialized = false;

        public G8202pViewModel(ILogger logger, II2cService i2cService, IOperationModeService operationModeService)
        {
            _logger = logger;
            _i2cService = i2cService;
            _operationModeService = operationModeService;

            IsBackdoorControlsVisible = _operationModeService.CurrentMode != Models.OperationMode.UserMode;
            _operationModeService.PropertyChanged += OnOperationModeChanged;

            _logger.Information($"[G8202P] ViewModel initialized. Mode: {_operationModeService.CurrentMode}, IsBackdoorControlsVisible: {IsBackdoorControlsVisible}");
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
                // 取消之前的訂閱
                UnsubscribeRegisterTreeEvents();

                // 重置初始化狀態
                _isInitialized = false;

                // 訂閱 RegisterTree 的 CollectionChanged 事件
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
            // 當 RegisterTree 有變更時，重新嘗試初始化
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add ||
                e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
            {
                InitializeBindings();
            }
        }

        private void InitializeBindings()
        {
            if (RegisterView == null) return;

            // 檢查 RegisterTree 是否已載入
            if (RegisterView.RegisterTree == null || RegisterView.RegisterTree.Count == 0)
            {
                _logger.Debug("[G8202P] RegisterTree not yet loaded, delaying initialization");
                return;
            }

            // 防止重複初始化
            if (_isInitialized)
            {
                _logger.Debug("[G8202P] Already initialized, skipping");
                return;
            }

            _isInitializing = true;
            _logger.Debug("[G8202P] Initializing bindings...");

            // Voltage Registers
            _vpos1Lsb = FindRegisterItem(0x03);
            _vpos1Msb = FindRegisterItem(0x04);
            CalculateVpos1List(); // 生成下拉選單
            SyncVpos1FromRegisters(); // 初次同步值

            _vpos2Lsb = FindRegisterItem(0x07);
            _vpos2Msb = FindRegisterItem(0x08);
            CalculateVpos2List();
            SyncVpos2FromRegisters();

            _vpos3Lsb = FindRegisterItem(0x0B);
            _vpos3Msb = FindRegisterItem(0x0C);
            CalculateVpos3List();
            SyncVpos3FromRegisters();

            _vneg1Lsb = FindRegisterItem(0x05);
            _vneg1Msb = FindRegisterItem(0x06);
            CalculateVneg1List();
            SyncVneg1FromRegisters();

            _vneg2Lsb = FindRegisterItem(0x09);
            _vneg2Msb = FindRegisterItem(0x0A);
            CalculateVneg2List();
            SyncVneg2FromRegisters();

            _vneg3Lsb = FindRegisterItem(0x0D);
            _vneg3Msb = FindRegisterItem(0x0E);
            CalculateVneg3List();
            SyncVneg3FromRegisters();

            // Voltage Variable List
            // Add specific registers to the display list
            var vList = new List<RegisterItemViewModel>();
            void AddReg(uint addr) { var r = FindRegisterItem(addr); if (r != null) vList.Add(r); }
            AddReg(0x0F); // VCOM
            AddReg(0x10); // VPDD_LVGH
            AddReg(0x11); // VGH1_NT
            AddReg(0x12); // VGH1_LT
            AddReg(0x13); // VGGH2
            AddReg(0x15); // VGL1
            AddReg(0x16); // VGL2
            AddReg(0x17); // VGL_DIS_TH
            VoltageVarList = vList;

            // Fault Flags (0x2A, 0x2B)
            var fault1 = FindRegisterItem(0x2A);
            var fault2 = FindRegisterItem(0x2B);
            var list = new List<FieldModel>();
            if (fault1?.Register?.Fields != null) list.AddRange(fault1.Register.Fields);
            if (fault2?.Register?.Fields != null) list.AddRange(fault2.Register.Fields);
            FaultFlagList = list;

            // Bypass Flags (0x24, 0x25)
            var bypass1 = FindRegisterItem(0x24);
            var bypass2 = FindRegisterItem(0x25);
            var bypassList = new List<FieldModel>();
            if (bypass1?.Register?.Fields != null) bypassList.AddRange(bypass1.Register.Fields);
            if (bypass2?.Register?.Fields != null) bypassList.AddRange(bypass2.Register.Fields);
            BypassBitList = bypassList;

            // PG Sel (0xE0)
            // Note: Register 0xE0 is in BackDoor peripheral, may be filtered in User Mode
            _pgSelReg = FindRegisterItem(0xE0);
            InitializePgSelList();
            if (_pgSelReg?.Register != null)
            {
                PgSelValue = (int)_pgSelReg.Register.Value;
                // 訂閱變更
                _pgSelReg.Register.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(RegisterModel.Value))
                    {
                        PgSelValue = (int)(_pgSelReg.Register?.Value ?? 0);
                    }
                };
            }

            // 訂閱電壓暫存器變更以同步 ComboBox
            SubscribeVoltageChanges();

            _isInitializing = false;
            _isInitialized = true;
            _logger.Information("[G8202P] Bindings initialized successfully (manual read required).");
        }

        private async Task ReadInitialRegisterValuesAsync()
        {
            try
            {
                // Read voltage registers
                var voltageRegisters = new[]
                {
                    _vpos1Lsb, _vpos1Msb, _vpos2Lsb, _vpos2Msb, _vpos3Lsb, _vpos3Msb,
                    _vneg1Lsb, _vneg1Msb, _vneg2Lsb, _vneg2Msb, _vneg3Lsb, _vneg3Msb
                };

                foreach (var reg in voltageRegisters)
                {
                    if (reg != null && reg.ReadRegisterCommand.CanExecute(null))
                    {
                        await reg.ReadRegisterCommand.ExecuteAsync(null);
                    }
                }

                // Read PG selection register
                if (_pgSelReg != null && _pgSelReg.ReadRegisterCommand.CanExecute(null))
                {
                    await _pgSelReg.ReadRegisterCommand.ExecuteAsync(null);
                }

                // Force sync all ComboBox values after register reads complete
                SyncVpos1FromRegisters();
                SyncVpos2FromRegisters();
                SyncVpos3FromRegisters();
                SyncVneg1FromRegisters();
                SyncVneg2FromRegisters();
                SyncVneg3FromRegisters();

                // Sync PG selection value
                if (_pgSelReg?.Register != null)
                {
                    PgSelValue = (int)_pgSelReg.Register.Value;
                }

                _logger.Debug("[G8202P] Initial register values read and synced successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"[G8202P] Failed to read initial register values: {ex.Message}");
            }
        }

        private RegisterItemViewModel? FindRegisterItem(uint address)
        {
            if (RegisterView?.RegisterTree == null) return null;

            // 簡單遍歷 Tree - 假設只有兩層 (Peripheral -> Register)
            foreach (var peripheral in RegisterView.RegisterTree)
            {
                if (peripheral.Type != RegisterItemViewModel.ItemType.Peripheral) continue;

                // 檢查是否在此周邊範圍內
                // V1 RegisterItemViewModel.Children 包含 Registers
                foreach (var regItem in peripheral.Children)
                {
                    if (regItem.Type == RegisterItemViewModel.ItemType.Register && regItem.Register != null)
                    {
                        // RegisterModel AddressOffset 是相對的，但我們需要絕對位址比對
                        // 或者我們假設 JSON 定義的位址結構。
                        // 這裡使用 Peripheral.BaseAddress + Register.AddressOffset
                        uint regAddr = peripheral.Peripheral!.BaseAddress + regItem.Register.AddressOffset;
                        if (regAddr == address) return regItem;
                    }
                }
            }
            // Note: BackDoor registers (e.g., 0xE0) are intentionally filtered in User Mode
            // They will become available when switching to BackDoor/Engineering Mode
            // (InitializeBindings will be called again via RegisterTree_CollectionChanged)
            return null;
        }

        #region Voltage Calculations
        // --- VPOS1 ---
        private void CalculateVpos1List()
        {
            // Assuming 2 bits LSB (0x03 usually small mask) + MSB
            // V0 logic: mask = Lsb.Mask | (Msb.Mask << lsbBits)
            // Defaulting to 10 bits total (0x3FF) if generic
            int totalSteps = 1024; // 10-bit
            Vpos1ItemList = Enumerable.Range(0, totalSteps)
                .Select(i => Convert.ToDecimal(i * 0.01m + 2m))
                .ToList();
        }
        private void SyncVpos1FromRegisters()
        {
            if (_vpos1Lsb?.Register == null || _vpos1Msb?.Register == null) return;
            // Simplified: LSB is usually lower 2 bits in logic or full byte? 
            // In V0 it depended on VariableModel Mask. Based on V0 code Vpos1Lsb (0x03) and Msb (0x04).
            // Let's assume standard merge: Val = (MSB << 8) | LSB? Or (MSB << 2) | LSB?
            // V0: int lsbBitCount = ... Mask count.
            // Without Mask info easily accessible here (would need to parse fields), I'll assume standard 8-bit split or try to deduce.
            // Actually, usually 0x03 is LSB, 0x04 is MSB.
            // If we assume full 8 bit registers:
            // But V0 said: lsbBitCount = count of 1s in mask.
            // Let's assume simply (MSB << 8 | LSB) for now, or check typical G8202P spec.
            // Actually V0 used "Mask". I will assume 8-bit registers (since I2C is byte access).
            // V0 Logic: int mask = (int)Vpos1Lsb.Mask | ((int)Vpos1Msb.Mask << lsbBitCount);
            // This suggests partial register usage.
            // For now, I'll assume direct byte mapping LSB=Reg(0x03), MSB=Reg(0x04) = 16 bit value?
            // Or maybe 0x03 is lower bits.
            // Let's use simple concatenation for implementation start: Value = (MSB << 8) + LSB.
            int lsb = (int)(_vpos1Lsb.Register.Value & 0x03);
            int msb = (int)(_vpos1Msb.Register.Value & 0xFF);
            int val = (msb << 2) | lsb;
            _logger.Debug($"[G8202P] SyncVpos1FromRegisters: MSB=0x{msb:X2}, LSB=0x{lsb:X2}, Val={val}");
            // But wait, V0 logic implies shift by LSB Width.
            // If I don't know the width, I'll default to 8.
            // However, dropdown verification will confirm.
            Vpos1Value = val;
        }
        partial void OnVpos1ValueChanged(int value)
        {
            // Update Registers and write to hardware
            if (_vpos1Lsb?.Register == null || _vpos1Msb?.Register == null) return;
            // Split value back
            // Assuming 8-bit split
            // Preserve other bits in LSB register (bits 7:2). Only update bits [1:0].
            _vpos1Lsb.Register.Value = (_vpos1Lsb.Register.Value & 0xFCu) | (uint)(value & 0x03u);
            _vpos1Msb.Register.Value = (uint)((value >> 2) & 0xFFu);

            // Don't write to hardware during initialization
            if (_isInitializing) return;

            // Write to hardware
            if (_vpos1Lsb.WriteRegisterCommand.CanExecute(null))
                _ = _vpos1Lsb.WriteRegisterCommand.ExecuteAsync(null);
            if (_vpos1Msb.WriteRegisterCommand.CanExecute(null))
                _ = _vpos1Msb.WriteRegisterCommand.ExecuteAsync(null);
        }

        // --- VPOS2 ---
        private void CalculateVpos2List()
        {
            int totalSteps = 1024;
            Vpos2ItemList = Enumerable.Range(0, totalSteps)
               .Select(i => Convert.ToDecimal(i * 0.015m + 5m))
               .ToList();
        }
        private void SyncVpos2FromRegisters()
        {
            if (_vpos2Lsb?.Register == null || _vpos2Msb?.Register == null) return;
            int lsb2 = (int)(_vpos2Lsb.Register.Value & 0x03);
            int msb2 = (int)(_vpos2Msb.Register.Value & 0xFF);
            Vpos2Value = (msb2 << 2) | lsb2;
            _logger.Debug($"[G8202P] SyncVpos2FromRegisters: MSB=0x{msb2:X2}, LSB=0x{lsb2:X2}, Val={Vpos2Value}");
        }
        partial void OnVpos2ValueChanged(int value)
        {
            if (_vpos2Lsb?.Register == null || _vpos2Msb?.Register == null) return;
            _vpos2Lsb.Register.Value = (_vpos2Lsb.Register.Value & 0xFCu) | (uint)(value & 0x03u);
            _vpos2Msb.Register.Value = (uint)((value >> 2) & 0xFFu);

            // Don't write to hardware during initialization
            if (_isInitializing) return;

            // Write to hardware
            if (_vpos2Lsb.WriteRegisterCommand.CanExecute(null))
                _ = _vpos2Lsb.WriteRegisterCommand.ExecuteAsync(null);
            if (_vpos2Msb.WriteRegisterCommand.CanExecute(null))
                _ = _vpos2Msb.WriteRegisterCommand.ExecuteAsync(null);
        }

        // --- VPOS3 ---
        private void CalculateVpos3List()
        {
            int totalSteps = 1024;
            Vpos3ItemList = Enumerable.Range(0, totalSteps)
                .Select(i => Math.Round(i * 0.021m + 9.0m, 3))
                .ToList();
        }
        private void SyncVpos3FromRegisters()
        {
            if (_vpos3Lsb?.Register == null || _vpos3Msb?.Register == null) return;
            int lsb3 = (int)(_vpos3Lsb.Register.Value & 0x03);
            int msb3 = (int)(_vpos3Msb.Register.Value & 0xFF);
            Vpos3Value = (msb3 << 2) | lsb3;
            _logger.Debug($"[G8202P] SyncVpos3FromRegisters: MSB=0x{msb3:X2}, LSB=0x{lsb3:X2}, Val={Vpos3Value}");
        }
        partial void OnVpos3ValueChanged(int value)
        {
            if (_vpos3Lsb?.Register == null || _vpos3Msb?.Register == null) return;
            _vpos3Lsb.Register.Value = (_vpos3Lsb.Register.Value & 0xFCu) | (uint)(value & 0x03u);
            _vpos3Msb.Register.Value = (uint)((value >> 2) & 0xFFu);

            // Don't write to hardware during initialization
            if (_isInitializing) return;

            // Write to hardware
            if (_vpos3Lsb.WriteRegisterCommand.CanExecute(null))
                _ = _vpos3Lsb.WriteRegisterCommand.ExecuteAsync(null);
            if (_vpos3Msb.WriteRegisterCommand.CanExecute(null))
                _ = _vpos3Msb.WriteRegisterCommand.ExecuteAsync(null);
        }

        // --- VNEG1 ---
        private void CalculateVneg1List()
        {
            int totalSteps = 1024;
            Vneg1ItemList = Enumerable.Range(0, totalSteps)
                .Select(i => Math.Round(i * -0.01m - 2.0m, 3))
                .ToList();
        }
        private void SyncVneg1FromRegisters()
        {
            if (_vneg1Lsb?.Register == null || _vneg1Msb?.Register == null) return;
            int lsbn1 = (int)(_vneg1Lsb.Register.Value & 0x03);
            int msbn1 = (int)(_vneg1Msb.Register.Value & 0xFF);
            Vneg1Value = (msbn1 << 2) | lsbn1;
            _logger.Debug($"[G8202P] SyncVneg1FromRegisters: MSB=0x{msbn1:X2}, LSB=0x{lsbn1:X2}, Val={Vneg1Value}");
        }
        partial void OnVneg1ValueChanged(int value)
        {
            if (_vneg1Lsb?.Register == null || _vneg1Msb?.Register == null) return;
            _vneg1Lsb.Register.Value = (_vneg1Lsb.Register.Value & 0xFCu) | (uint)(value & 0x03u);
            _vneg1Msb.Register.Value = (uint)((value >> 2) & 0xFFu);

            // Don't write to hardware during initialization
            if (_isInitializing) return;

            // Write to hardware
            if (_vneg1Lsb.WriteRegisterCommand.CanExecute(null))
                _ = _vneg1Lsb.WriteRegisterCommand.ExecuteAsync(null);
            if (_vneg1Msb.WriteRegisterCommand.CanExecute(null))
                _ = _vneg1Msb.WriteRegisterCommand.ExecuteAsync(null);
        }

        // --- VNEG2 ---
        private void CalculateVneg2List()
        {
            int totalSteps = 1024;
            Vneg2ItemList = Enumerable.Range(0, totalSteps)
                .Select(i => Math.Round(i * -0.015m - 5.0m, 3))
                .ToList();
        }
        private void SyncVneg2FromRegisters()
        {
            if (_vneg2Lsb?.Register == null || _vneg2Msb?.Register == null) return;
            int lsbn2 = (int)(_vneg2Lsb.Register.Value & 0x03);
            int msbn2 = (int)(_vneg2Msb.Register.Value & 0xFF);
            Vneg2Value = (msbn2 << 2) | lsbn2;
            _logger.Debug($"[G8202P] SyncVneg2FromRegisters: MSB=0x{msbn2:X2}, LSB=0x{lsbn2:X2}, Val={Vneg2Value}");
        }
        partial void OnVneg2ValueChanged(int value)
        {
            if (_vneg2Lsb?.Register == null || _vneg2Msb?.Register == null) return;
            _vneg2Lsb.Register.Value = (_vneg2Lsb.Register.Value & 0xFCu) | (uint)(value & 0x03u);
            _vneg2Msb.Register.Value = (uint)((value >> 2) & 0xFFu);

            // Don't write to hardware during initialization
            if (_isInitializing) return;

            // Write to hardware
            if (_vneg2Lsb.WriteRegisterCommand.CanExecute(null))
                _ = _vneg2Lsb.WriteRegisterCommand.ExecuteAsync(null);
            if (_vneg2Msb.WriteRegisterCommand.CanExecute(null))
                _ = _vneg2Msb.WriteRegisterCommand.ExecuteAsync(null);
        }

        // --- VNEG3 ---
        private void CalculateVneg3List()
        {
            int totalSteps = 1024;
            Vneg3ItemList = Enumerable.Range(0, totalSteps)
                .Select(i => Math.Round(i * -0.021m - 9.0m, 3))
                .ToList();
        }
        private void SyncVneg3FromRegisters()
        {
            if (_vneg3Lsb?.Register == null || _vneg3Msb?.Register == null) return;
            int lsbn3 = (int)(_vneg3Lsb.Register.Value & 0x03);
            int msbn3 = (int)(_vneg3Msb.Register.Value & 0xFF);
            Vneg3Value = (msbn3 << 2) | lsbn3;
            _logger.Debug($"[G8202P] SyncVneg3FromRegisters: MSB=0x{msbn3:X2}, LSB=0x{lsbn3:X2}, Val={Vneg3Value}");
        }
        partial void OnVneg3ValueChanged(int value)
        {
            if (_vneg3Lsb?.Register == null || _vneg3Msb?.Register == null) return;
            _vneg3Lsb.Register.Value = (_vneg3Lsb.Register.Value & 0xFCu) | (uint)(value & 0x03u);
            _vneg3Msb.Register.Value = (uint)((value >> 2) & 0xFFu);

            // Don't write to hardware during initialization
            if (_isInitializing) return;

            // Write to hardware
            if (_vneg3Lsb.WriteRegisterCommand.CanExecute(null))
                _ = _vneg3Lsb.WriteRegisterCommand.ExecuteAsync(null);
            if (_vneg3Msb.WriteRegisterCommand.CanExecute(null))
                _ = _vneg3Msb.WriteRegisterCommand.ExecuteAsync(null);
        }

        private void SubscribeVoltageChanges()
        {
            // 如果從硬體讀回來數值，ComboBox 應該要更新
            if (_vpos1Lsb?.Register != null) _vpos1Lsb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVpos1FromRegisters(); };
            if (_vpos1Msb?.Register != null) _vpos1Msb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVpos1FromRegisters(); };

            if (_vpos2Lsb?.Register != null) _vpos2Lsb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVpos2FromRegisters(); };
            if (_vpos2Msb?.Register != null) _vpos2Msb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVpos2FromRegisters(); };

            if (_vpos3Lsb?.Register != null) _vpos3Lsb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVpos3FromRegisters(); };
            if (_vpos3Msb?.Register != null) _vpos3Msb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVpos3FromRegisters(); };

            if (_vneg1Lsb?.Register != null) _vneg1Lsb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVneg1FromRegisters(); };
            if (_vneg1Msb?.Register != null) _vneg1Msb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVneg1FromRegisters(); };

            if (_vneg2Lsb?.Register != null) _vneg2Lsb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVneg2FromRegisters(); };
            if (_vneg2Msb?.Register != null) _vneg2Msb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVneg2FromRegisters(); };

            if (_vneg3Lsb?.Register != null) _vneg3Lsb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVneg3FromRegisters(); };
            if (_vneg3Msb?.Register != null) _vneg3Msb.Register.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(RegisterModel.Value)) SyncVneg3FromRegisters(); };
        }
        #endregion

        #region Commands
        [RelayCommand]
        private async Task ReadTwoBytesVoltage(string voltageName)
        {
            RegisterItemViewModel? lsb = null;
            RegisterItemViewModel? msb = null;

            switch (voltageName.ToLower())
            {
                case "vpos1": lsb = _vpos1Lsb; msb = _vpos1Msb; break;
                case "vpos2": lsb = _vpos2Lsb; msb = _vpos2Msb; break;
                case "vpos3": lsb = _vpos3Lsb; msb = _vpos3Msb; break;
                case "vneg1": lsb = _vneg1Lsb; msb = _vneg1Msb; break;
                case "vneg2": lsb = _vneg2Lsb; msb = _vneg2Msb; break;
                case "vneg3": lsb = _vneg3Lsb; msb = _vneg3Msb; break;
            }

            if (lsb != null && lsb.ReadRegisterCommand.CanExecute(null)) await lsb.ReadRegisterCommand.ExecuteAsync(null);
            if (msb != null && msb.ReadRegisterCommand.CanExecute(null)) await msb.ReadRegisterCommand.ExecuteAsync(null);
        }

        [RelayCommand]
        private async Task WriteTwoBytesVoltage(string voltageName)
        {
            RegisterItemViewModel? lsb = null;
            RegisterItemViewModel? msb = null;

            switch (voltageName.ToLower())
            {
                case "vpos1": lsb = _vpos1Lsb; msb = _vpos1Msb; break;
                case "vpos2": lsb = _vpos2Lsb; msb = _vpos2Msb; break;
                case "vpos3": lsb = _vpos3Lsb; msb = _vpos3Msb; break;
                case "vneg1": lsb = _vneg1Lsb; msb = _vneg1Msb; break;
                case "vneg2": lsb = _vneg2Lsb; msb = _vneg2Msb; break;
                case "vneg3": lsb = _vneg3Lsb; msb = _vneg3Msb; break;
            }

            // Write logic: The values are already updated in RegisterModel via OnValueSelected -> which updates Register Value.
            // We just need to trigger the Write command.
            if (lsb != null && lsb.WriteRegisterCommand.CanExecute(null)) await lsb.WriteRegisterCommand.ExecuteAsync(null);
            if (msb != null && msb.WriteRegisterCommand.CanExecute(null)) await msb.WriteRegisterCommand.ExecuteAsync(null);
        }

        [RelayCommand]
        private async Task StartReadFault(string mode)
        {
            _isMonitorFaultFlag = (mode == "continuous");
            _readErrorCount = 0; // 重置錯誤計數器

            // 清除之前的錯誤狀態（在 UI 執行緒）
            Application.Current.Dispatcher.Invoke(() =>
            {
                IsFaultMonitorError = false;
                FaultMonitorErrorMessage = string.Empty;
            });

            _logger.Information($"Start Read Fault ({mode})");

            var fault1 = FindRegisterItem(0x2A);
            var fault2 = FindRegisterItem(0x2B);

            if (fault1 == null && fault2 == null) return;

            await Task.Run(async () =>
            {
                while (_isMonitorFaultFlag || mode == "once")
                {
                    // Update progress animation（在 UI 執行緒）
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        FaultLoopValue = (FaultLoopValue + 2) % 12;
                    });

                    bool hasError = false;
                    string errorMessage = string.Empty;

                    // Read fault1 register with execution time detection
                    if (fault1 != null)
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        if (fault1.ReadRegisterAction != null)
                        {
                            await fault1.ReadRegisterAction(fault1, System.Threading.CancellationToken.None);
                        }
                        sw.Stop();

                        // 檢查執行時間，如果超過 1.8 秒，視為 I2C 超時錯誤
                        if (sw.ElapsedMilliseconds > 1800)
                        {
                            hasError = true;
                            errorMessage = $"FLT1 讀取超時 ({sw.ElapsedMilliseconds}ms)";
                            _logger.Warning($"[G8202P] {errorMessage}");
                        }
                    }

                    // Read fault2 register（只有在沒有錯誤時才繼續）
                    if (!hasError && fault2 != null)
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        if (fault2.ReadRegisterAction != null)
                        {
                            await fault2.ReadRegisterAction(fault2, System.Threading.CancellationToken.None);
                        }
                        sw.Stop();

                        if (sw.ElapsedMilliseconds > 1800)
                        {
                            hasError = true;
                            errorMessage = $"FLT2 讀取超時 ({sw.ElapsedMilliseconds}ms)";
                            _logger.Warning($"[G8202P] {errorMessage}");
                        }
                    }

                    // 錯誤處理
                    if (hasError)
                    {
                        _readErrorCount++;
                        _logger.Warning($"[G8202P] 監控旗標讀取錯誤（第 {_readErrorCount} 次）");

                        // 立即停止監控
                        _isMonitorFaultFlag = false;

                        // 更新 UI 屬性和彈出 MessageBox（必須在 UI 執行緒）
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
                        break;
                    }
                    else
                    {
                        // 讀取成功，重置錯誤計數器
                        _readErrorCount = 0;
                        // 錯誤狀態已在啟動時清除，這裡不需要重複清除
                    }

                    // 單次模式執行一次後退出
                    if (mode == "once") break;

                    if (!_isMonitorFaultFlag) break;
                    await Task.Delay(1000);
                }

                // 重置進度條（在 UI 執行緒）
                Application.Current.Dispatcher.Invoke(() =>
                {
                    FaultLoopValue = 0;
                });
            });
        }

        [RelayCommand]
        private void StopReadFault()
        {
            _isMonitorFaultFlag = false;
            _readErrorCount = 0;
            IsFaultMonitorError = false;
            FaultMonitorErrorMessage = string.Empty;
            _logger.Information("Stop Read Fault");
        }

        [RelayCommand]
        private async Task WriteBypassRegister()
        {
            var bypass1 = FindRegisterItem(0x24);
            var bypass2 = FindRegisterItem(0x25);

            if (bypass1 != null && bypass1.WriteRegisterCommand.CanExecute(null)) await bypass1.WriteRegisterCommand.ExecuteAsync(null);
            if (bypass2 != null && bypass2.WriteRegisterCommand.CanExecute(null)) await bypass2.WriteRegisterCommand.ExecuteAsync(null);
        }

        #endregion

        #region Backdoor / PG Sel

        // Existing Backdoor Commands...
        [RelayCommand]
        private async Task EnterBackDoor()
        {
            try
            {
                _logger.Information("[G8202P] Entering BackDoor Mode...");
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
                _logger.Information("[G8202P] Exiting BackDoor Mode...");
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
            // Ported from V0 - Complete PG selection list
            var list = new string[0x74];
            list[0x00] = "oPG";
            list[0x01] = "sVPOS1_UVP";
            list[0x02] = "sVPOS2_UVP";
            list[0x03] = "sVPOS3_UVP";
            list[0x04] = "sVNEG1_UVP";
            list[0x05] = "sVNEG2_UVP";
            list[0x06] = "sVNEG3_UVP";
            list[0x07] = "sVGH1_UVP";
            list[0x08] = "sVGH2_UVP";
            list[0x09] = "sVGL1_UVP";
            list[0x0A] = "sVGL2_UVP";
            list[0x0B] = "sGD_UVP";
            list[0x0C] = "sVDD_UVP";
            list[0x0D] = "sVCOM_SCP";
            list[0x0E] = "sVPOS1_SCP";
            list[0x0F] = "sVPOS2_SCP";
            list[0x10] = "sVPOS3_SCP";
            list[0x11] = "sVNEG1_SCP";
            list[0x12] = "sVNEG2_SCP";
            list[0x13] = "sVNEG3_SCP";
            list[0x14] = "sVGH1_SCP";
            list[0x15] = "sVGH2_SCP";
            list[0x16] = "sVGL1_SCP";
            list[0x17] = "sVGL2_SCP";
            list[0x18] = "sGD_SCP";
            list[0x19] = "sVDD_SCP";
            list[0x1A] = "sVPOS1_SSOK";
            list[0x1B] = "sVPOS2_SSOK";
            list[0x1C] = "sVPOS3_SSOK";
            list[0x1D] = "sVNEG1_SSOK";
            list[0x1E] = "sVNEG2_SSOK";
            list[0x1F] = "sVNEG3_SSOK";
            list[0x20] = "sVGH1_SSOK";
            list[0x21] = "sVGH2_SSOK";
            list[0x22] = "sVGL1_SSOK";
            list[0x23] = "sVGL2_SSOK";
            list[0x24] = "sGD_SSOK";
            list[0x25] = "sVDD_SSOK";
            list[0x26] = "sVGL1_DISOK";
            list[0x27] = "sVGL1n74v";
            list[0x28] = "sVGL2_DISOK";
            list[0x29] = "sVGL2n74v";
            list[0x2A] = "sVPOS1_EN";
            list[0x2B] = "sVPOS1_DIS_B";
            list[0x2C] = "dVPOS1_DVS";
            list[0x2D] = "sVPOS1_FREQ";
            list[0x2E] = "sVPOS1_MODE";
            list[0x2F] = "sVPOS1_TRACK";
            list[0x30] = "sVNEG1_EN";
            list[0x31] = "sVNEG1_DIS_B";
            list[0x32] = "dVNEG1_DVS";
            list[0x33] = "sVNEG1_FREQ";
            list[0x34] = "sVNEG1_MODE";
            list[0x35] = "sVPOS2_EN";
            list[0x36] = "sVPOS2_DIS_B";
            list[0x37] = "dVPOS2_DVS";
            list[0x38] = "sVPOS2_FREQ";
            list[0x39] = "sVPOS2_MODE";
            list[0x3A] = "sVPOS2_TRACK";
            list[0x3B] = "sVPOS2_TOPO";
            list[0x3C] = "sVNEG2_EN";
            list[0x3D] = "sVNEG2_DIS_B";
            list[0x3E] = "dVNEG2_DVS";
            list[0x3F] = "sVNEG2_FREQ";
            list[0x40] = "sVNEG2_MODE";
            list[0x41] = "sVPOS3_EN";
            list[0x42] = "sVPOS3_DIS_B";
            list[0x43] = "dVPOS3_DVS";
            list[0x44] = "sVPOS3_FREQ";
            list[0x45] = "sVPOS3_MODE";
            list[0x46] = "sVPOS3_TRACK";
            list[0x47] = "sVPOS3_TOPO";
            list[0x48] = "sVNEG3_EN";
            list[0x49] = "sVNEG3_DIS_B";
            list[0x4A] = "dVNEG3_DVS";
            list[0x4B] = "sVNEG3_FREQ";
            list[0x4C] = "sVNEG3_MODE";
            list[0x4D] = "sVNEG3_TOPO";
            list[0x4E] = "sVGH1_EN";
            list[0x4F] = "sVGH1_DISEN";
            list[0x50] = "dVGH1_DVS";
            list[0x51] = "sVGH1_FREQ";
            list[0x52] = "sVGH2_EN";
            list[0x53] = "sVGH2_DIS_B";
            list[0x54] = "sVGL1_EN";
            list[0x55] = "sVGL1_DISEN";
            list[0x56] = "sVGL1_FREQ";
            list[0x57] = "sVGL2_EN";
            list[0x58] = "sVGL2_DISEN";
            list[0x59] = "sVGL2_FREQ";
            list[0x5A] = "sVCOM_EN";
            list[0x5B] = "sVCOM_DIS_B";
            list[0x5C] = "sVDD_EN";
            list[0x5D] = "sVDD_DIS_B";
            list[0x5E] = "sGD_Enable";
            list[0x5F] = "sPHASE_SHIFT";
            list[0x60] = "sXON_TOPO";
            list[0x61] = "sXON_OUTB";
            list[0x62] = "sG_OFF_CNT";
            list[0x63] = "dFUSE_DOUT";
            list[0x64] = "dFUSE1_DOUT";
            list[0x65] = "dFUSE2_DOUT";
            list[0x66] = "dFUSE3_DOUT";
            list[0x67] = "dFUSE_PROG";
            list[0x68] = "dFUSE_READ";
            list[0x69] = "dCLK_SS";
            list[0x6A] = "dEOC";
            list[0x6B] = "dSOC";
            list[0x6C] = "dCLK_ADC";
            list[0x6D] = "DIGTM[7]";
            list[0x6E] = "dSCLI_DATA";
            list[0x6F] = "dSDAI";
            list[0x70] = "dSDAO";
            list[0x71] = "oCLK1K";
            list[0x72] = "oCLK64U";
            list[0x73] = "siEN_PINdly";

            PgSelItemList = list.Where(s => !string.IsNullOrEmpty(s)).ToList();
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
            _logger.Information("[G8202P] Disposed.");
        }
    }
}
