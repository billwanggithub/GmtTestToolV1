using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GmtTestTool.Models;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.ViewModels;
using System.Windows;

namespace GmtTestTool.Services
{
    public class MxxxxOperationService : IMxxxxOperationService, IDisposable
    {
        private readonly IMxxxxProtocolService _protocol;
        private readonly IPlotService _plotService;
        private readonly ILogger _logger;
        private readonly IMxxxxConfigService _configService;
        private readonly IOperationModeService _operationModeService;
        private readonly IMcuService _mcuService;
        private readonly GpioTestViewModel _gpioTestViewModel;

        private IMxxxxSpecificStrategy? _strategy;
        private MxxxxOperationMode _currentMode = MxxxxOperationMode.Offline;
        private bool _isSwitching;
        private CancellationTokenSource? _cts;
        
        private string? _logFilePath;
        private StreamWriter? _logWriter;
        private Stopwatch _onlineStopwatch = new Stopwatch();

        private int _failureCount = 0;
        private const int MaxFailures = 3;

        private bool _registerPollingEnabled = true;
        private bool _hideRegisterDetails;
        private TaskCompletionSource<bool>? _wdtInitComplete;
        private readonly SemaphoreSlim _pollingPause = new(1, 1);

        public MxxxxOperationMode CurrentMode => _currentMode;
        public bool IsSwitching => _isSwitching;
        public int ReadInterval { get; set; } = 50;

        public bool HideRegisterDetails
        {
            get => _hideRegisterDetails;
            set
            {
                _hideRegisterDetails = value;
                _protocol.HideRegisterDetails = value;
            }
        }

        /// <summary>
        /// 啟用或停用暫存器輪詢
        /// </summary>
        public bool RegisterPollingEnabled
        {
            get => _registerPollingEnabled;
            set
            {
                _registerPollingEnabled = value;
                _logger.Information($"[RegPoll] Register Polling: {(value ? "ENABLED" : "DISABLED")}");
            }
        }

        public async Task PausePollingAsync()
        {
            await _pollingPause.WaitAsync();
            _logger.Information("[PGM Loop] Polling PAUSED for burn operation");
        }

        public void ResumePolling()
        {
            _pollingPause.Release();
            _logger.Information("[PGM Loop] Polling RESUMED after burn operation");
        }

        public event EventHandler<MxxxxOperationMode>? ModeChanged;

        /// <summary>
        /// RPM 資料更新事件（每個輪詢週期觸發，供 UI 顯示即時 RPM）
        /// </summary>
        public event EventHandler<double>? RpmUpdated;

        /// <summary>
        /// Register CRC 更新事件（供 UI 訂閱）
        /// </summary>
        public event EventHandler<ushort>? RegisterCrcUpdated;

        /// <summary>
        /// Register 資料更新事件（供 UI 更新暫存器值）
        /// </summary>
        public event EventHandler<(byte[] Data, int BaseAddress)>? RegisterDataUpdated;

        /// <summary>
        /// 取得 GUI 暫存器值的回調（供 PGM 進入時寫入晶片）
        /// </summary>
        public Func<(int BaseAddress, byte[] Values)?>? GetGuiRegisterValuesCallback { get; set; }

        public MxxxxOperationService(
            IMxxxxProtocolService protocol,
            IPlotService plotService,
            ILogger logger,
            IMxxxxConfigService configService,
            IOperationModeService operationModeService,
            IMcuService mcuService,
            GpioTestViewModel gpioTestViewModel)
        {
            _protocol = protocol;
            _plotService = plotService;
            _logger = logger;
            _configService = configService;
            _operationModeService = operationModeService;
            _mcuService = mcuService;
            _gpioTestViewModel = gpioTestViewModel;

            ReadInterval = 50;
            _registerPollingEnabled = configService.CurrentConfig.RegisterPollingEnabled;
        }

        // ── LED Flash 常數（與 GpioTestViewModel 預設定義一致）──
        private const int LedgPort = 2;   // LEDG: Port C, Pin 14
        private const int LedgPin = 14;
        private const int LedFlashDurationMs = 50;

        /// <summary>
        /// 觸發 LEDG 脈衝（失敗靜默處理，不中斷輪詢操作）
        /// </summary>
        private async Task FlashLedgAsync()
        {
            try
            {
                await _mcuService.SetGpioPinAsync(LedgPort, LedgPin, 1);
                await Task.Delay(LedFlashDurationMs);
                await _mcuService.SetGpioPinAsync(LedgPort, LedgPin, 0);
            }
            catch
            {
                // LED 閃爍為視覺回饋，失敗不應中斷輪詢操作
            }
        }

        public void SetStrategy(IMxxxxSpecificStrategy strategy)
        {
            _strategy = strategy;
            _logger.Information($"MXXXX Strategy set: {strategy.GetType().Name}");

            // 應用 RPM Ratio
            if (strategy is MxxxxSpecificStrategy specificStrategy)
            {
                specificStrategy.SetRpmRatio(_configService.CurrentConfig.RpmRatio);
            }
        }

        /// <summary>
        /// 獲取標記為 "General" 的周邊資訊（基址和暫存器總數）
        /// </summary>
        /// <returns>Tuple (baseAddress, registerCount) 如果找不到則返回 null</returns>
        private (int baseAddress, int registerCount)? GetGeneralPeripheralInfo()
        {
            if (_strategy is not MxxxxSpecificStrategy specificStrategy)
            {
                _logger.Warning("[RegPoll] Strategy is not MxxxxSpecificStrategy type");
                return null;
            }

            var chipData = specificStrategy.ChipData;
            if (chipData?.Peripherals == null)
            {
                _logger.Warning("[RegPoll] ChipData or Peripherals is null");
                return null;
            }

            // ✅ 修正：根據 tag 屬性查找（不是 name）
            var generalPeripheral = chipData.Peripherals
                .FirstOrDefault(p => p.Tag != null && p.Tag.Equals("General", StringComparison.OrdinalIgnoreCase));

            if (generalPeripheral == null)
            {
                _logger.Warning("[RegPoll] Peripheral with tag='General' not found in chip definition");
                return null;
            }

            int baseAddress = (int)generalPeripheral.BaseAddress;
            int registerCount = generalPeripheral.Registers?.Count ?? 0;

            if (registerCount == 0)
            {
                if (!HideRegisterDetails)
                    _logger.Warning($"[RegPoll] General peripheral '{generalPeripheral.Name}' has no registers");
                else
                    _logger.Warning("[RegPoll] General peripheral has no registers");
                return null;
            }

            if (!HideRegisterDetails)
                _logger.Information($"[RegPoll] General peripheral found: Name='{generalPeripheral.Name}', Tag='{generalPeripheral.Tag}', BaseAddress=0x{baseAddress:X}, RegisterCount={registerCount}");
            else
                _logger.Information($"[RegPoll] General peripheral found: RegisterCount={registerCount}");
            return (baseAddress, registerCount);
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
                if (targetMode == MxxxxOperationMode.Offline)
                {
                    // 非 User Mode 時，提示是否重置 auto-reload 位元
                    if (_operationModeService.CurrentMode != OperationMode.UserMode)
                    {
                        var result = CustomMessageBox.Show(
                            "Reset auto-reload bit (0x86 = 0x00) before exit?",
                            "Auto Reload Reset",
                            MsgBoxButton.YesNo,
                            MsgBoxImage.Question);

                        if (result == MsgBoxResult.Yes)
                        {
                            await _protocol.SetAutoReloadOffAsync(0x00);
                            _logger.Information("[PGM Exit] Auto-reload bit reset (0x86 = 0x00)");
                        }
                    }

                    await _protocol.ExitModeAndInitPwmAsync();

                    // Power down: EN_PWR low → EN_HV low
                    await PowerDownAsync();
                }
                else if (_currentMode == MxxxxOperationMode.Offline)
                {
                    // 從 Offline 進入 PGM/Online 需要發送 Pattern
                    if (_strategy == null) throw new InvalidOperationException("Strategy not set.");

                    // Power up: EN_PWR high → EN_HV high
                    await PowerUpAsync();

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
                    // Set WDT timer first, then start polling loop (A4 + optional register read)
                    _wdtInitComplete = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _ = Task.Run(async () => await InitializeWatchdogTimerAsync(token), token);
                    _ = Task.Run(() => WatchdogAndRegisterPollingLoop(token), token);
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
            _wdtInitComplete?.TrySetCanceled();
            _wdtInitComplete = null;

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

        /// <summary>
        /// 初始化 Watchdog Timer 值到 0x84 暫存器
        /// </summary>
        private async Task InitializeWatchdogTimerAsync(CancellationToken token)
        {
            try
            {
                int wdtValue = _configService.CurrentConfig.WatchdogTimerValue;
                _logger.Information($"[WDT Init] Setting WDT timer value = {wdtValue} (×125ms = {wdtValue * 125}ms)");

                await _protocol.SetWatchdogTimerAsync((byte)wdtValue);

                // 等待 10ms 確保寫入完成
                await Task.Delay(10, token);

                // 讀取晶片 ID 並驗證是否與目前選擇的晶片匹配
                if (!await VerifyChipIdAsync(token))
                {
                    _wdtInitComplete?.TrySetResult(false);
                    return;
                }

                // 寫入 GUI 當前非 backdoor 暫存器值到晶片
                await WriteGuiValuesToChipAsync(token);

                // 關閉自動重載 (寫入 0x01 到 0x86)
                if (!HideRegisterDetails)
                    _logger.Information("[WDT Init] Setting auto-reload off (0x86 = 0x01)");
                else
                    _logger.Information("[WDT Init] Setting auto-reload off");
                await _protocol.SetAutoReloadOffAsync(0x01, token);

                _logger.Information("[WDT Init] WDT timer setup complete");
                _wdtInitComplete?.TrySetResult(true);
            }
            catch (OperationCanceledException)
            {
                _logger.Warning("[WDT Init] Initialization cancelled");
                _wdtInitComplete?.TrySetCanceled();
            }
            catch (Exception ex)
            {
                _logger.Error($"[WDT Init] Failed to set WDT timer: {ex.Message}");
                _wdtInitComplete?.TrySetResult(false);
            }
        }

        /// <summary>
        /// 寫入 GUI 當前非 backdoor 暫存器值到晶片（A1 命令）
        /// </summary>
        private async Task WriteGuiValuesToChipAsync(CancellationToken token)
        {
            try
            {
                var callback = GetGuiRegisterValuesCallback;
                if (callback == null)
                {
                    _logger.Debug("[WDT Init] No GUI register values callback set, skipping write");
                    return;
                }

                var result = callback();
                if (result == null)
                {
                    _logger.Debug("[WDT Init] No non-backdoor registers to write, skipping");
                    return;
                }

                var (baseAddress, values) = result.Value;
                if (!HideRegisterDetails)
                    _logger.Information($"[WDT Init] Writing {values.Length} GUI register values to chip via A1 (base=0x{baseAddress:X2})");
                else
                    _logger.Information($"[WDT Init] Writing {values.Length} GUI register values to chip via A1");

                await _protocol.WriteRegistersViaA1Async((byte)baseAddress, values, token);

                await Task.Delay(10, token);
                _logger.Information($"[WDT Init] GUI register values written successfully");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.Warning($"[WDT Init] Failed to write GUI values to chip: {ex.Message}");
                // 不中斷 PGM 進入流程
            }
        }

        /// <summary>
        /// 讀取晶片 ID 並驗證是否與目前選擇的晶片匹配
        /// </summary>
        /// <returns>true = 驗證通過或無法驗證（繼續流程），false = 晶片不匹配（中斷流程）</returns>
        private async Task<bool> VerifyChipIdAsync(CancellationToken token)
        {
            // 取得預期的晶片名稱
            string? expectedChipName = (_strategy as MxxxxSpecificStrategy)?.ChipData?.Name;
            if (string.IsNullOrEmpty(expectedChipName))
            {
                _logger.Warning("[WDT Init] Cannot verify chip ID: no expected chip name available, skipping verification");
                return true;
            }

            _logger.Information($"[WDT Init] Verifying chip ID (expected: {expectedChipName})...");

            string? detectedChipName = await _protocol.ReadChipIdentificationAsync(token);

            if (detectedChipName == null)
            {
                _logger.Warning("[WDT Init] Cannot read chip ID, skipping verification");
                return true;
            }

            _logger.Information($"[WDT Init] Detected chip: {detectedChipName}");

            if (!string.Equals(detectedChipName, expectedChipName, StringComparison.OrdinalIgnoreCase))
            {
                string message = _operationModeService.CurrentMode == OperationMode.UserMode
                    ? "Chip version not matched!\n\nPGM mode has been aborted."
                    : $"Chip version not matched!\n\nExpected: {expectedChipName}\nDetected: {detectedChipName}\n\nPGM mode has been aborted.";
                _logger.Error($"[WDT Init] Chip ID mismatch: expected={expectedChipName}, detected={detectedChipName}");
                await ForceExitAsync(message);
                return false;
            }

            _logger.Information($"[WDT Init] Chip ID verified: {detectedChipName}");
            return true;
        }

        /// <summary>
        /// 統一的看門狗和暫存器輪詢循環
        /// 每個週期: 1) 發送 A4 重置命令 (必須), 2) 讀取暫存器 (可選)
        /// </summary>
        private async Task WatchdogAndRegisterPollingLoop(CancellationToken token)
        {
            try
            {
                // 等待 WDT 初始化完成（取代 Task.Delay(50ms) 的啟發式等待）
                _logger.Information("[PGM Loop] Waiting for WDT initialization...");
                try
                {
                    var initTask = _wdtInitComplete?.Task ?? Task.FromResult(true);
                    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeoutCts.CancelAfter(5000);
                    bool initOk = await initTask.WaitAsync(timeoutCts.Token);

                    if (!initOk)
                        _logger.Warning("[PGM Loop] WDT initialization reported failure, proceeding anyway");
                    else
                        _logger.Information("[PGM Loop] WDT initialization confirmed complete");
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    _logger.Warning("[PGM Loop] WDT init wait timed out (5s), proceeding anyway");
                }

                // 獲取暫存器資訊（在迴圈外部只獲取一次）
                (int baseAddress, int registerCount)? generalInfo = GetGeneralPeripheralInfo();

                if (generalInfo != null)
                {
                    if (!HideRegisterDetails)
                        _logger.Information($"[PGM Loop] General peripheral found: {generalInfo.Value.registerCount} registers from 0x{generalInfo.Value.baseAddress:X2}");
                    else
                        _logger.Information($"[PGM Loop] General peripheral found: {generalInfo.Value.registerCount} registers");
                }
                else
                {
                    _logger.Warning("[PGM Loop] General peripheral not found, register polling will be disabled");
                }

                _logger.Information($"[PGM Loop] STARTED (Dynamic config mode: settings will update on-the-fly)");

                int cycleCount = 0;
                int lastPollInterval = 0;
                bool lastIsVerbose = false;
                bool lastRegisterPollingEnabled = false;

                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        // Gate: block here if burn operation has paused polling
                        await _pollingPause.WaitAsync(token);
                        try
                        {
                            cycleCount++;

                            // ✅ 每個週期動態讀取配置
                            int pollInterval = _configService.CurrentConfig.RegisterPollingIntervalMs;
                            bool isVerbose = _configService.CurrentConfig.IsPgmModeVerbose;
                            bool registerPollingEnabled = RegisterPollingEnabled;

                            // 檢測配置變更並記錄
                            if (cycleCount == 1 ||
                                pollInterval != lastPollInterval ||
                                isVerbose != lastIsVerbose ||
                                registerPollingEnabled != lastRegisterPollingEnabled)
                            {
                                _logger.Information($"[PGM Loop] Config updated - Interval: {pollInterval}ms, Verbose: {isVerbose}, RegPoll: {registerPollingEnabled}");
                                lastPollInterval = pollInterval;
                                lastIsVerbose = isVerbose;
                                lastRegisterPollingEnabled = registerPollingEnabled;
                            }

                            // 原子化: A4 (WDT reset) + A3 (register read) 在同一個鎖定範圍內
                            // 防止 AutoWrite/AutoVerify (A0/A2) 在 A4 和 A3 之間交錯
                            if (registerPollingEnabled && generalInfo != null)
                            {
                                // Atomic: A4 + clear buffer + A3 under single lock
                                try
                                {
                                    int baseAddress = generalInfo.Value.baseAddress;
                                    int registerCount = generalInfo.Value.registerCount;

                                    var data = await _protocol.ResetWdtAndReadRegistersAsync(
                                        (byte)baseAddress, registerCount, token);

                                    if (isVerbose)
                                        _logger.Information($"[PGM Loop] Cycle #{cycleCount}: WDT reset");

                                    if (data != null)
                                    {
                                        await FlashLedgAsync();

                                        ushort crc = CalculateCrc16(data);
                                        RegisterCrcUpdated?.Invoke(this, crc);
                                        RegisterDataUpdated?.Invoke(this, (data, baseAddress));

                                        if (isVerbose && !HideRegisterDetails)
                                            _logger.Information($"[RegPoll] CRC=0x{crc:X4}");
                                    }
                                    else
                                    {
                                        _logger.Error($"[PGM Loop] Cycle #{cycleCount}: Register read timeout (A3 returned null)");
                                        await ForceExitAsync("Register read timeout (A3 command failed). PGM mode has been exited.");
                                        return;
                                    }
                                }
                                catch (OperationCanceledException) { throw; }
                                catch (Exception ex)
                                {
                                    _logger.Warning($"[PGM Loop] Cycle #{cycleCount}: WDT+Read failed: {ex.Message}");
                                    if (await IncrementFailureAsync()) break;
                                }
                            }
                            else
                            {
                                // Atomic: A4 + consume response under single lock
                                try
                                {
                                    await _protocol.ResetWdtAsync(token);

                                    if (isVerbose)
                                        _logger.Information($"[PGM Loop] Cycle #{cycleCount}: WDT reset");
                                }
                                catch (OperationCanceledException) { throw; }
                                catch (Exception ex)
                                {
                                    _logger.Error($"[PGM Loop] Cycle #{cycleCount}: A4 failed: {ex.GetType().Name} - {ex.Message}");
                                    throw;
                                }
                            }

                            // ✅ 使用動態讀取的 pollInterval
                            await Task.Delay(pollInterval, token);
                        }
                        finally
                        {
                            _pollingPause.Release();
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        _logger.Information($"[PGM Loop] Cancelled after {cycleCount} cycles");
                        break;
                    }
                    catch (Exception ex)
                    {
                        _logger.Warning($"[PGM Loop] Cycle #{cycleCount} failed: {ex.Message}");
                        if (await IncrementFailureAsync()) break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.Information("[PGM Loop] Initialization cancelled");
            }
            catch (Exception ex)
            {
                _logger.Error($"[PGM Loop] Unexpected error: {ex.Message}");
            }
            finally
            {
                _logger.Information("[PGM Loop] STOPPED");
            }
        }

        private async Task RegisterPollingLoop(CancellationToken token)
        {
            if (!RegisterPollingEnabled)
            {
                _logger.Information("[RegPoll] Register Polling Task: DISABLED by configuration");
                return;
            }

            _logger.Information("[RegPoll] Register Polling Task: STARTED");
            int pollInterval = _configService.CurrentConfig.RegisterPollingIntervalMs;

            // 獲取標記為 "General" 的周邊資訊
            var generalInfo = GetGeneralPeripheralInfo();
            if (generalInfo == null)
            {
                _logger.Error("[RegPoll] Cannot determine General peripheral info (tag='General' not found), polling aborted");
                return;
            }

            int baseAddress = generalInfo.Value.baseAddress;
            int registerCount = generalInfo.Value.registerCount;

            if (!HideRegisterDetails)
                _logger.Information($"[RegPoll] Polling {registerCount} registers starting from base address 0x{baseAddress:X2}");
            else
                _logger.Information($"[RegPoll] Polling {registerCount} registers");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        // 讀取 General 周邊的所有暫存器（從 baseAddress 開始）
                        var data = await _protocol.ReadMultipleBytesAsync((byte)baseAddress, registerCount, token);

                        if (data == null)
                        {
                            _logger.Error("[RegPoll] Register read timeout (A3 returned null)");
                            await ForceExitAsync("Register read timeout (A3 command failed). PGM mode has been exited.");
                            return;
                        }

                        if (data.Length == registerCount)
                        {
                            await FlashLedgAsync();

                            // 計算 CRC-16 (Modbus)
                            ushort crc = CalculateCrc16(data);
                            RegisterCrcUpdated?.Invoke(this, crc);
                            RegisterDataUpdated?.Invoke(this, (data, baseAddress));

                            if (_configService.CurrentConfig.IsPgmModeVerbose && !HideRegisterDetails)
                                _logger.Debug($"[RegPoll] CRC=0x{crc:X4} from {registerCount} bytes @ 0x{baseAddress:X2}-0x{baseAddress + registerCount - 1:X2}");
                        }
                        else
                        {
                            _logger.Warning($"[RegPoll] Invalid data received: Expected {registerCount} bytes, got {data.Length}");
                        }

                        await Task.Delay(pollInterval, token);
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        _logger.Warning($"[RegPoll] Polling error: {ex.Message}");
                        if (await IncrementFailureAsync()) break;
                    }
                }
            }
            finally
            {
                _logger.Information("[RegPoll] Register Polling Task: STOPPED");
            }
        }

        /// <summary>
        /// 計算暫存器資料的 CRC-16-CCITT（委派至 CrcHelper）
        /// </summary>
        private ushort CalculateCrc16(byte[] data) => Helpers.CrcHelper.CalculateCrc16(data);

        private async Task RpmPollingLoop(CancellationToken token)
        {
            _logger.Information("RPM Polling Task: STARTED (Dynamic config mode: RPM Ratio will update on-the-fly)");
            double lastRpmRatio = 0;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        if (_strategy == null) break;

                        // ✅ 每個週期動態更新 RPM Ratio
                        double currentRpmRatio = _configService.CurrentConfig.RpmRatio;
                        if (Math.Abs(currentRpmRatio - lastRpmRatio) > 0.001)
                        {
                            if (_strategy is MxxxxSpecificStrategy specificStrategy)
                            {
                                specificStrategy.SetRpmRatio(currentRpmRatio);
                                _logger.Information($"[RPM Loop] RPM Ratio updated on-the-fly: {currentRpmRatio}");
                            }
                            lastRpmRatio = currentRpmRatio;
                        }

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

                        // 通知 UI 更新 RPM 顯示
                        RpmUpdated?.Invoke(this, rpm);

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

        private async Task PowerUpAsync()
        {
            _logger.Information("[Power] EN_PWR high → EN_HV high");
            if (!await _gpioTestViewModel.SetPinValueByTagAsync("EN_PWR", true))
                _logger.Warning("[Power] EN_PWR pin not found in GPIO config");
            if (!await _gpioTestViewModel.SetPinValueByTagAsync("EN_HV", true))
                _logger.Warning("[Power] EN_HV pin not found in GPIO config");
        }

        private async Task PowerDownAsync()
        {
            _logger.Information("[Power] EN_PWR low → EN_HV low");
            if (!await _gpioTestViewModel.SetPinValueByTagAsync("EN_PWR", false))
                _logger.Warning("[Power] EN_PWR pin not found in GPIO config");
            if (!await _gpioTestViewModel.SetPinValueByTagAsync("EN_HV", false))
                _logger.Warning("[Power] EN_HV pin not found in GPIO config");
        }

        private async Task ForceExitAsync(string message)
        {
            _logger.Error($"FORCE EXIT: {message}");

            _cts?.Cancel();
            _currentMode = MxxxxOperationMode.Offline;

            try
            {
                await _protocol.ExitModeAndInitPwmAsync();
            }
            catch { }

            // Power down: EN_PWR low → EN_HV low
            try
            {
                await PowerDownAsync();
            }
            catch { }

            // 必須在 UI 執行緒上觸發事件和顯示 MessageBox
            _ = System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            {
                ModeChanged?.Invoke(this, _currentMode);
                CustomMessageBox.Show(message, "MXXXX System Alert", MsgBoxButton.OK, MsgBoxImage.Warning);
            });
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
