# MXXXX Programming Button Flow

完整記錄當使用者在 MXXXX View 中按下 "Enter Programming" 按鈕時的執行流程。

## 目錄

- [流程概覽](#流程概覽)
- [詳細流程](#詳細流程)
- [關鍵參數](#關鍵參數)
- [背景任務](#背景任務)
- [程式碼位置](#程式碼位置)

---

## 流程概覽

```
User Click → MxxxxViewModel → MxxxxOperationService → Strategy → Protocol → Hardware
                    ↓                    ↓
                UI Update         Spawn Background Tasks:
                                  1. WDT Initialization
                                  2. A4 Reset Loop (500ms)
                                  3. Register Polling (500ms, optional)
```

---

## 詳細流程

### 1. UI 層：按鈕點擊

**檔案**: `ViewModels/Families/MxxxxViewModel.cs`

```csharp
// Line ~193-196
[RelayCommand(CanExecute = nameof(CanEnterMxxxxProgramming))]
private Task EnterMxxxxProgramming() => HandleModeSwitchAsync(MxxxxOperationMode.Programming);

private bool CanEnterMxxxxProgramming() => !IsMxxxxOpSwitching && MxxxxOpMode != MxxxxOperationMode.Programming;
```

**流程**:
1. 使用者點擊 "Enter Programming" 按鈕
2. 檢查 `CanEnterMxxxxProgramming()`:
   - `IsMxxxxOpSwitching == false` (沒有正在切換)
   - `MxxxxOpMode != Programming` (不是已經在 Programming 模式)
3. 如果條件滿足，執行 `HandleModeSwitchAsync(MxxxxOperationMode.Programming)`

---

### 2. ViewModel 層：模式切換處理

**檔案**: `ViewModels/Families/MxxxxViewModel.cs`

```csharp
// Line ~208-221
private async Task HandleModeSwitchAsync(MxxxxOperationMode targetMode)
{
    IsMxxxxOpSwitching = true;  // 禁用所有模式按鈕
    UpdateModeCommands();
    try
    {
        await _mxxxOpService.SetModeAsync(targetMode);  // 委託給 Service 層
    }
    finally
    {
        IsMxxxxOpSwitching = false;  // 重新啟用按鈕
        UpdateModeCommands();
    }
}
```

**關鍵行為**:
- 設定 `IsMxxxxOpSwitching = true` 防止重複點擊
- 更新所有模式命令的 `CanExecute` 狀態（禁用按鈕）
- 調用 `MxxxxOperationService.SetModeAsync()` 執行實際切換
- 無論成功或失敗，最後都會恢復按鈕狀態

---

### 3. Service 層：狀態機控制

**檔案**: `Services/Hardware/MxxxxOperationService.cs`

```csharp
// Line ~132-176
public async Task<bool> SetModeAsync(MxxxxOperationMode targetMode)
{
    if (_currentMode == targetMode || _isSwitching) return false;

    _isSwitching = true;
    _logger.Information($"Switching MXXXX mode: {_currentMode} -> {targetMode}");

    try
    {
        // Step 1: 停止當前所有背景任務
        StopAllTasks();

        // Step 2: 執行硬體模式切換
        if (targetMode == MxxxxOperationMode.Offline)
        {
            await _protocol.ExitModeAndInitPwmAsync();
        }
        else if (_currentMode == MxxxxOperationMode.Offline)
        {
            // 從 Offline 進入 Programming/Online 需要發送 Pattern
            if (_strategy == null) throw new InvalidOperationException("Strategy not set.");
            await _strategy.ExecuteProgrammingPatternAsync();  // → 執行 PGM 進入序列
        }

        // Step 3: 更新內部狀態
        _currentMode = targetMode;
        _failureCount = 0;

        // Step 4: 啟動新模式的背景任務
        StartModeTasks(targetMode);

        // Step 5: 通知 UI 更新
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
```

**關鍵步驟**:

#### Step 1: 停止現有任務
```csharp
// Line ~202-214
private void StopAllTasks()
{
    if (_cts != null)
    {
        _logger.Information("Stopping all MXXXX background tasks...");
        _cts.Cancel();        // 取消所有背景任務
        _cts.Dispose();
        _cts = null;
    }

    CloseLogging();          // 關閉 CSV 日誌檔案
    _onlineStopwatch.Stop(); // 停止計時器
}
```

#### Step 2: 執行硬體切換
- 如果從 `Offline` 模式進入 `Programming` 模式，需要先執行 `ExecuteProgrammingPatternAsync()`
- 這會發送 `pgm:` 命令到硬體

#### Step 4: 啟動新模式任務
```csharp
// Line ~178-200
private void StartModeTasks(MxxxxOperationMode mode)
{
    _cts = new CancellationTokenSource();
    var token = _cts.Token;

    switch (mode)
    {
        case MxxxxOperationMode.Programming:
            // 初始化 WDT Timer（寫入 0x84 暫存器）
            _ = Task.Run(async () => await InitializeWatchdogTimerAsync(token), token);

            // 啟動統一的看門狗和暫存器輪詢循環
            _ = Task.Run(() => WatchdogAndRegisterPollingLoop(token), token);
            break;

        case MxxxxOperationMode.Online:
            InitializeLogging();
            _onlineStopwatch.Restart();
            _ = _plotService.ShowPlotWindowAsync();
            _ = _plotService.ClearAllDataAsync();
            _ = _plotService.AddSignalAsync("RPM", false);
            _ = Task.Run(() => RpmPollingLoop(token), token);
            break;
    }
}
```

---

### 4. Strategy 層：晶片特定參數

**檔案**: `Services/Hardware/MxxxxSpecificStrategy.cs`

```csharp
public async Task ExecuteProgrammingPatternAsync()
{
    // 從 ChipData 的 PgmOptions 取得參數
    var pgmOptions = _chipData.PgmOptions ?? new PgmOptions();

    // 轉換 Pattern 字串為數字
    int modeInt = pgmOptions.Pattern.ToLower() switch
    {
        "legacy" => 0,
        "modern" => 1,
        "cascade" => 2,
        _ => 1
    };

    // 調用協議層發送 PGM 命令
    bool success = await _protocol.EnterProgrammingModeAsync(
        mode: modeInt,
        baud: (uint)pgmOptions.BaudRate,
        high: pgmOptions.HighTimeMs,
        low: pgmOptions.LowTimeMs,
        retry: pgmOptions.RetryCount,
        to: pgmOptions.RxTimeout,
        freq: (uint)pgmOptions.PwmFreqHz,
        duty: pgmOptions.PwmDutyPercent,
        dur: pgmOptions.PwmDurationMs,
        exit: pgmOptions.ExitOnError
    );

    if (!success)
    {
        throw new InvalidOperationException("Failed to enter programming mode (NACK received)");
    }
}
```

**參數來源**:
- 從 `appsettings.json` 中的 `MxxxxConfiguration` 載入
- 可在 `ProgrammingModeWindow` 中調整

---

### 5. Protocol 層：硬體命令發送

**檔案**: `Services/Hardware/MxxxxProtocolService.cs`

```csharp
// Line ~64-91
public async Task<bool> EnterProgrammingModeAsync(
    int mode, uint baud, int high, int low, int retry,
    int to, uint freq, int duty, int dur, int exit,
    CancellationToken cancellationToken = default)
{
    await _lock.WaitAsync(cancellationToken);
    try
    {
        // 轉換模式數字為字串（僅用於日誌）
        string modeStr = mode switch
        {
            0 => "legacy",
            1 => "modern",
            2 => "cascade",
            _ => "modern"
        };

        // 組合命令字串
        string cmd = $"pgm:{mode}:{baud}:{high}:{low}:{retry}:{to}:{freq}:{duty}:{dur}:{exit}";
        // 範例: "pgm:1:9600:1:20:3:1000:1000:5:100:0"

        // 發送命令到硬體（透過 Transport 層）
        string fullCommand = $"M8XXX:{cmd}\n";
        await _transport.SendCommandAsync(fullCommand, cancellationToken);

        // 等待硬體回應
        string response = await _transport.ReceiveResponseAsync(cancellationToken);

        // 檢查是否成功
        bool success = response.Trim().Equals("ACK", StringComparison.OrdinalIgnoreCase);

        _logger.Information($"MXXXX PGM Entry Pattern: {modeStr.ToUpper()} ({mode}), Response: {response} ({(success ? "Success" : "Failure")})");

        return success;
    }
    finally
    {
        _lock.Release();
    }
}
```

**命令格式**:
- **完整命令**: `M8XXX:pgm:1:9600:1:20:3:1000:1000:5:100:0\n`
- **硬體回應**: `ACK` (成功) 或 `NACK` (失敗)

---

### 6. Transport 層：USB HID 通訊

**檔案**: `Services/Hardware/UsbHidTransport.cs`

```csharp
public async Task SendCommandAsync(string command, bool silent, CancellationToken cancellationToken)
{
    // 將命令字串轉換為 HID Report
    byte[] report = BuildHidReport(command);

    // 透過 USB HID 發送
    await _hidDevice.WriteAsync(report, cancellationToken);
}

public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken)
{
    // 等待硬體回應（HID Report）
    byte[] report = await _hidReportParser.WaitForCommandAsync(timeout: 1000);

    // 解析回應字串
    return ParseResponse(report);
}
```

---

## 背景任務

進入 Programming 模式後，會啟動兩個背景任務：

### Task A: WDT Timer 初始化

**檔案**: `Services/Hardware/MxxxxOperationService.cs` (Line ~218-241)

```csharp
private async Task InitializeWatchdogTimerAsync(CancellationToken token)
{
    try
    {
        // 從配置讀取 WDT 值（預設: 10）
        int wdtValue = _configService.CurrentConfig.WatchdogTimerValue;
        _logger.Information($"[WDT Init] Setting WDT timer value = {wdtValue} (×125ms = {wdtValue * 125}ms)");

        // 使用 A0 命令寫入 0x84 暫存器
        // 命令格式: "UART:setb:3\nA084{value:X2}\n"
        await _protocol.SetWatchdogTimerAsync((byte)wdtValue);

        // 等待寫入完成
        await Task.Delay(10, token);

        _logger.Information("[WDT Init] WDT timer setup complete");
    }
    catch (Exception ex)
    {
        _logger.Error($"[WDT Init] Failed to set WDT timer: {ex.Message}");
    }
}
```

**執行時機**: 僅在進入 Programming 模式時執行一次

**功能**:
- 將 Watchdog Timer 值寫入 0x84 暫存器
- 預設值: 10 (10 × 125ms = 1250ms)
- 使用 A0 命令: `A084{value:X2}`

---

### Task B: 看門狗和暫存器輪詢循環

**檔案**: `Services/Hardware/MxxxxOperationService.cs` (Line ~247-387)

```csharp
private async Task WatchdogAndRegisterPollingLoop(CancellationToken token)
{
    // 等待 WDT 初始化完成
    await Task.Delay(50, token);

    // 讀取配置
    int pollInterval = _configService.CurrentConfig.RegisterPollingIntervalMs;  // 預設: 500ms
    bool isVerbose = _configService.CurrentConfig.IsWdtVerbose;
    bool registerPollingEnabled = RegisterPollingEnabled;

    // 取得暫存器資訊（如果啟用輪詢）
    (int baseAddress, int registerCount)? generalInfo = null;
    if (registerPollingEnabled)
    {
        generalInfo = GetGeneralPeripheralInfo();  // 尋找 tag="General" 的周邊
        if (generalInfo == null)
        {
            _logger.Warning("[PGM Loop] Register polling enabled but General peripheral not found");
            registerPollingEnabled = false;
        }
    }

    _logger.Information($"[PGM Loop] STARTED (Interval: {pollInterval}ms, WDT Verbose: {isVerbose})");

    int cycleCount = 0;

    while (!token.IsCancellationRequested)
    {
        cycleCount++;

        try
        {
            // ========== Step 1: 發送 A4 看門狗重置命令 (必須執行) ==========
            await _protocol.SendRawUartByteAsync(0xA4, token, silent: !isVerbose);

            if (isVerbose)
            {
                _logger.Information($"[PGM Loop] Cycle #{cycleCount}: A4 reset sent at {DateTime.Now:HH:mm:ss.fff}");
            }

            // 延遲 10ms 讓 A4 命令完成
            await Task.Delay(10, token);

            // 清除 UART RX 緩衝區（避免讀取舊資料）
            _protocol.ClearUartRxBuffer();

            // ========== Step 2: 讀取暫存器 (可選) ==========
            if (registerPollingEnabled && generalInfo != null)
            {
                int baseAddress = generalInfo.Value.baseAddress;
                int registerCount = generalInfo.Value.registerCount;

                // 使用 A3 命令讀取多個暫存器
                var data = await _protocol.ReadMultipleBytesAsync((byte)baseAddress, registerCount);

                if (data != null)
                {
                    // 計算 CRC-16 (Modbus)
                    ushort crc = CalculateCrc16(data);

                    // 觸發事件，更新 UI
                    RegisterCrcUpdated?.Invoke(this, crc);

                    _logger.Information($"[PGM Loop] Cycle #{cycleCount}: Register read complete, CRC=0x{crc:X4}");
                }
            }

            // 等待下一個週期
            await Task.Delay(pollInterval, token);
        }
        catch (OperationCanceledException)
        {
            break;
        }
        catch (Exception ex)
        {
            _logger.Warning($"[PGM Loop] Cycle #{cycleCount} failed: {ex.Message}");

            // 累積失敗次數，超過 3 次則強制退出
            if (await IncrementFailureAsync()) break;
        }
    }

    _logger.Information("[PGM Loop] STOPPED");
}
```

**執行週期**: 每 500ms 一次（可設定）

**每個週期執行**:

1. **A4 重置命令** (必須):
   - 發送 `A4` 命令到硬體
   - 重置看門狗計時器，防止系統重啟
   - 命令格式: `UART:setb:1\nA4\n`

2. **暫存器讀取** (可選):
   - 如果 `RegisterPollingEnabled == true`
   - 讀取 "General" 周邊的所有暫存器
   - 使用 A3 命令: `UART:setb:3\nA3{addr:X2}{count:X2}\n`
   - 計算 CRC-16 並更新到 UI

3. **錯誤處理**:
   - 連續失敗 3 次 → 強制退出 Programming 模式
   - 顯示錯誤訊息給使用者

---

### CRC-16 計算

**檔案**: `Services/Hardware/MxxxxOperationService.cs` (Line ~454-469)

```csharp
private ushort CalculateCrc16(byte[] data)
{
    ushort crc = 0xFFFF;
    foreach (byte b in data)
    {
        crc ^= b;
        for (int i = 0; i < 8; i++)
        {
            if ((crc & 0x0001) != 0)
                crc = (ushort)((crc >> 1) ^ 0xA001);
            else
                crc >>= 1;
        }
    }
    return crc;
}
```

**用途**:
- 計算暫存器資料的完整性校驗碼
- 使用 Modbus CRC-16 標準
- 顯示在 `ProgrammingModeWindow` 的 UI 上

---

## 關鍵參數

### PGM 命令參數（預設值）

| 參數 | 預設值 | 說明 | 來源 |
|-----|-------|------|------|
| **Pattern** | `modern` | 模式選擇（legacy/modern/cascade） | `appsettings.json` |
| **Baud** | `9600` | UART 鮑率 | `appsettings.json` |
| **High** | `1` ms | 高電平時間 | `appsettings.json` |
| **Low** | `20` ms | 低電平時間 | `appsettings.json` |
| **Retry** | `3` | 重試次數 | `appsettings.json` |
| **Timeout** | `1000` ms | 接收超時 | `appsettings.json` |
| **PWM Freq** | `1000` Hz | PWM 頻率 | `appsettings.json` |
| **PWM Duty** | `5` % | PWM 佔空比 | `appsettings.json` |
| **PWM Duration** | `100` ms | PWM 持續時間 | `appsettings.json` |
| **ExitOnError** | `0` | 錯誤時是否退出 | `appsettings.json` |

### WDT 和輪詢參數（預設值）

| 參數 | 預設值 | 說明 | 來源 |
|-----|-------|------|------|
| **WatchdogTimerValue** | `10` | 看門狗計時器值（×125ms = 1250ms） | `appsettings.json` |
| **WdtIntervalMs** | `500` ms | A4 重置命令發送間隔 | `appsettings.json` |
| **IsWdtVerbose** | `true` | 是否記錄詳細 A4 日誌 | `appsettings.json` |
| **RegisterPollingEnabled** | `true` | 是否啟用暫存器輪詢 | `appsettings.json` |
| **RegisterPollingIntervalMs** | `500` ms | 暫存器讀取間隔 | `appsettings.json` |

---

## UI 更新流程

### 事件傳播

```
MxxxxOperationService.ModeChanged 事件
         ↓
MxxxxViewModel 接收事件
         ↓
更新屬性:
  - MxxxxOpMode = Programming
  - MxxxxOpStatusColor = "#FFD700" (金色)
         ↓
更新命令狀態:
  - EnterMxxxxProgrammingCommand: CanExecute = false (禁用)
  - EnterMxxxxOnlineCommand: CanExecute = true (啟用)
  - OfflineMxxxxModeCommand: CanExecute = true (啟用)
         ↓
UI 自動更新:
  - 狀態列顯示 "Programming Mode" (金色)
  - 按鈕狀態更新
```

### CRC 更新

```
MxxxxOperationService.RegisterCrcUpdated 事件
         ↓
ProgrammingModeViewModel 接收事件
         ↓
更新屬性:
  - RegisterCrc = crc 值
         ↓
UI 顯示:
  - ProgrammingModeWindow 顯示 CRC 值 (16 進位)
```

---

## 程式碼位置

### 主要檔案

| 檔案 | 行數 | 功能 |
|-----|------|------|
| `ViewModels/Families/MxxxxViewModel.cs` | 193-229 | 按鈕命令和模式切換 |
| `Services/Hardware/MxxxxOperationService.cs` | 132-200 | 狀態機和任務管理 |
| `Services/Hardware/MxxxxOperationService.cs` | 218-241 | WDT 初始化 |
| `Services/Hardware/MxxxxOperationService.cs` | 247-387 | 看門狗和暫存器輪詢循環 |
| `Services/Hardware/MxxxxProtocolService.cs` | 64-91 | PGM 命令發送 |
| `Services/Hardware/MxxxxProtocolService.cs` | 456-481 | WDT Timer 設置 |
| `Services/Hardware/MxxxxProtocolService.cs` | 136-186 | 讀取多個暫存器 (A3) |
| `Services/Hardware/MxxxxProtocolService.cs` | 541-552 | 發送原始 UART 位元組 (A4) |
| `Services/Hardware/MxxxxSpecificStrategy.cs` | - | 晶片特定參數處理 |
| `ViewModels/ProgrammingModeViewModel.cs` | 69-89 | PGM 視窗 UI 邏輯 |

### 相關介面

| 介面 | 檔案 | 說明 |
|-----|------|------|
| `IMxxxxOperationService` | `Services/Interfaces/IMxxxxOperationService.cs` | 操作服務介面 |
| `IMxxxxProtocolService` | `Services/Interfaces/IMxxxxProtocolService.cs` | 協議服務介面 |
| `IMxxxxSpecificStrategy` | `Services/Interfaces/IMxxxxSpecificStrategy.cs` | 策略介面 |
| `ITransportLayer` | `Services/Interfaces/ITransportLayer.cs` | 傳輸層介面 |

---

## 錯誤處理

### 硬體通訊失敗

```csharp
// Line ~166-170 in MxxxxOperationService.cs
catch (Exception ex)
{
    _logger.Error($"Failed to switch MXXXX mode: {ex.Message}");
    await ForceExitAsync("Hardware communication failure during mode switch.");
    return false;
}
```

**行為**:
- 記錄錯誤日誌
- 強制退出到 Offline 模式
- 發送 `A5` 命令和 PWM 初始化
- 顯示錯誤訊息給使用者

### 連續失敗處理

```csharp
// Line ~517-526 in MxxxxOperationService.cs
private async Task<bool> IncrementFailureAsync()
{
    _failureCount++;
    if (_failureCount >= MaxFailures)  // MaxFailures = 3
    {
        await ForceExitAsync("Communication lost (No Data response after 3 attempts).");
        return true;
    }
    return false;
}
```

**行為**:
- 連續失敗 3 次（A4 或暫存器讀取）
- 自動強制退出 Programming 模式
- 通知使用者通訊中斷

---

## 相關文件

- [MXXXX API 參考](MXXXX_API_REFERENCE.md) - A0-A9 命令詳細說明
- [MXXXX 實作計畫](MXXXX_IMPLEMENTATION_PLAN_COMPLETE.md) - 完整實作架構
- [UART over HID 流程](../USB_HID自動偵測與讀寫流程.md) - USB HID 通訊詳解
- [死鎖修復](DEADLOCK_FIX_SENDRAWUARTBYTEASYNC.md) - SendRawUartByteAsync 重複鎖定問題

---

**最後更新**: 2026-02-06
**維護者**: 開發團隊
