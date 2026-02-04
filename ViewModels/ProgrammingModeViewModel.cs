using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Services;
using System;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels
{
    public partial class ProgrammingModeViewModel : ObservableObject
    {
        private readonly IMxxxxProtocolService _mxxxxService;
        private readonly ILogger _logger;

        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _statusMessage = "Ready";

        // PGM Parameters
        [ObservableProperty] private string _pgmPattern = "modern";
        [ObservableProperty] private bool _pgmCascadable = false;
        [ObservableProperty] private uint _pgmBaud = 115200;
        [ObservableProperty] private int _pgmHigh = 1;
        [ObservableProperty] private int _pgmLow = 0;
        [ObservableProperty] private int _pgmRetry = 3;
        [ObservableProperty] private int _pgmTimeout = 1000;
        [ObservableProperty] private uint _pgmFreq = 1000;
        [ObservableProperty] private int _pgmDuty = 50;
        [ObservableProperty] private int _pgmDur = 100;
        [ObservableProperty] private int _pgmExitOnError = 0;
        [ObservableProperty] private int _wdtIntervalMs = 500;
        [ObservableProperty] private bool _isWdtVerbose = true; // Default to verbose
        [ObservableProperty] private bool _isWdtRunning;

        public string WdtStatusColor => IsWdtRunning ? "#DC3545" : "#6C757D"; // Running: Red, Stopped: Gray

        private CancellationTokenSource? _wdtCts;

        public string[] AvailablePatterns => new[] { "legacy", "modern", "cascade" };

        public ProgrammingModeViewModel(IMxxxxProtocolService mxxxxService, ILogger logger)
        {
            _mxxxxService = mxxxxService;
            _logger = logger;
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
            // 使用 A5 命令退出 PGM 模式
            await _mxxxxService.SendRawUartByteAsync(0xA5);
            StatusMessage = "PGM Exit Command Sent (A5)";
        });

        [RelayCommand]
        private Task ExitModeAndInitPwmAsync() => RunAsync(async () =>
        {
            StopWdt();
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

            _wdtCts = new CancellationTokenSource();
            IsWdtRunning = true;
            OnPropertyChanged(nameof(WdtStatusColor));
            
            _ = Task.Run(async () =>
            {
                var token = _wdtCts.Token;
                _logger.Information($"WDT Watchdog Task Started (Interval: {WdtIntervalMs}ms)");
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        // 發送 A4 看門狗重置命令（注意：不是 A5！）
                        await _mxxxxService.SendRawUartByteAsync(0xA4, token, !IsWdtVerbose);

                        if (IsWdtVerbose)
                            _logger.Debug($"WDT Reset (A4) sent at {DateTime.Now:HH:mm:ss.fff}");

                        await Task.Delay(WdtIntervalMs, token);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    _logger.Error($"WDT Watchdog Task Error: {ex.Message}");
                }
                finally
                {
                    IsWdtRunning = false;
                    OnPropertyChanged(nameof(WdtStatusColor));
                    _logger.Information("WDT Watchdog Task Stopped");
                }
            });

            await Task.CompletedTask;
        }

        private void StopWdt()
        {
            _wdtCts?.Cancel();
            _wdtCts?.Dispose();
            _wdtCts = null;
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
    }
}
