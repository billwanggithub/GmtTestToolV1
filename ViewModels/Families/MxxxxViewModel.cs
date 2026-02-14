using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using GmtTestTool.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;

namespace GmtTestTool.ViewModels.Families
{
    /// <summary>
    /// MXXXX Family ViewModel (MXXXX.json)
    /// Manages chip switching, snapshots, and toolbar logic for the MXXXX family.
    /// </summary>
    public partial class MxxxxViewModel : ChipFamilyViewModelBase
    {
        // MXXXX-specific DI fields
        private readonly IMxxxxOperationService _mxxxOpService;
        private readonly GpioTestViewModel _gpioTestViewModel;
        private readonly ICaptureService _captureService;
        private readonly IPlotService _plotService;
        private long _offlineRpmAccumulatedTicks;
        private StreamWriter? _offlineRpmLogWriter;
        private string? _offlineRpmLogFilePath;

        // Override base property
        public override string FamilyName => "MXXXX";

        [ObservableProperty]
        private MxxxxOperationMode _mxxxxOpMode;

        [ObservableProperty]
        private bool _isMxxxxOpSwitching;

        public string MxxxxOpStatusColor => MxxxxOpMode switch
        {
            MxxxxOperationMode.Programming => "#FFD700", // Gold
            MxxxxOperationMode.Online => "#00FF00",      // Green
            _ => "#808080"                               // Gray
        };

        /// <summary>
        /// Bank status group is only visible in Offline mode (hidden in Programming/Online)
        /// </summary>
        public bool ShowBankStatus => MxxxxOpMode == MxxxxOperationMode.Offline;

        /// <summary>
        /// CRC display is hidden in Online mode
        /// </summary>
        public bool ShowCrcDisplay => MxxxxOpMode != MxxxxOperationMode.Online;

        // NOTE: CurrentChip, AvailableChips, SelectedChip 已在基類中定義

        [ObservableProperty]
        private PgmPattern _pgmPattern = PgmPattern.Legacy;

        [ObservableProperty]
        private bool _pgmCascadable = false;

        public PgmPattern[] AvailablePatterns => new[] { PgmPattern.Legacy, PgmPattern.Modern, PgmPattern.Cascade };

        private bool _isSyncingPgmOptions = false;

        partial void OnPgmPatternChanged(PgmPattern value)
        {
            if (_isSyncingPgmOptions || SelectedChip == null) return;
            if (SelectedChip.PgmOptions == null) SelectedChip.PgmOptions = new PgmOptions();
            SelectedChip.PgmOptions.Pattern = value;
            _logger.Debug($"PGM Pattern manually changed to: {value} for {SelectedChip.Name}");
        }

        partial void OnPgmCascadableChanged(bool value)
        {
            if (_isSyncingPgmOptions || SelectedChip == null) return;
            if (SelectedChip.PgmOptions == null) SelectedChip.PgmOptions = new PgmOptions();
            SelectedChip.PgmOptions.Cascadable = value;
            _logger.Debug($"PGM Cascadable manually changed to: {value} for {SelectedChip.Name}");

            // 如果取消勾選 Cascadable，且當前 Pattern 是 cascade，則自動切換回 modern
            if (!value && PgmPattern == PgmPattern.Cascade)
            {
                PgmPattern = PgmPattern.Modern;
            }
        }

        // NOTE: NavigationItems, IsBackDoorOrEngineeringMode 已在基類中定義
        public bool IsEngineeringMode => _operationModeService.CurrentMode == OperationMode.EngineeringMode;
        public bool IsUserMode => _operationModeService.CurrentMode == OperationMode.UserMode;

        /// <summary>
        /// Chip base name for User Mode display (e.g. "M8322" from "M8322BC")
        /// </summary>
        public string UserModeChipDisplayName =>
            SelectedChip?.Tag is string tag && tag.Length >= 5 ? tag[..5] : SelectedChip?.Name ?? "";

        [ObservableProperty]
        private double _currentRpm;

        [ObservableProperty]
        private int _movingAverageSize = 16;

        private readonly Queue<double> _rpmBuffer = new();

        partial void OnMovingAverageSizeChanged(int value)
        {
            if (value < 1) MovingAverageSize = 1;
            while (_rpmBuffer.Count > value)
                _rpmBuffer.Dequeue();
        }

        [ObservableProperty]
        private bool _isOfflineModeRpmEnabled;

        [ObservableProperty]
        private int _offlineModeSelectedPoles = 4;

        [ObservableProperty]
        private int _selectedEdgeIndex;  // Index into EdgeOptions list

        /// <summary>
        /// Edge dropdown items: Rising (0) / Falling (-1). Shared format with CaptureTestViewModel.
        /// </summary>
        public List<EdgeOption> EdgeOptions { get; } =
        [
            new("Rising", 0),
            new("Falling", -1),
        ];

        public int[] AvailablePoles { get; } = new[] { 1, 2, 4, 6, 8, 10, 12, 180, 360, 720, 1440 };

        [ObservableProperty]
        private bool _isVerifyingChip;

        [ObservableProperty]
        private string _burnStartAddress = "00";

        [ObservableProperty]
        private int _burnByteCount = 1;

        [ObservableProperty]
        private bool _isBurning;

        [ObservableProperty]
        private string? _detectedChipName;

        [ObservableProperty]
        private EfuseBurnStatus? _efuseBurnStatus;

        /// <summary>
        /// Bank 0 status: "Unknown", "Burned", or "Empty"
        /// </summary>
        [ObservableProperty]
        private string _bank0Status = "Unknown";

        /// <summary>
        /// Bank 1 status: "Unknown", "Burned", or "Empty"
        /// </summary>
        [ObservableProperty]
        private string _bank1Status = "Unknown";

        partial void OnEfuseBurnStatusChanged(EfuseBurnStatus? value)
        {
            if (value == null)
            {
                Bank0Status = "Unknown";
                Bank1Status = "Unknown";
            }
            else
            {
                Bank0Status = value.Bank0Burned ? "Burned" : "Empty";
                Bank1Status = value.Bank1Burned ? "Burned" : "Empty";
            }
        }

        public MxxxxViewModel(
            IServiceProvider serviceProvider,
            ChipDefinitionLoader chipDefinitionLoader,
            RegisterViewViewModel registerViewViewModel,
            IOperationModeService operationModeService,
            IMxxxxOperationService mxxxxOpService,
            IChipStateService chipStateService,
            GpioTestViewModel gpioTestViewModel,
            ICaptureService captureService,
            IPlotService plotService,
            ILogger logger)
            : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, operationModeService, chipStateService, logger)
        {
            _mxxxOpService = mxxxxOpService;
            _gpioTestViewModel = gpioTestViewModel;
            _captureService = captureService;
            _plotService = plotService;

            // 訂閱繪圖視窗關閉事件，停止離線 RPM 擷取
            _plotService.PlotWindowClosed += OnPlotWindowClosed;

            // 訂閱操作模式變更以通知 IsUserMode
            _operationModeService.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(IOperationModeService.CurrentMode))
                    OnPropertyChanged(nameof(IsUserMode));
            };

            // 訂閱 MXXXX 模式變更事件
            _mxxxOpService.ModeChanged += (s, mode) =>
            {
                MxxxxOpMode = mode;
                OnPropertyChanged(nameof(MxxxxOpStatusColor));
                OnPropertyChanged(nameof(ShowBankStatus));
                OnPropertyChanged(nameof(ShowCrcDisplay));
                UpdateModeCommands();

                // 離開 Offline 模式時停止 capture
                if (mode != MxxxxOperationMode.Offline && IsOfflineModeRpmEnabled)
                    IsOfflineModeRpmEnabled = false;

                // Reset RPM when not in an active RPM source mode
                if (mode != MxxxxOperationMode.Online && !IsOfflineModeRpmEnabled)
                    CurrentRpm = 0;
            };

            // 訂閱 RPM 更新事件（供導覽面板即時顯示）
            _mxxxOpService.RpmUpdated += (s, rpm) =>
            {
                CurrentRpm = rpm;
            };

            // 設定 GUI 暫存器值回調（PGM 進入時寫入晶片）
            _mxxxOpService.GetGuiRegisterValuesCallback = () =>
                _registerViewViewModel.GetNonBackdoorRegisterValues();

            // 訂閱暫存器資料更新事件（A3 輪詢後更新 GUI）
            _mxxxOpService.RegisterDataUpdated += (s, e) =>
            {
                Application.Current?.Dispatcher?.BeginInvoke(() =>
                    _registerViewViewModel.UpdateRegistersFromPolledData(e.Data, e.BaseAddress));
            };

            // NOTE: 不再呼叫 InitializeFamily()，改由 MainViewModel 呼叫 InitializeAsync()
        }

        // NOTE: OnGlobalChipChanged, OnOperationModeChanged, ShowSelectionDialog, InitializeFamily 已移至基類

        #region Override Base Class Hooks

        /// <summary>
        /// Override: 晶片變更時執行 MXXXX 特定邏輯
        /// </summary>
        protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
        {
            try
            {
                _logger.Information($"[MXXXX] Switching to chip: {chipData.Name}");

                // Dispose old chip
                if (CurrentChip is IDisposable disposable)
                {
                    disposable.Dispose();
                }

                // Resolve MXXXX-specific ViewModel
                CurrentChip = ResolveSpecificViewModel(chipData.Name);

                if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
                {
                    baseVm.RegisterView = _registerViewViewModel;
                }

                // Select chip in RegisterView (使用 Tag 作為唯一識別)
                await _registerViewViewModel.SelectChipByNameAsync(chipData.Tag, FamilyName);

                // Explicitly trigger binding after register tree is loaded
                // (ChipLoadedMessage via Dispatcher.BeginInvoke may not fire in time on first load)
                if (CurrentChip is M8322caViewModel m8322caVm)
                {
                    m8322caVm.UpdateBinding(chipData.Name);
                }

                // Sync PGM options
                SyncPgmOptions(chipData);

                // Set MXXXX operation strategy
                var protocol = _serviceProvider.GetRequiredService<IMxxxxProtocolService>();
                var configService = _serviceProvider.GetRequiredService<IMxxxxConfigService>();
                var strategy = new MxxxxSpecificStrategy(protocol, chipData, _logger, configService);
                _mxxxOpService.SetStrategy(strategy);

                OnPropertyChanged(nameof(UserModeChipDisplayName));

                _logger.Debug($"[MXXXX] 晶片切換完成: {chipData.Name}");
            }
            catch (Exception ex)
            {
                _logger.Error($"[MXXXX] Failed to switch chip: {ex.Message}");
            }

            await Task.CompletedTask;
        }

        #endregion

        #region MXXXX-Specific Logic

        private ISpecificChipViewModel ResolveSpecificViewModel(string chipName)
        {
            return chipName.ToUpper() switch
            {
                "M8322BB" => _serviceProvider.GetRequiredService<M8322bbViewModel>(),
                "M8322BC" => _serviceProvider.GetRequiredService<M8322bcViewModel>(),
                "M8322CA" => _serviceProvider.GetRequiredService<M8322caViewModel>(),
                "M8421AA" => _serviceProvider.GetRequiredService<M8421aaViewModel>(),
                "M8421BA" => _serviceProvider.GetRequiredService<M8421baViewModel>(),
                "M8314AA" => _serviceProvider.GetRequiredService<M8314aaViewModel>(),
                "M8160AA" => _serviceProvider.GetRequiredService<M8160aaViewModel>(),
                _ => new Chips.GenericSpecificChipViewModel(chipName, _registerViewViewModel)
            };
        }

        private void SyncPgmOptions(ChipData chip)
        {
            var pgmOptions = chip.PgmOptions ?? new PgmOptions { Pattern = PgmPattern.Legacy, Cascadable = false };
            _isSyncingPgmOptions = true;
            try
            {
                PgmPattern = pgmOptions.Pattern;
                PgmCascadable = pgmOptions.Cascadable;
            }
            finally
            {
                _isSyncingPgmOptions = false;
            }
        }

        // NOTE: Registry methods moved to base class

        #endregion

        #region Offline Mode RPM Capture

        private void OnPlotWindowClosed(object? sender, EventArgs e)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (IsOfflineModeRpmEnabled)
                    IsOfflineModeRpmEnabled = false;
            });
        }

        async partial void OnIsOfflineModeRpmEnabledChanged(bool value)
        {
            if (value)
                await StartOfflineModeRpmCaptureAsync();
            else
                await StopOfflineModeRpmCaptureAsync();
        }

        private int GetCapturePoles(int selectedPoles)
            => selectedPoles >= 180 ? selectedPoles / 180 : selectedPoles;

        async partial void OnOfflineModeSelectedPolesChanged(int value)
        {
            if (!IsOfflineModeRpmEnabled) return;
            try
            {
                await _captureService.SetPoleAsync(0, GetCapturePoles(value));
            }
            catch (Exception ex)
            {
                _logger.Error($"[MXXXX] Failed to update poles: {ex.Message}");
            }
        }

        async partial void OnSelectedEdgeIndexChanged(int value)
        {
            if (!IsOfflineModeRpmEnabled) return;
            // Need to re-init capture with new edge
            await StopOfflineModeRpmCaptureAsync();
            await StartOfflineModeRpmCaptureAsync();
        }

        private async Task StartOfflineModeRpmCaptureAsync()
        {
            try
            {
                var edge = EdgeOptions[SelectedEdgeIndex].Value;
                var poles = GetCapturePoles(OfflineModeSelectedPoles);

                _captureService.MeasurementDataReceived += OnMeasurementDataReceived;
                await _captureService.StartCaptureAsync(0, poles, edge);

                _offlineRpmAccumulatedTicks = 0;
                InitializeOfflineLogging();
                _ = _plotService.ShowPlotWindowAsync();
                _ = _plotService.ClearAllDataAsync();
                _ = _plotService.AddSignalAsync("RPM", false);

                _logger.Information("[MXXXX] Offline mode RPM capture started");
            }
            catch (Exception ex)
            {
                _captureService.MeasurementDataReceived -= OnMeasurementDataReceived;
                _logger.Error($"[MXXXX] Failed to start RPM capture: {ex.Message}");
                IsOfflineModeRpmEnabled = false;
            }
        }

        private async Task StopOfflineModeRpmCaptureAsync()
        {
            try
            {
                _captureService.MeasurementDataReceived -= OnMeasurementDataReceived;
                await _captureService.StopAndUnsubscribeAsync(0);
                CloseOfflineLogging();

                _rpmBuffer.Clear();
                CurrentRpm = 0;
                _logger.Information("[MXXXX] Offline mode RPM capture stopped");
            }
            catch (Exception ex)
            {
                _logger.Error($"[MXXXX] Failed to stop RPM capture: {ex.Message}");
            }
        }

        private void OnMeasurementDataReceived(object? sender, CaptureData data)
        {
            _offlineRpmAccumulatedTicks += data.Period;
            double timeSec = Math.Round(_offlineRpmAccumulatedTicks / 1_000_000.0, 4);

            if (data.IsNoSignal)
            {
                _ = _plotService.AddDataPointAsync("RPM", timeSec, 0);
                _offlineRpmLogWriter?.WriteLine($"{timeSec},{data.Period},0");
                _rpmBuffer.Clear();
                CurrentRpm = 0;
                return;
            }

            int poles = OfflineModeSelectedPoles;
            double rpmRatio = poles >= 180 ? poles / 720.0 : 1.0;
            double rpm = 60.0 * 1_000_000 * rpmRatio / data.Period;

            _ = _plotService.AddDataPointAsync("RPM", timeSec, rpm);
            _offlineRpmLogWriter?.WriteLine($"{timeSec},{data.Period},{rpm:F1}");

            _rpmBuffer.Enqueue(rpm);
            while (_rpmBuffer.Count > MovingAverageSize)
                _rpmBuffer.Dequeue();

            double avg = 0;
            foreach (var v in _rpmBuffer) avg += v;
            avg /= _rpmBuffer.Count;
            CurrentRpm = Math.Round(avg, 1);
        }

        private void InitializeOfflineLogging()
        {
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                _offlineRpmLogFilePath = Path.Combine(dir, $"Mxxxx_Offline_RPM_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
                _offlineRpmLogWriter = new StreamWriter(_offlineRpmLogFilePath, false, Encoding.UTF8);
                _offlineRpmLogWriter.WriteLine("Timestamp(s),Period(us),RPM");
                _logger.Information($"[MXXXX] Offline RPM log started: {_offlineRpmLogFilePath}");
            }
            catch (Exception ex)
            {
                _logger.Error($"[MXXXX] Failed to init offline RPM log: {ex.Message}");
            }
        }

        private void CloseOfflineLogging()
        {
            if (_offlineRpmLogWriter != null)
            {
                try
                {
                    _offlineRpmLogWriter.Flush();
                    _offlineRpmLogWriter.Close();
                    _offlineRpmLogWriter.Dispose();
                }
                catch { }
                _offlineRpmLogWriter = null;
                _logger.Information("[MXXXX] Offline RPM log file closed.");
            }
        }

        #endregion

        #region MXXXX Operation Modes

        [RelayCommand(CanExecute = nameof(CanEnterMxxxxProgramming))]
        private Task EnterMxxxxProgramming() => HandleModeSwitchAsync(MxxxxOperationMode.Programming);

        private bool CanEnterMxxxxProgramming() => !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Programming;

        [RelayCommand(CanExecute = nameof(CanEnterMxxxxOnline))]
        private Task EnterMxxxxOnline() => HandleModeSwitchAsync(MxxxxOperationMode.Online);

        private bool CanEnterMxxxxOnline() => !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Online;

        [RelayCommand(CanExecute = nameof(CanOfflineMxxxxMode))]
        private Task OfflineMxxxxMode() => HandleModeSwitchAsync(MxxxxOperationMode.Offline);

        private bool CanOfflineMxxxxMode() => !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Offline;

        private async Task HandleModeSwitchAsync(MxxxxOperationMode targetMode)
        {
            // Stop hardware capture before sending programming pattern or changing mode
            if (IsOfflineModeRpmEnabled)
                IsOfflineModeRpmEnabled = false;

            IsMxxxxOpSwitching = true;
            UpdateModeCommands();
            try
            {
                await _mxxxOpService.SetModeAsync(targetMode);
            }
            finally
            {
                IsMxxxxOpSwitching = false;
                UpdateModeCommands();
            }
        }

        private void UpdateModeCommands()
        {
            EnterMxxxxProgrammingCommand.NotifyCanExecuteChanged();
            EnterMxxxxOnlineCommand.NotifyCanExecuteChanged();
            OfflineMxxxxModeCommand.NotifyCanExecuteChanged();
            BurnOneByteCommand.NotifyCanExecuteChanged();
            BurnBytesCommand.NotifyCanExecuteChanged();
        }

        #endregion

        #region Verify Chip (Hardware Identification)

        [RelayCommand(CanExecute = nameof(CanVerifyChip))]
        private async Task VerifyChipAsync()
        {
            // Stop hardware capture before sending programming pattern
            if (IsOfflineModeRpmEnabled)
                IsOfflineModeRpmEnabled = false;

            IsVerifyingChip = true;
            VerifyChipCommand.NotifyCanExecuteChanged();
            bool powerEnabled = false;
            try
            {
                var protocol = _serviceProvider.GetRequiredService<IMxxxxProtocolService>();
                var configService = _serviceProvider.GetRequiredService<IMxxxxConfigService>();
                var config = configService.CurrentConfig;

                // 1. Power sequence: EN_PWR high → EN_HV high → delay 100ms
                _logger.Information("[VerifyChip] 啟用電源: EN_PWR → EN_HV");
                await _gpioTestViewModel.SetPinValueByTagAsync("EN_PWR", true);
                await _gpioTestViewModel.SetPinValueByTagAsync("EN_HV", true);
                powerEnabled = true;
                await Task.Delay(100);

                // 2. Enter PGM mode (legacy pattern)
                _logger.Information("[VerifyChip] 進入 PGM 模式以識別晶片...");
                bool pgmSuccess = await protocol.EnterProgrammingModeAsync(
                    mode: 0,
                    baud: (uint)config.BaudRate,
                    high: config.HighTimeMs,
                    low: config.LowTimeMs,
                    retry: config.RetryCount,
                    to: config.RxTimeout,
                    freq: (uint)config.PwmFreqHz,
                    duty: config.PwmDutyPercent,
                    dur: config.PwmDurationMs,
                    exit: config.ExitOnError);

                if (!pgmSuccess)
                {
                    _logger.Error("[VerifyChip] 無法進入 PGM 模式");
                    DetectedChipName = null;
                    EfuseBurnStatus = null;
                    return;
                }

                // 3. Set WDT timer
                await protocol.SetWatchdogTimerAsync((byte)config.WatchdogTimerValue);
                await Task.Delay(10);

                // 4. Read chip ID
                string? chipName = await protocol.ReadChipIdentificationAsync();

                // 5. Read eFuse burn status (reg 0x8E)
                var burnStatus = await protocol.ReadEfuseBurnStatusAsync();
                EfuseBurnStatus = burnStatus;
                if (burnStatus != null)
                {
                    _logger.Information($"[VerifyChip] eFuse 狀態: Bank0={burnStatus.Bank0Burned}, Bank1={burnStatus.Bank1Burned}, VCC={burnStatus.VccVoltage}, VCC正常={burnStatus.IsVccOk}");
                }
                else
                {
                    _logger.Warning("[VerifyChip] 無法讀取 eFuse 燒錄狀態");
                }

                // 6. Exit PGM mode
                await protocol.ExitModeAndInitPwmAsync();

                // 7. Power down: EN_PWR low → EN_HV low
                _logger.Information("[VerifyChip] 關閉電源: EN_PWR → EN_HV");
                await _gpioTestViewModel.SetPinValueByTagAsync("EN_PWR", false);
                await _gpioTestViewModel.SetPinValueByTagAsync("EN_HV", false);
                powerEnabled = false;

                if (string.IsNullOrEmpty(chipName))
                {
                    _logger.Error("[VerifyChip] 無法讀取晶片 ID 或晶片未知");
                    DetectedChipName = null;
                    MessageBox.Show("無法識別晶片，請確認硬體連線。", "Verify Chip", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _logger.Information($"[VerifyChip] 偵測到晶片: {chipName}");

                // 8. Check if chip exists in MXXXX.json
                var chip = AvailableChips.FirstOrDefault(c => c.Tag.Equals(chipName, StringComparison.OrdinalIgnoreCase));
                if (chip == null)
                {
                    _logger.Warning($"[VerifyChip] 晶片 '{chipName}' 不在支援清單中");
                    DetectedChipName = null;
                    MessageBox.Show("This Chip is not supported!!", "Verify Chip", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // User Mode: show base name only (e.g., "M8322"); Non-User Mode: show full name
                DetectedChipName = IsUserMode && chipName.Length >= 5 ? chipName[..5] : chipName;

                // 9. Auto-select the detected chip
                await SelectChipAsync(chipName);
            }
            catch (Exception ex)
            {
                _logger.Error($"[VerifyChip] 錯誤: {ex.Message}");
                MessageBox.Show($"晶片識別失敗: {ex.Message}", "Verify Chip", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                // Ensure power is turned off even on failure
                if (powerEnabled)
                {
                    try
                    {
                        await _gpioTestViewModel.SetPinValueByTagAsync("EN_PWR", false);
                        await _gpioTestViewModel.SetPinValueByTagAsync("EN_HV", false);
                    }
                    catch (Exception ex)
                    {
                        _logger.Warning($"[VerifyChip] 關閉電源失敗: {ex.Message}");
                    }
                }
                IsVerifyingChip = false;
                VerifyChipCommand.NotifyCanExecuteChanged();
            }
        }

        private bool CanVerifyChip() => !IsVerifyingChip && MxxxxOpMode == MxxxxOperationMode.Offline;

        #endregion

        #region Bank Read / Burn

        [RelayCommand]
        private async Task ReadBank0()
        {
            _logger.Information("[Bank0] Read Bank 0 - not yet implemented");
        }

        [RelayCommand]
        private async Task ReadBank1()
        {
            _logger.Information("[Bank1] Read Bank 1 - not yet implemented");
        }

        [RelayCommand]
        private async Task BurnBank0()
        {
            _logger.Information("[Bank0] Burn Bank 0 - not yet implemented");
        }

        [RelayCommand]
        private async Task BurnBank1()
        {
            _logger.Information("[Bank1] Burn Bank 1 - not yet implemented");
        }

        #endregion

        #region eFuse Burn Group

        [RelayCommand(CanExecute = nameof(CanBurn))]
        private async Task BurnOneByte()
        {
            var selected = _registerViewViewModel.SelectedTreeItem;
            if (selected?.Type != RegisterItemViewModel.ItemType.Register || selected.Register == null)
            {
                MessageBox.Show("Please select a register in the register view.", "Burn", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            uint address = (selected.Peripheral?.BaseAddress ?? 0) + (selected.Register?.AddressOffset ?? 0);
            await ExecuteBurnAsync((byte)address, 1);
        }

        [RelayCommand(CanExecute = nameof(CanBurn))]
        private async Task BurnBytes()
        {
            if (!byte.TryParse(BurnStartAddress, System.Globalization.NumberStyles.HexNumber, null, out byte startAddr))
            {
                MessageBox.Show("Invalid start address (hex).", "Burn", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (BurnByteCount < 1 || BurnByteCount > 255)
            {
                MessageBox.Show("Byte count must be 1-255.", "Burn", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            await ExecuteBurnAsync(startAddr, (byte)BurnByteCount);
        }

        private bool CanBurn() => MxxxxOpMode == MxxxxOperationMode.Programming && !IsBurning && !IsMxxxxOpSwitching;

        private async Task ExecuteBurnAsync(byte address, byte length)
        {
            var protocol = _serviceProvider.GetRequiredService<IMxxxxProtocolService>();
            IsBurning = true;
            BurnOneByteCommand.NotifyCanExecuteChanged();
            BurnBytesCommand.NotifyCanExecuteChanged();
            try
            {
                // 1. User confirmation (before any hardware interaction)
                var confirm = MessageBox.Show(
                    $"WARNING: eFuse burn is IRREVERSIBLE!\n\nAddress: 0x{address:X2}\nLength: {length} byte(s)\n\nProceed?",
                    "Confirm eFuse Burn",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes)
                    return;

                // 2. Pause WDT+register polling & disable auto write/verify
                await _mxxxOpService.PausePollingAsync();
                bool savedAutoVerify = _registerViewViewModel.AutoVerify;
                _registerViewViewModel.IsSuppressingAutoWrite = true;
                _registerViewViewModel.AutoVerify = false;
                try
                {
                    // 3. Pre-check VCC voltage (read 0x8E)
                    var status = await protocol.ReadEfuseBurnStatusAsync();
                    if (status == null || !status.IsVccOk)
                    {
                        string msg = status == null
                            ? "Cannot read burn status register (0x8E)."
                            : $"VCC voltage abnormal (reg0x8E=0x{status.RawValue:X2}). Cannot burn.";
                        _logger.Error($"[Burn] {msg}");
                        MessageBox.Show(msg, "Burn Aborted", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                    _logger.Information($"[Burn] Pre-check VCC OK (reg0x8E=0x{status.RawValue:X2}, Bank0={status.Bank0Burned}, Bank1={status.Bank1Burned})");

                    // 4. Set write enable (0x85 = 0x01)
                    await protocol.SetWriteEnableAsync(0x01);

                    // 5. Execute A7/A8 command
                    await protocol.ProgramEfuseAsync(address, length, confirmed: true);

                    // 6. Wait for burn to settle
                    await Task.Delay(100);

                    // 7. Disable write enable (0x85 = 0x00)
                    await protocol.SetWriteEnableAsync(0x00);

                    // 8. Post-check VCC voltage (read 0x8E after burn — notify only)
                    status = await protocol.ReadEfuseBurnStatusAsync();
                    if (status == null || !status.IsVccOk)
                    {
                        string msg = status == null
                            ? "Cannot read burn status after burn."
                            : $"VCC voltage abnormal after burn (reg0x8E=0x{status.RawValue:X2}).";
                        _logger.Warning($"[Burn] {msg}");
                        MessageBox.Show($"eFuse burn executed, but post-check warning:\n{msg}", "Burn Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    else
                    {
                        _logger.Information($"[Burn] Post-check VCC OK (reg0x8E=0x{status.RawValue:X2}, Bank0={status.Bank0Burned}, Bank1={status.Bank1Burned})");
                        _logger.Information($"[Burn] eFuse burn complete: addr=0x{address:X2}, length={length}");
                        MessageBox.Show("eFuse burn completed successfully.", "Burn Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                finally
                {
                    // 9. Resume WDT+register polling & restore auto write/verify
                    _registerViewViewModel.IsSuppressingAutoWrite = false;
                    _registerViewViewModel.AutoVerify = savedAutoVerify;
                    _mxxxOpService.ResumePolling();
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[Burn] eFuse burn failed: {ex.Message}");
                MessageBox.Show($"Burn failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsBurning = false;
                BurnOneByteCommand.NotifyCanExecuteChanged();
                BurnBytesCommand.NotifyCanExecuteChanged();
            }
        }

        #endregion

        #region Proxy Commands

        // NOTE: SaveSnapshotAsync, LoadSnapshotAsync, OpenRegisterView 已移至基類

        [RelayCommand]
        private async Task ReadAllRegistersAsync()
        {
            if (_registerViewViewModel.ReadAllCommand.CanExecute(null))
            {
                await _registerViewViewModel.ReadAllCommand.ExecuteAsync(null);
            }
        }

        [RelayCommand]
        private async Task WriteAllRegistersAsync()
        {
            if (_registerViewViewModel.WriteAllCommand.CanExecute(null))
            {
                await _registerViewViewModel.WriteAllCommand.ExecuteAsync(null);
            }
        }

        [RelayCommand]
        private void OpenRpmPlot()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenRpmPlotCommand.CanExecute(null))
            {
                mainVm.OpenRpmPlotCommand.Execute(null);
            }
        }

        [RelayCommand]
        private void OpenPwmTest()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenPwmTestCommand.CanExecute(null))
            {
                mainVm.OpenPwmTestCommand.Execute(null);
            }
        }

        [RelayCommand]
        private void OpenGpioTest()
        {
            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            if (mainVm.OpenGpioTestCommand.CanExecute(null))
            {
                mainVm.OpenGpioTestCommand.Execute(null);
            }
        }

        /// <summary>
        /// 開啟 PGM 詳細設定視窗
        /// </summary>
        [RelayCommand]
        private void OpenPgmSettings()
        {
            var pgmWindow = _serviceProvider.GetRequiredService<Views.ProgrammingModeWindow>();

            // ProgrammingModeViewModel 會從 IMxxxxConfigService 同步載入所有參數
            // 只需同步當前 UI 上可能被修改的 Pattern 和 Cascadable
            pgmWindow.ViewModel.PgmPattern = this.PgmPattern;
            pgmWindow.ViewModel.PgmCascadable = this.PgmCascadable;

            // 監聽視窗關閉前的設定，以便同步回主介面
            pgmWindow.Closed += (s, e) =>
            {
                this.PgmPattern = pgmWindow.ViewModel.PgmPattern;
                this.PgmCascadable = pgmWindow.ViewModel.PgmCascadable;
                _logger.Information($"[MxxxxViewModel] PGM settings updated from popup: Pattern={PgmPattern}, Cascade={PgmCascadable}");
            };

            pgmWindow.Owner = App.Current.MainWindow;
            pgmWindow.Show();
        }

        #endregion

        // NOTE: SelectChipAsync 已在基類中實作

        public override void Dispose()
        {
            // 取消訂閱繪圖視窗關閉事件
            _plotService.PlotWindowClosed -= OnPlotWindowClosed;

            // Uncheck RPM → triggers OnIsOfflineModeRpmEnabledChanged → stop capture + unsubscribe
            if (IsOfflineModeRpmEnabled)
                IsOfflineModeRpmEnabled = false;

            // Call base class disposal
            base.Dispose();

            _logger.Debug("[MXXXX] MxxxxViewModel disposed");
        }
    }
}
