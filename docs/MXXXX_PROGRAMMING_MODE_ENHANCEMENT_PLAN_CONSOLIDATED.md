# MXXXX Programming Mode Enhancement Plan (Consolidated - Final)

## Change Summary

This plan consolidates all corrections and updates:
- ✅ Configuration includes ALL ProgrammingModeUserControl parameters EXCEPT pattern and cascadable
- ✅ `RegisterPollingLoop` searches peripherals by `tag: "General"` (NOT by name)
- ✅ `RegisterPollingLoop` reads ALL registers from General peripheral dynamically (verified counts)
- ✅ Watchdog timer setup: Write 0x84 → 10ms delay → A4 confirmation → periodic A4 loop
- ✅ RPM ratio scaling with configurable multiplier
- ✅ Register CRC-16 checksum monitoring with UI display

---

## Overview

Create `configuration/mxxxxConfiguration.json` as embedded resource containing ALL ProgrammingModeUserControl parameters EXCEPT "Pattern" and "Enable Cascade" (which remain chip-specific in MXXXX.json pgmOptions). Implement watchdog timer setup, RPM ratio scaling, and register polling with CRC.

---

## Phase 1: Configuration Structure

### 1.1 Create `configuration/mxxxxConfiguration.json` (NEW EMBEDDED RESOURCE)

**File**: `configuration/mxxxxConfiguration.json`

**Content** (based on ProgrammingModeUserControl.xaml lines 100-232):
```json
{
  "baudRate": 115200,
  "exitOnError": 0,
  "highTimeMs": 100,
  "lowTimeMs": 100,
  "retryCount": 3,
  "rxTimeout": 1000,
  "pwmFreqHz": 1000,
  "pwmDutyPercent": 50,
  "pwmDurationMs": 1000,
  "wdtIntervalMs": 500,
  "isWdtVerbose": true,
  "watchdogTimerValue": 10,
  "rpmRatio": 1.0,
  "registerPollingEnabled": true,
  "registerPollingIntervalMs": 1000
}
```

**Parameters from UI**:
- `baudRate` ← PgmBaud (line 126)
- `exitOnError` ← PgmExitOnError (line 142)
- `highTimeMs` ← PgmHigh (line 156)
- `lowTimeMs` ← PgmLow (line 163)
- `retryCount` ← PgmRetry (line 174)
- `rxTimeout` ← PgmTimeout (line 181)
- `pwmFreqHz` ← PgmFreq (line 192)
- `pwmDutyPercent` ← PgmDuty (line 199)
- `pwmDurationMs` ← PgmDur (line 210)
- `wdtIntervalMs` ← WdtIntervalMs (line 224)
- `isWdtVerbose` ← IsWdtVerbose (line 229)

**NEW parameters (not in current UI)**:
- `watchdogTimerValue` - Timer value in units of 125ms (for 0x84 register)
- `rpmRatio` - RPM scaling factor (default 1.0)
- `registerPollingEnabled` - Enable/disable register polling loop
- `registerPollingIntervalMs` - Polling interval for CRC calculation

**Excluded (remain in MXXXX.json pgmOptions)**:
- `pattern` ← PgmPattern (line 106) - Chip-specific
- `cascadable` ← PgmCascadable (line 136) - Chip-specific

### 1.2 Create `Models/MxxxxConfiguration.cs` (NEW)

**File**: `Models/MxxxxConfiguration.cs`

```csharp
namespace GmtTestTool.Models
{
    /// <summary>
    /// MXXXX 系列晶片的通用編程模式配置參數
    /// </summary>
    public class MxxxxConfiguration
    {
        // ==================== 現有 UI 參數 ====================

        /// <summary>
        /// UART 鮑率 (預設: 115200)
        /// </summary>
        public int BaudRate { get; set; } = 115200;

        /// <summary>
        /// 錯誤時退出 (0=否, 1=是)
        /// </summary>
        public int ExitOnError { get; set; } = 0;

        /// <summary>
        /// 高電平時間 (毫秒)
        /// </summary>
        public int HighTimeMs { get; set; } = 100;

        /// <summary>
        /// 低電平時間 (毫秒)
        /// </summary>
        public int LowTimeMs { get; set; } = 100;

        /// <summary>
        /// 重試次數
        /// </summary>
        public int RetryCount { get; set; } = 3;

        /// <summary>
        /// 接收超時 (毫秒)
        /// </summary>
        public int RxTimeout { get; set; } = 1000;

        /// <summary>
        /// PWM 頻率 (Hz)
        /// </summary>
        public int PwmFreqHz { get; set; } = 1000;

        /// <summary>
        /// PWM 佔空比 (%)
        /// </summary>
        public int PwmDutyPercent { get; set; } = 50;

        /// <summary>
        /// PWM 持續時間 (毫秒)
        /// </summary>
        public int PwmDurationMs { get; set; } = 1000;

        /// <summary>
        /// Watchdog 重置間隔 (毫秒)
        /// </summary>
        public int WdtIntervalMs { get; set; } = 500;

        /// <summary>
        /// Watchdog 詳細日誌
        /// </summary>
        public bool IsWdtVerbose { get; set; } = true;

        // ==================== 新增參數 ====================

        /// <summary>
        /// Watchdog Timer 值 (單位: 125ms, 寫入 0x84 暫存器)
        /// 預設值 10 = 1250ms
        /// </summary>
        public int WatchdogTimerValue { get; set; } = 10;

        /// <summary>
        /// RPM 比例係數 (最終 RPM = 原始 RPM × 比例)
        /// </summary>
        public double RpmRatio { get; set; } = 1.0;

        /// <summary>
        /// 啟用暫存器輪詢
        /// </summary>
        public bool RegisterPollingEnabled { get; set; } = true;

        /// <summary>
        /// 暫存器輪詢間隔 (毫秒, 用於 CRC 計算)
        /// </summary>
        public int RegisterPollingIntervalMs { get; set; } = 1000;
    }
}
```

### 1.3 Create `Services/Infrastructure/MxxxxConfigService.cs` (NEW)

**File**: `Services/Infrastructure/MxxxxConfigService.cs`

```csharp
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// MXXXX 配置服務介面
    /// </summary>
    public interface IMxxxxConfigService : IConfigService<MxxxxConfiguration>
    {
    }

    /// <summary>
    /// MXXXX 配置服務實作 (遵循 OPT-6 架構)
    /// </summary>
    public class MxxxxConfigService : BaseConfigService<MxxxxConfiguration>, IMxxxxConfigService
    {
        private const string EmbeddedResourcePath = "GmtTestTool.configuration.mxxxxConfiguration.json";
        private readonly ILogger _logger;

        public MxxxxConfigService(IConfigurationManager configurationManager, ILogger logger)
            : base(configurationManager, logger)
        {
            _logger = logger;
        }

        protected override string SectionName => "mxxxx";

        /// <summary>
        /// 載入配置 (優先從嵌入式資源載入)
        /// </summary>
        public override async Task<MxxxxConfiguration> LoadAsync()
        {
            // 1. 嘗試從 appsettings.json 載入 (OPT-6 統一配置)
            var config = await base.LoadAsync();

            // 2. 如果 appsettings.json 中沒有 mxxxx section, 從嵌入式資源載入
            if (config.BaudRate == default && config.WdtIntervalMs == default)
            {
                _logger.Information("[MxxxxConfig] Loading from embedded resource: configuration/mxxxxConfiguration.json");
                config = await LoadFromEmbeddedResourceAsync();
            }

            // 3. 允許使用者覆蓋 (檔案系統優先)
            var userConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuration", "mxxxxConfiguration.json");
            if (File.Exists(userConfigPath))
            {
                _logger.Information($"[MxxxxConfig] Loading user override from: {userConfigPath}");
                var userConfig = await LoadFromFileAsync(userConfigPath);
                config = userConfig;
            }

            return config;
        }

        /// <summary>
        /// 從嵌入式資源載入配置
        /// </summary>
        private async Task<MxxxxConfiguration> LoadFromEmbeddedResourceAsync()
        {
            var assembly = typeof(MxxxxConfigService).Assembly;
            using var stream = assembly.GetManifestResourceStream(EmbeddedResourcePath);

            if (stream == null)
            {
                _logger.Warning($"[MxxxxConfig] Embedded resource not found: {EmbeddedResourcePath}");
                return new MxxxxConfiguration();
            }

            using var reader = new StreamReader(stream);
            var json = await reader.ReadToEndAsync();
            var config = JsonSerializer.Deserialize<MxxxxConfiguration>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return config ?? new MxxxxConfiguration();
        }

        /// <summary>
        /// 從檔案系統載入配置
        /// </summary>
        private async Task<MxxxxConfiguration> LoadFromFileAsync(string path)
        {
            var json = await File.ReadAllTextAsync(path);
            var config = JsonSerializer.Deserialize<MxxxxConfiguration>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return config ?? new MxxxxConfiguration();
        }
    }
}
```

### 1.4 NO CHANGES to `chips/MXXXX.json`

Keep pgmOptions as-is:
```json
"pgmOptions": {
  "pattern": "legacy",  // Chip-specific, stays here
  "cascadable": false   // Chip-specific, stays here
}
```

### 1.5 Update `GmtTestTool.csproj`

**File**: `GmtTestTool.csproj`

Add embedded resource entry:
```xml
<ItemGroup>
  <EmbeddedResource Include="configuration\mxxxxConfiguration.json" />
</ItemGroup>
```

### 1.6 Register Service in `ServiceCollectionExtensions.cs`

**File**: `Services/Infrastructure/ServiceCollectionExtensions.cs`

Add to `AddApplicationServices()` method:
```csharp
// MXXXX Configuration Service (OPT-6)
services.AddSingleton<IMxxxxConfigService, MxxxxConfigService>();
```

---

## Phase 2: UI Enhancement

### 2.1 Add 2 Rows to `Views/ProgrammingModeUserControl.xaml`

**Location**: After line 232 (before `</StackPanel>`)

**Row 7: Watchdog Timer Value & RPM Ratio**
```xml
<!--  Row 7: WDT Timer Value & RPM Ratio  -->
<UniformGrid Columns="2">
    <DockPanel Margin="5,3">
        <TextBlock
            DockPanel.Dock="Left"
            FontWeight="Bold"
            Foreground="DarkRed"
            Style="{StaticResource LabelStyle}"
            Text="WDT Timer (×125ms):"
            ToolTip="Watchdog timer value written to 0x84. Unit: 125ms. Value 10 = 1250ms" />
        <TextBox
            helpers:TextBoxBehavior.UpdateSourceOnEnterOrTab="True"
            Text="{Binding WatchdogTimerValue}" />
    </DockPanel>
    <DockPanel Margin="5,3">
        <TextBlock
            DockPanel.Dock="Left"
            Style="{StaticResource LabelStyle}"
            Text="RPM Ratio:"
            ToolTip="RPM scaling factor. Final RPM = Raw RPM × Ratio" />
        <TextBox
            helpers:TextBoxBehavior.UpdateSourceOnEnterOrTab="True"
            Text="{Binding RpmRatio}" />
    </DockPanel>
</UniformGrid>
```

**Row 8: Register Polling Enable & CRC Display**
```xml
<!--  Row 8: Register Polling Controls  -->
<UniformGrid Columns="2">
    <CheckBox
        Margin="113,5,5,5"
        VerticalAlignment="Center"
        Content="Enable Register Polling"
        IsChecked="{Binding RegisterPollingEnabled}"
        ToolTip="Enable continuous register monitoring with CRC calculation" />
    <DockPanel Margin="5,3">
        <TextBlock
            DockPanel.Dock="Left"
            Style="{StaticResource LabelStyle}"
            Text="Register CRC:" />
        <TextBlock
            VerticalAlignment="Center"
            FontFamily="Consolas"
            FontWeight="Bold"
            Foreground="DarkBlue"
            Text="{Binding RegisterCrc, StringFormat='0x{0:X4}'}"
            ToolTip="CRC-16 checksum of all General peripheral registers" />
    </DockPanel>
</UniformGrid>
```

### 2.2 Update `ViewModels/ProgrammingModeViewModel.cs`

**Changes**:

#### 2.2.1 Add Dependency Injection

```csharp
private readonly IMxxxxConfigService _mxxxxConfigService;
private readonly IMxxxxOperationService? _mxxxxOperationService;

public ProgrammingModeViewModel(
    IMxxxxProtocolService mxxxxService,
    ILogger logger,
    IMxxxxConfigService mxxxxConfigService,
    IMxxxxOperationService? mxxxxOperationService = null)
{
    _mxxxxService = mxxxxService;
    _logger = logger;
    _mxxxxConfigService = mxxxxConfigService;
    _mxxxxOperationService = mxxxOperationService;

    LoadConfigurationAsync();

    // Subscribe to CRC updates
    if (_mxxxxOperationService != null)
    {
        _mxxxxOperationService.RegisterCrcUpdated += OnRegisterCrcUpdated;
    }
}
```

#### 2.2.2 Add NEW Properties

```csharp
[ObservableProperty] private int _watchdogTimerValue = 10;
[ObservableProperty] private double _rpmRatio = 1.0;
[ObservableProperty] private bool _registerPollingEnabled = true;
[ObservableProperty] private ushort _registerCrc = 0x0000;
```

#### 2.2.3 Load Configuration

```csharp
private async void LoadConfigurationAsync()
{
    var config = await _mxxxxConfigService.LoadAsync();

    // Existing parameters
    PgmBaud = config.BaudRate;
    PgmExitOnError = config.ExitOnError;
    PgmHigh = config.HighTimeMs;
    PgmLow = config.LowTimeMs;
    PgmRetry = config.RetryCount;
    PgmTimeout = config.RxTimeout;
    PgmFreq = config.PwmFreqHz;
    PgmDuty = config.PwmDutyPercent;
    PgmDur = config.PwmDurationMs;
    WdtIntervalMs = config.WdtIntervalMs;
    IsWdtVerbose = config.IsWdtVerbose;

    // NEW parameters
    WatchdogTimerValue = config.WatchdogTimerValue;
    RpmRatio = config.RpmRatio;
    RegisterPollingEnabled = config.RegisterPollingEnabled;
}
```

#### 2.2.4 Add Property Change Handlers

```csharp
// Existing parameters save handlers
partial void OnPgmBaudChanged(int value)
{
    _mxxxxConfigService.CurrentConfig.BaudRate = value;
    _ = _mxxxxConfigService.SaveAsync();
}

partial void OnPgmExitOnErrorChanged(int value)
{
    _mxxxxConfigService.CurrentConfig.ExitOnError = value;
    _ = _mxxxxConfigService.SaveAsync();
}

// ... (similar for all existing parameters)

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
```

#### 2.2.5 Handle CRC Updates

```csharp
private void OnRegisterCrcUpdated(object? sender, ushort crc)
{
    RegisterCrc = crc;
}
```

---

## Phase 3: Watchdog Timer Setup (0x84 + A4)

### 3.1 Add `SetWatchdogTimerAsync()` to `Services/Hardware/MxxxxProtocolService.cs`

**Location**: Insert after line 409

```csharp
/// <summary>
/// 設置 Watchdog Timer 值 (寫入 0x84 暫存器)
/// </summary>
/// <param name="timerValue">定時器值 (單位: 125ms)</param>
/// <param name="cancellationToken">取消令牌</param>
public async Task SetWatchdogTimerAsync(byte timerValue, CancellationToken cancellationToken = default)
{
    await _lock.WaitAsync(cancellationToken);
    try
    {
        int totalMs = timerValue * 125;
        _logger.Information($"[SetWDT] 設置 Watchdog Timer: {timerValue} × 125ms = {totalMs}ms");

        // 使用 A0 命令寫入單個暫存器: A0[Addr][Data]
        // UART:setb:3 表示發送 3 字節: A0 84 {value}
        string command = $"UART:setb:3\nA084{timerValue:X2}\n";
        await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

        // 等待寫入完成
        await Task.Delay(10, cancellationToken);

        // 發送 A4 命令重置 WDT 確認設置成功
        await SendRawUartByteAsync(0xA4, cancellationToken);

        _logger.Information("[SetWDT] Watchdog Timer 設置完成並已重置");
    }
    finally
    {
        _lock.Release();
    }
}
```

### 3.2 Modify `StartWdtAsync()` in `ViewModels/ProgrammingModeViewModel.cs`

**Location**: Replace lines 93-132

```csharp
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

        // Step 3: 啟動週期性 A4 重置任務
        _wdtCts = new CancellationTokenSource();
        IsWdtRunning = true;
        OnPropertyChanged(nameof(WdtStatusColor));

        _ = Task.Run(async () =>
        {
            var token = _wdtCts.Token;
            _logger.Information($"[WDT] Step 3: Starting periodic A4 reset loop (Interval: {WdtIntervalMs}ms)");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    await _mxxxxService.SendRawUartByteAsync(0xA4, token, !IsWdtVerbose);

                    if (IsWdtVerbose)
                        _logger.Debug($"[WDT] A4 reset sent at {DateTime.Now:HH:mm:ss.fff}");

                    await Task.Delay(WdtIntervalMs, token);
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
```

---

## Phase 4: Register Polling with CRC (CORRECTED)

### 4.1 Add Public ChipData Property to MxxxxSpecificStrategy

**File**: `Services/Hardware/MxxxxSpecificStrategy.cs`

**Add public property** (after line 15):

```csharp
public class MxxxxSpecificStrategy : IMxxxxSpecificStrategy
{
    private readonly IMxxxxProtocolService _protocol;
    private readonly ChipData _chipData;
    private readonly ILogger _logger;
    private double _rpmRatio = 1.0;

    // ✅ 公開 ChipData 供 MxxxxOperationService 查詢周邊資訊
    public ChipData ChipData => _chipData;

    public MxxxxSpecificStrategy(IMxxxxProtocolService protocol, ChipData chipData, ILogger logger)
    {
        _protocol = protocol;
        _chipData = chipData;
        _logger = logger;
    }

    // ... rest of the code
}
```

### 4.2 Add `GetGeneralPeripheralInfo()` Helper Method (CORRECTED)

**Location**: Add to `Services/Hardware/MxxxxOperationService.cs` (after constructor, line ~48)

```csharp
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

    int baseAddress = generalPeripheral.BaseAddress;
    int registerCount = generalPeripheral.Registers?.Count ?? 0;

    if (registerCount == 0)
    {
        _logger.Warning($"[RegPoll] General peripheral '{generalPeripheral.Name}' has no registers");
        return null;
    }

    _logger.Information($"[RegPoll] General peripheral found: Name='{generalPeripheral.Name}', Tag='{generalPeripheral.Tag}', BaseAddress=0x{baseAddress:X}, RegisterCount={registerCount}");
    return (baseAddress, registerCount);
}
```

### 4.3 Enhanced `RegisterPollingLoop()` (CORRECTED)

**Location**: Replace lines 166-191 in `Services/Hardware/MxxxxOperationService.cs`

```csharp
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

    _logger.Information($"[RegPoll] Polling {registerCount} registers starting from base address 0x{baseAddress:X2}");

    try
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                // 讀取 General 周邊的所有暫存器（從 baseAddress 開始）
                var data = await _protocol.ReadMultipleBytesAsync((byte)baseAddress, registerCount, token);

                if (data != null && data.Length == registerCount)
                {
                    // 計算 CRC-16 (Modbus)
                    ushort crc = CalculateCrc16(data);
                    RegisterCrcUpdated?.Invoke(this, crc);

                    _logger.Debug($"[RegPoll] CRC=0x{crc:X4} from {registerCount} bytes @ 0x{baseAddress:X2}-0x{baseAddress + registerCount - 1:X2}");
                }
                else
                {
                    _logger.Warning($"[RegPoll] Invalid data received: Expected {registerCount} bytes, got {data?.Length ?? 0}");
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
```

### 4.4 Add CRC Calculation Method

**Location**: Insert after line 311 in `Services/Hardware/MxxxxOperationService.cs`

```csharp
/// <summary>
/// 計算暫存器資料的 CRC-16 (Modbus standard)
/// </summary>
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

/// <summary>
/// Register CRC 更新事件（供 UI 訂閱）
/// </summary>
public event EventHandler<ushort>? RegisterCrcUpdated;
```

### 4.5 Add `RegisterPollingEnabled` Property

**Location**: Add to `MxxxxOperationService.cs` (after line 36)

```csharp
private bool _registerPollingEnabled = true;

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
```

---

## Phase 5: RPM Ratio Implementation

### 5.1 Modify `Services/Hardware/MxxxxSpecificStrategy.cs`

**Location**: Add after line 19

```csharp
private double _rpmRatio = 1.0;

/// <summary>
/// 設置 RPM 比例係數
/// </summary>
public void SetRpmRatio(double ratio)
{
    _rpmRatio = ratio;
    _logger.Information($"[M8322CA] RPM Ratio set to: {ratio}");
}
```

**Location**: Modify `CalculateRpm()` (line 79-83)

```csharp
public double CalculateRpm(ushort rawData)
{
    double scaledRpm = rawData * _rpmRatio;
    return scaledRpm;
}
```

### 5.2 Update `MxxxxOperationService` Constructor

**Location**: Modify constructor (line 41)

```csharp
private readonly IMxxxxConfigService _configService;

public MxxxxOperationService(
    IMxxxxProtocolService protocol,
    IPlotService plotService,
    ILogger logger,
    IMxxxxConfigService configService)
{
    _protocol = protocol;
    _plotService = plotService;
    _logger = logger;
    _configService = configService;

    ReadInterval = 50;
    _registerPollingEnabled = configService.CurrentConfig.RegisterPollingEnabled;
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
```

### 5.3 Reset WDT Before RPM Read

**Location**: Modify `RpmPollingLoop()` (line 193)

```csharp
private async Task RpmPollingLoop(CancellationToken token)
{
    _logger.Information("[RPM] RPM Polling Task: STARTED");
    try
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                // Step 1: 重置 WDT
                await _protocol.SendRawUartByteAsync(0xA4, token);

                // Step 2: 讀取 RPM (0x88 LSB, 0x89 MSB)
                var raw = await _strategy.ReadRpmRawDataAsync(token);
                if (raw.HasValue)
                {
                    // Step 3: 計算 RPM (應用 ratio)
                    double rpm = _strategy.CalculateRpm(raw.Value);
                    double timestamp = _onlineStopwatch.Elapsed.TotalSeconds;

                    await _plotService.AppendDataAsync("RPM", timestamp, rpm);
                    LogRpmValue(timestamp, rpm);

                    _logger.Debug($"[RPM] Raw={raw.Value}, Scaled={rpm:F2}, Time={timestamp:F2}s");
                }

                await Task.Delay(ReadInterval, token);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.Warning($"[RPM] Polling error: {ex.Message}");
                if (await IncrementFailureAsync()) break;
            }
        }
    }
    finally
    {
        _logger.Information("[RegPoll] Register Polling Task: STOPPED");
    }
}
```

---

## Key Correction: Search by Tag, Not Name

### ❌ Before (Incorrect - Searched by Name)
```csharp
var generalPeripheral = chipData.Peripherals
    .FirstOrDefault(p => p.Name.Equals("General", StringComparison.OrdinalIgnoreCase));
```

### ✅ After (Correct - Searches by Tag)
```csharp
var generalPeripheral = chipData.Peripherals
    .FirstOrDefault(p => p.Tag != null && p.Tag.Equals("General", StringComparison.OrdinalIgnoreCase));
```

---

## JSON Structure Reference

**Example from MXXXX.json**:
```json
{
  "peripherals": [
    {
      "name": "General",           // ← Not used for search
      "tag": "General",            // ✅ Used for identification
      "description": "common registers",
      "groupName": "General",
      "baseAddress": 0,            // ✅ Used for register read start
      "registers": [               // ✅ Count determines how many bytes to read
        {
          "name": "CHIP_ID",
          "addressOffset": 0,
          // ...
        },
        // ... more registers
      ]
    },
    {
      "name": "Motor Control",
      "tag": "MotorCtrl",          // ← Different tag, won't be selected
      "baseAddress": 128,
      // ...
    }
  ]
}
```

---

## Register Polling Behavior (Corrected)

### Implementation Logic

```csharp
// Step 1: Find peripheral with tag="General"
var generalPeripheral = chipData.Peripherals
    .FirstOrDefault(p => p.Tag == "General");

// Step 2: Get base address and register count
int baseAddress = generalPeripheral.BaseAddress;        // e.g., 0
int registerCount = generalPeripheral.Registers.Count;  // e.g., 16

// Step 3: Read all registers starting from base address
var data = await _protocol.ReadMultipleBytesAsync(
    (byte)baseAddress,    // Start: 0x00
    registerCount,        // Length: 16 bytes
    token
);

// Step 4: Calculate CRC over all read bytes
ushort crc = CalculateCrc16(data);  // CRC-16 over all bytes
```

### Examples by Chip (Based on tag="General", Verified from JSON)

| Chip | Peripheral Name | Tag | Base Address | Register Count | Read Range |
|------|----------------|-----|--------------|----------------|------------|
| M8322CA | General | **General** | 0x00 | 16 | 0x00-0x0F |
| M8421AA | General | **General** | 0x00 | 16 | 0x00-0x0F |
| M8314AA | General | **General** | 0x00 | 12 | 0x00-0x0B |
| M8160AA | General | **General** | 0x00 | 18 | 0x00-0x11 |
| G8202P | General | **General** | 0x00 | 46 | 0x00-0x2D |
| G8202L | General | **General** | 0x00 | 64 | 0x00-0x3F |

*Note: Peripheral name can be anything, but tag must be "General". Values verified from actual JSON files using Python script.*

---

## Why Search by Tag?

1. **Design Intent**: The `tag` property is specifically designed for programmatic identification
2. **Localization**: The `name` property may be localized (different languages), but `tag` is always consistent
3. **Flexibility**: Multiple peripherals could have similar names, but tags are unique identifiers
4. **Standard Pattern**: Tags are used throughout the codebase for filtering and categorization

### Example of Tag Usage in Codebase

From chip JSON files, tags are used to:
- **Filter registers by operation mode**: `tag: "backdoor"` (only show in Engineering Mode)
- **Identify register groups**: `tag: "efuse"` (eFuse registers)
- **Mark special peripherals**: `tag: "General"` (common configuration registers)

---

## Summary

### Files to CREATE (3)
1. **`configuration/mxxxxConfiguration.json`** - All ProgrammingModeUserControl parameters except Pattern and Cascadable (EMBEDDED RESOURCE)
2. **`Models/MxxxxConfiguration.cs`** - Configuration model (11 existing + 4 new properties = 15 total)
3. **`Services/Infrastructure/MxxxxConfigService.cs`** - Config service following OPT-6 pattern

### Files to MODIFY (8)
1. **`GmtTestTool.csproj`** - Add embedded resource entry
2. **`Views/ProgrammingModeUserControl.xaml`** - Add 2 rows (4 fields): WDT Timer Value, RPM Ratio, Register Polling checkbox, CRC display
3. **`ViewModels/ProgrammingModeViewModel.cs`** - Load/save all config parameters, add WDT setup sequence, CRC subscription
4. **`Services/Hardware/MxxxxProtocolService.cs`** - Add SetWatchdogTimerAsync()
5. **`Services/Hardware/MxxxxOperationService.cs`** - Add GetGeneralPeripheralInfo() (search by tag), enhance RegisterPollingLoop
6. **`Services/Hardware/MxxxxSpecificStrategy.cs`** - Add public ChipData property, RPM ratio
7. **`Services/Infrastructure/ServiceCollectionExtensions.cs`** - Register MxxxxConfigService
8. **`Services/Interfaces/IMxxxxSpecificStrategy.cs`** - (Optional) Add ChipData property to interface

### Parameters Mapping

**From mxxxxConfiguration.json → UI**:
- `baudRate` → PgmBaud (line 126)
- `exitOnError` → PgmExitOnError (line 142)
- `highTimeMs` → PgmHigh (line 156)
- `lowTimeMs` → PgmLow (line 163)
- `retryCount` → PgmRetry (line 174)
- `rxTimeout` → PgmTimeout (line 181)
- `pwmFreqHz` → PgmFreq (line 192)
- `pwmDutyPercent` → PgmDuty (line 199)
- `pwmDurationMs` → PgmDur (line 210)
- `wdtIntervalMs` → WdtIntervalMs (line 224)
- `isWdtVerbose` → IsWdtVerbose (line 229)
- **`watchdogTimerValue`** → **NEW: WatchdogTimerValue** (Row 7)
- **`rpmRatio`** → **NEW: RpmRatio** (Row 7)
- **`registerPollingEnabled`** → **NEW: RegisterPollingEnabled** (Row 8)
- `registerPollingIntervalMs` → (Backend only, not displayed in UI)

**From MXXXX.json pgmOptions** (NO CHANGES):
- `pattern` → PgmPattern (line 106)
- `cascadable` → PgmCascadable (line 136)

### Key Implementation Details

#### 1. Watchdog Setup Sequence
1. Write timer value to 0x84: `UART:setb:3\nA084{value:X2}\n`
2. Wait 10ms
3. Send A4 confirmation
4. Start periodic A4 loop at WdtIntervalMs interval

**Example**: WatchdogTimerValue = 10
- 10 × 125ms = 1250ms = 1.25 seconds
- A4 must be sent every 500ms (WdtIntervalMs) to prevent timeout

#### 2. Register Polling
- **Enable/Disable**: Via checkbox in UI
- **Detection**: Search by `tag="General"` (not by name)
- **Read Range**: Dynamic based on chip's General peripheral register count
- **CRC Algorithm**: CRC-16 Modbus
- **Update Frequency**: RegisterPollingIntervalMs (default 1000ms)
- **Display**: Real-time CRC value in hex format (0x{0:X4})

#### 3. RPM Reading with Scaling
- **Register Source**: 0x88 (LSB) + 0x89 (MSB)
- **Byte Order**: Big-Endian (MSB first)
- **Scaling Formula**: Final RPM = Raw RPM × RpmRatio
- **Example**: Raw = 1000, Ratio = 2.5 → Final = 2500 RPM
- **WDT Reset**: A4 sent before each RPM read to prevent timeout

#### 4. Configuration Priority
1. **User Override**: `bin/configuration/mxxxxConfiguration.json` (if exists)
2. **Embedded Resource**: `configuration/mxxxxConfiguration.json` (fallback)
3. **Default Values**: In `MxxxxConfiguration` model

#### 5. OPT-6 Integration
- Follows same pattern as I2cConfigService, UartConfigService
- Singleton lifecycle
- Auto-save on property changes
- Event-based change notifications
- Section name: "mxxxx" in appsettings.json

---

## Testing Checklist

### Configuration
- [ ] mxxxxConfiguration.json loads from embedded resource on first run
- [ ] User can override by placing file in `bin/configuration/`
- [ ] All 15 parameters load correctly
- [ ] Property changes auto-save to config
- [ ] Config persists across app restarts

### UI
- [ ] WDT Timer Value field displays and accepts input
- [ ] RPM Ratio field displays and accepts input
- [ ] Register Polling checkbox toggles correctly
- [ ] Register CRC display shows hex value (0x0000 initial)
- [ ] All existing fields still work (Pattern, Baud, PWM, etc.)

### Watchdog Timer
- [ ] 0x84 register write executes before Programming mode
- [ ] 0x84 register write executes before Online mode
- [ ] 10ms delay occurs after write
- [ ] A4 confirmation sent after delay
- [ ] Periodic A4 resets occur at WdtIntervalMs interval
- [ ] Verbose logging shows detailed timing

### Register Polling (UPDATED)
- [ ] **Finds peripheral by tag="General" (not by name)**
- [ ] Logs correct peripheral name, tag, base address, and register count on startup
- [ ] Reads correct number of bytes based on JSON register count
- [ ] CRC calculation covers all General peripheral registers
- [ ] Different chips read different amounts based on their JSON definition
- [ ] Handles chips without tag="General" gracefully (warning log, no crash)
- [ ] CRC display updates in real-time in UI
- [ ] Polling can be enabled/disabled via checkbox

### Edge Cases
- [ ] Peripheral with name="General" but tag="Something Else" → **Not selected**
- [ ] Peripheral with tag="General" but name="通用暫存器" (localized) → **Correctly selected**
- [ ] Multiple peripherals with tag="General" → **Selects first match**
- [ ] Peripheral with tag="General" but zero registers → **Warning logged, polling disabled**

### RPM Scaling
- [ ] Raw RPM read from 0x88 and 0x89
- [ ] RPM ratio applies correctly (test with ratio = 2.0)
- [ ] Plot shows scaled RPM values
- [ ] CSV log contains scaled RPM values
- [ ] WDT reset (A4) occurs before each RPM read

### Integration
- [ ] Programming mode entry sequence complete
- [ ] Online mode entry sequence complete
- [ ] Mode switching works smoothly
- [ ] No deadlocks or race conditions
- [ ] All background tasks stop cleanly on exit

---

**Last Updated**: 2026-02-05 (Consolidated all corrections)
**Maintainer**: Development Team
