using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Infrastructure;
using System;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class ProgrammingModeViewModel : ObservableObject
    {
        private readonly IMxxxxProtocolService _mxxxxService;
        private readonly ILogger _logger;
        private readonly IMxxxxConfigService _mxxxxConfigService;
        private readonly IMxxxxOperationService? _mxxxxOperationService;
        private readonly IOperationModeService _operationModeService;

        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _statusMessage = "Ready";

        // PGM Parameters
        [ObservableProperty] private string _pgmPattern = "legacy";
        [ObservableProperty] private bool _pgmCascadable = false;
        [ObservableProperty] private uint _pgmBaud = 9600;
        [ObservableProperty] private int _pgmHigh = 1;
        [ObservableProperty] private int _pgmLow = 20;
        [ObservableProperty] private int _pgmRetry = 3;
        [ObservableProperty] private int _pgmTimeout = 1000;
        [ObservableProperty] private uint _pgmFreq = 1000;
        [ObservableProperty] private int _pgmDuty = 5;
        [ObservableProperty] private int _pgmDur = 100;
        [ObservableProperty] private int _pgmExitOnError = 0;
        [ObservableProperty] private bool _isPgmModeVerbose = false;
        [ObservableProperty] private bool _isWdtRunning;

        // NEW Properties
        [ObservableProperty] private int _watchdogTimerValue = 10;
        [ObservableProperty] private double _rpmRatio = 1.0;
        [ObservableProperty] private bool _registerPollingEnabled = true;
        [ObservableProperty] private ushort _registerCrc = 0x0000;
        [ObservableProperty] private int _registerPollingIntervalMs = 1000;

        public string WdtStatusColor => IsWdtRunning ? "#DC3545" : "#6C757D"; // Running: Red, Stopped: Gray

        private CancellationTokenSource? _wdtCts;

        public string[] AvailablePatterns => new[] { "legacy", "modern", "cascade" };

        public ProgrammingModeViewModel(
            IMxxxxProtocolService mxxxxService,
            ILogger logger,
            IMxxxxConfigService mxxxxConfigService,
            IOperationModeService operationModeService,
            IMxxxxOperationService? mxxxxOperationService = null)
        {
            _mxxxxService = mxxxxService;
            _logger = logger;
            _mxxxxConfigService = mxxxxConfigService;
            _operationModeService = operationModeService;
            _mxxxxOperationService = mxxxxOperationService;

            // Load configuration synchronously to ensure values are ready before window shows
            LoadConfiguration();

            // Subscribe to CRC updates
            if (_mxxxxOperationService != null)
            {
                _mxxxxOperationService.RegisterCrcUpdated += OnRegisterCrcUpdated;
            }
        }

        [RelayCommand]
        private Task EnterPgmAsync() => RunAsync(async () =>
        {
            StatusMessage = "Entering PGM Mode...";
            
            int modeInt = PgmPattern.ToLower() switch
            {
                "legacy" => 0,
                "modern" => 1,
                "cascade" => 2,
                _ => 1
            };

            bool success = await _mxxxxService.EnterProgrammingModeAsync(
                modeInt, PgmBaud, PgmHigh, PgmLow, PgmRetry, 
                PgmTimeout, PgmFreq, PgmDuty, PgmDur, PgmExitOnError);
            
            StatusMessage = success ? $"PGM Mode Success (ACK) - {PgmPattern.ToUpper()}" : $"PGM Mode Failed (NACK) - {PgmPattern.ToUpper()}";

            await StartWdtAsync();
        });

        [RelayCommand]
        private Task ExitPgmAsync() => RunAsync(async () =>
        {
            StopWdt();
            await PromptResetAutoReloadAsync();
            // 使用 A5 命令退出 PGM 模式
            await _mxxxxService.SendRawUartByteAsync(0xA5);
            StatusMessage = "PGM Exit Command Sent (A5)";
        });

        [RelayCommand]
        private Task ExitModeAndInitPwmAsync() => RunAsync(async () =>
        {
            StopWdt();
            await PromptResetAutoReloadAsync();
            await _mxxxxService.ExitModeAndInitPwmAsync();
            StatusMessage = "Exit Mode & Init PWM Command Sent";
        });

        [RelayCommand]
        private async Task ToggleWdtReset()
        {
            if (IsWdtRunning)
                StopWdt();
            else
                await StartWdtAsync();
        }

        private async Task StartWdtAsync()
        {
            if (IsWdtRunning || !EnsureConnected()) return;

            try
            {
                // Step 1: 設置 Watchdog Timer 值到 0x84 暫存器
                _logger.Information($"[WDT] Step 1: Setting WDT timer value = {WatchdogTimerValue} (×125ms = {WatchdogTimerValue * 125}ms)");
                await _mxxxxService.SetWatchdogTimerAsync((byte)WatchdogTimerValue);

                // Step 2: 等待 10ms 確保寫入完成
                await Task.Delay(10);
                _logger.Information("[WDT] Step 2: WDT setup complete");

                // Step 2.5: 關閉自動重載 (寫入 0x01 到 0x86)
                _logger.Information(_operationModeService.CurrentMode == OperationMode.UserMode
                    ? "[WDT] Step 2.5: Setting auto-reload off"
                    : "[WDT] Step 2.5: Setting auto-reload off (0x86 = 0x01)");
                await _mxxxxService.SetAutoReloadOffAsync(0x01);

                // Step 3: 啟動週期性 A4 重置任務
                _wdtCts = new CancellationTokenSource();
                IsWdtRunning = true;
                OnPropertyChanged(nameof(WdtStatusColor));

                _ = Task.Run(async () =>
                {
                    var token = _wdtCts.Token;
                    _logger.Information("[WDT] Step 3: Starting periodic A4 reset loop (Interval: 500ms)");

                    try
                    {
                        while (!token.IsCancellationRequested)
                        {
                            await _mxxxxService.SendRawUartByteAsync(0xA4, token, !IsPgmModeVerbose);

                            if (IsPgmModeVerbose)
                                _logger.Debug($"[WDT] A4 reset sent at {DateTime.Now:HH:mm:ss.fff}");

                            await Task.Delay(500, token);
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        _logger.Error($"[WDT] Watchdog Task Error: {ex.Message}");
                    }
                    finally
                    {
                        IsWdtRunning = false;
                        OnPropertyChanged(nameof(WdtStatusColor));
                        _logger.Information("[WDT] Watchdog Task Stopped");
                    }
                });

                StatusMessage = "WDT Started";
            }
            catch (Exception ex)
            {
                _logger.Error($"[WDT] Failed to start: {ex.Message}");
                StatusMessage = $"WDT Start Error: {ex.Message}";
            }
        }

        private void StopWdt()
        {
            _wdtCts?.Cancel();
            _wdtCts?.Dispose();
            _wdtCts = null;
        }

        /// <summary>
        /// 非 User Mode 時，提示使用者是否在退出前重置 auto-reload 位元 (0x86 = 0x00)
        /// </summary>
        private async Task PromptResetAutoReloadAsync()
        {
            if (_operationModeService.CurrentMode == OperationMode.UserMode)
                return;

            var result = CustomMessageBox.Show(
                "Reset auto-reload bit (0x86 = 0x00) before exit?",
                "Auto Reload Reset",
                MsgBoxButton.YesNo,
                MsgBoxImage.Question);

            if (result == MsgBoxResult.Yes)
            {
                await _mxxxxService.SetAutoReloadOffAsync(0x00);
                _logger.Information(_operationModeService.CurrentMode == OperationMode.UserMode
                    ? "[PGM Exit] Auto-reload bit reset"
                    : "[PGM Exit] Auto-reload bit reset (0x86 = 0x00)");
            }
        }

        private bool EnsureConnected()
        {
            if (_mxxxxService.IsConnected) return true;

            StatusMessage = "Error: HID Device not connected!";
            CustomMessageBox.Show("HID Device not connected! Please connect and try again.", "Connection Error", MsgBoxButton.OK, MsgBoxImage.Warning);
            return false;
        }

        private async Task RunAsync(Func<Task> action)
        {
            if (!EnsureConnected()) return;
            IsBusy = true;
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
                _logger.Error(StatusMessage);
            }
            finally
            {
                IsBusy = false;
            }
        }

        // ==================== Configuration Loading ====================

        /// <summary>
        /// Load configuration synchronously to ensure values are available immediately
        /// </summary>
        private void LoadConfiguration()
        {
            // LoadAsync() typically just reads from CurrentConfig which is already loaded
            // by the singleton ConfigService during startup
            var config = _mxxxxConfigService.CurrentConfig;

            // Existing parameters
            PgmBaud = (uint)config.BaudRate;
            PgmExitOnError = config.ExitOnError;
            PgmHigh = config.HighTimeMs;
            PgmLow = config.LowTimeMs;
            PgmRetry = config.RetryCount;
            PgmTimeout = config.RxTimeout;
            PgmFreq = (uint)config.PwmFreqHz;
            PgmDuty = config.PwmDutyPercent;
            PgmDur = config.PwmDurationMs;
            IsPgmModeVerbose = config.IsPgmModeVerbose;

            // NEW parameters
            WatchdogTimerValue = config.WatchdogTimerValue;
            RpmRatio = config.RpmRatio;
            RegisterPollingEnabled = config.RegisterPollingEnabled;
            RegisterPollingIntervalMs = config.RegisterPollingIntervalMs;

            _logger.Debug($"[PgmVM] Configuration loaded: Baud={PgmBaud}, High={PgmHigh}ms, Low={PgmLow}ms");
        }

        // ==================== Property Change Handlers ====================

        partial void OnPgmBaudChanged(uint value)
        {
            _mxxxxConfigService.CurrentConfig.BaudRate = (int)value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmExitOnErrorChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.ExitOnError = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmHighChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.HighTimeMs = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmLowChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.LowTimeMs = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmRetryChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.RetryCount = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmTimeoutChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.RxTimeout = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmFreqChanged(uint value)
        {
            _mxxxxConfigService.CurrentConfig.PwmFreqHz = (int)value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmDutyChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.PwmDutyPercent = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnPgmDurChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.PwmDurationMs = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        partial void OnIsPgmModeVerboseChanged(bool value)
        {
            _mxxxxConfigService.CurrentConfig.IsPgmModeVerbose = value;
            _ = _mxxxxConfigService.SaveAsync();
        }

        // NEW parameter save handlers
        partial void OnWatchdogTimerValueChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.WatchdogTimerValue = value;
            _ = _mxxxxConfigService.SaveAsync();
            _logger.Information($"[PgmVM] Watchdog Timer Value updated: {value} (×125ms = {value * 125}ms)");
        }

        partial void OnRpmRatioChanged(double value)
        {
            _mxxxxConfigService.CurrentConfig.RpmRatio = value;
            _ = _mxxxxConfigService.SaveAsync();
            _logger.Information($"[PgmVM] RPM Ratio updated: {value}");
        }

        partial void OnRegisterPollingEnabledChanged(bool value)
        {
            _mxxxxConfigService.CurrentConfig.RegisterPollingEnabled = value;
            _ = _mxxxxConfigService.SaveAsync();

            if (_mxxxxOperationService != null)
            {
                _mxxxxOperationService.RegisterPollingEnabled = value;
            }

            _logger.Information($"[PgmVM] Register Polling: {(value ? "ENABLED" : "DISABLED")}");
        }

        partial void OnRegisterPollingIntervalMsChanged(int value)
        {
            _mxxxxConfigService.CurrentConfig.RegisterPollingIntervalMs = value;
            _ = _mxxxxConfigService.SaveAsync();
            _logger.Information($"[PgmVM] Register Polling Interval updated: {value}ms");
        }

        // ==================== CRC Update Handler ====================

        private void OnRegisterCrcUpdated(object? sender, ushort crc)
        {
            RegisterCrc = crc;
        }
    }
}
