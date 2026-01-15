using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using System.Windows;

namespace GmtTestTool.Services
{
    public class MxxxxOperationService : IMxxxxOperationService, IDisposable
    {
        private readonly IMxxxxProtocolService _protocol;
        private readonly IPlotService _plotService;
        private readonly ILogger _logger;
        // 使用系統自定義的 MessageBox 或透過介面注入
        // 考慮到專案現狀，我們先透過 ILogger 記錄並假設 UI 層處理通知，
        // 或後續注入 IDialogService。

        private IMxxxxSpecificStrategy? _strategy;
        private MxxxxOperationMode _currentMode = MxxxxOperationMode.Exit;
        private bool _isSwitching;
        private CancellationTokenSource? _cts;
        
        private string? _logFilePath;
        private StreamWriter? _logWriter;
        private Stopwatch _onlineStopwatch = new Stopwatch();

        private int _failureCount = 0;
        private const int MaxFailures = 3;

        public MxxxxOperationMode CurrentMode => _currentMode;
        public bool IsSwitching => _isSwitching;
        public int ReadInterval { get; set; } = 50;

        public event EventHandler<MxxxxOperationMode>? ModeChanged;

        public MxxxxOperationService(
            IMxxxxProtocolService protocol, 
            IPlotService plotService, 
            ILogger logger)
        {
            _protocol = protocol;
            _plotService = plotService;
            _logger = logger;
        }

        public void SetStrategy(IMxxxxSpecificStrategy strategy)
        {
            _strategy = strategy;
            _logger.Information($"MXXXX Strategy set: {strategy.GetType().Name}");
        }

        public async Task<bool> SetModeAsync(MxxxxOperationMode targetMode)
        {
            if (_currentMode == targetMode || _isSwitching) return false;

            _isSwitching = true;
            _logger.Information($"Switching MXXXX mode: {_currentMode} -> {targetMode}");

            try
            {
                // 1. 停止當前任務
                StopAllTasks();

                // 2. 硬體轉換邏輯
                if (targetMode == MxxxxOperationMode.Exit)
                {
                    await _protocol.ExitModeAndInitPwmAsync();
                }
                else if (_currentMode == MxxxxOperationMode.Exit)
                {
                    // 從 Exit 進入 PGM/Online 需要發送 Pattern
                    if (_strategy == null) throw new InvalidOperationException("Strategy not set.");
                    await _strategy.ExecuteProgrammingPatternAsync();
                }

                // 3. 更新狀態
                _currentMode = targetMode;
                _failureCount = 0;

                // 4. 啟動新模式任務
                StartModeTasks(targetMode);

                ModeChanged?.Invoke(this, _currentMode);
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to switch MXXXX mode: {ex.Message}");
                await ForceExitAsync("Hardware communication failure during mode switch.");
                return false;
            }
            finally
            {
                _isSwitching = false;
            }
        }

        private void StartModeTasks(MxxxxOperationMode mode)
        {
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            switch (mode)
            {
                case MxxxxOperationMode.Programming:
                    _ = Task.Run(() => WatchdogLoop(token), token);
                    _ = Task.Run(() => RegisterPollingLoop(token), token);
                    break;

                case MxxxxOperationMode.Online:
                    InitializeLogging();
                    _onlineStopwatch.Restart();
                    _ = _plotService.ShowPlotWindowAsync();
                    _ = _plotService.ClearAllDataAsync(); // 移除其他現有訊號
                    _ = _plotService.AddSignalAsync("RPM", false); // 確保信號已建立
                    _ = Task.Run(() => RpmPollingLoop(token), token);
                    break;
            }
        }

        private void StopAllTasks()
        {
            if (_cts != null)
            {
                _logger.Information("Stopping all MXXXX background tasks...");
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

            CloseLogging();
            _onlineStopwatch.Stop();
        }

        private async Task WatchdogLoop(CancellationToken token)
        {
            _logger.Information("Watchdog Task: STARTED");
            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        // 根據計畫使用 A4 (BlindWrite)
                        await _protocol.BlindWriteAsync(0xA4, token); 
                        await Task.Delay(500, token);
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        _logger.Warning($"Watchdog tick failed: {ex.Message}");
                        if (await IncrementFailureAsync()) break;
                    }
                }
            }
            finally
            {
                _logger.Information("Watchdog Task: STOPPED");
            }
        }

        private async Task RegisterPollingLoop(CancellationToken token)
        {
            _logger.Information("Register Polling Task: STARTED");
            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        // 使用 A30010 讀取暫存器
                        // 這裡暫時模擬呼叫，因為 ReadMultipleRegistersAsync 在 MxxxxProtocolService 中回傳空
                        _logger.Debug("MXXXX Register Polling... (Simulated A30010)");
                        await Task.Delay(1000, token);
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception)
                    {
                        if (await IncrementFailureAsync()) break;
                    }
                }
            }
            finally
            {
                _logger.Information("Register Polling Task: STOPPED");
            }
        }

        private async Task RpmPollingLoop(CancellationToken token)
        {
            _logger.Information("RPM Polling Task: STARTED");
            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        if (_strategy == null) break;
                        var raw = await _strategy.ReadRpmRawDataAsync();
                        if (raw == null)
                        {
                            if (await IncrementFailureAsync()) break;
                            continue;
                        }

                        _failureCount = 0; // 重置失敗計數
                        double rpm = _strategy.CalculateRpm(raw.Value);
                        long timestamp = _onlineStopwatch.ElapsedMilliseconds;

                        // 第一筆強制度為 0
                        if (timestamp < 10) timestamp = 0;

                        // 推送數據至繪圖 (假設 PlotService 支援動態添加訊號)
                        await _plotService.AddDataPointAsync("RPM", (double)timestamp, rpm);

                        // 儲存數據至檔案
                        await SaveDataToLogAsync(timestamp, raw.Value, rpm);

                        await Task.Delay(ReadInterval, token);
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        _logger.Error($"RPM Polling loop error: {ex.Message}");
                        if (await IncrementFailureAsync()) break;
                    }
                }
            }
            finally
            {
                _logger.Information("RPM Polling Task: STOPPED");
            }
        }

        private async Task<bool> IncrementFailureAsync()
        {
            _failureCount++;
            if (_failureCount >= MaxFailures)
            {
                await ForceExitAsync("Communication lost (No Data response after 3 attempts).");
                return true;
            }
            return false;
        }

        private async Task ForceExitAsync(string message)
        {
            _logger.Error($"FORCE EXIT: {message}");
            
            _cts?.Cancel();
            _currentMode = MxxxxOperationMode.Exit;
            
            try
            {
                await _protocol.ExitModeAndInitPwmAsync();
            }
            catch { }

            ModeChanged?.Invoke(this, _currentMode);
            
            // 通知 UI
            CustomMessageBox.Show(message, "MXXXX System Alert", MsgBoxButton.OK, MsgBoxImage.Warning);
        }

        private void InitializeLogging()
        {
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                _logFilePath = Path.Combine(dir, $"Mxxxx_RPM_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
                _logWriter = new StreamWriter(_logFilePath, false, Encoding.UTF8);
                _logWriter.WriteLine("Timestamp(ms),RawData,RPM");
                _logger.Information($"Logging started: {_logFilePath}");
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to init log file: {ex.Message}");
            }
        }

        private async Task SaveDataToLogAsync(long ms, ushort raw, double rpm)
        {
            if (_logWriter == null) return;
            try
            {
                await _logWriter.WriteLineAsync($"{ms},{raw},{rpm:F1}");
            }
            catch { }
        }

        private void CloseLogging()
        {
            if (_logWriter != null)
            {
                try
                {
                    _logWriter.Flush();
                    _logWriter.Close();
                    _logWriter.Dispose();
                }
                catch { }
                _logWriter = null;
                _logger.Information("MXXXX Log file closed.");
            }
        }

        public void Dispose()
        {
            StopAllTasks();
        }
    }
}
