# MXXXX Programming Mode Enhancement - Complete Implementation Plan

**Date**: 2026-02-05
**Status**: Ready for Implementation
**Document**: Complete specification with all phases

---

## Executive Summary

Create comprehensive MXXXX programming mode enhancements:
1. **Configuration System**: Unified `mxxxxConfiguration.json` as embedded resource
2. **Watchdog Timer Setup**: Write 0x84 register + periodic A4 resets
3. **RPM Ratio Scaling**: Configurable ratio for RPM calculations
4. **Register Polling with CRC**: Dynamic read of all "General" peripheral registers with CRC-16 checksum

---

## Table of Contents

1. [Phase 1: Configuration Structure](#phase-1-configuration-structure)
2. [Phase 2: UI Enhancement](#phase-2-ui-enhancement)
3. [Phase 3: Watchdog Timer Setup](#phase-3-watchdog-timer-setup)
4. [Phase 4: Register Polling with CRC](#phase-4-register-polling-with-crc)
5. [Phase 5: RPM Ratio Implementation](#phase-5-rpm-ratio-implementation)
6. [Testing Checklist](#testing-checklist)
7. [Files Summary](#files-summary)

---

## Phase 1: Configuration Structure

### 1.1 Create `configuration/mxxxxConfiguration.json` (NEW EMBEDDED RESOURCE)

**File**: `configuration/mxxxxConfiguration.json`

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

**Parameters Mapping**:
- `baudRate` ← PgmBaud (line 126 in ProgrammingModeUserControl.xaml)
- `exitOnError` ← PgmExitOnError (line 142) - MCU auto-exits programming mode on failure if set to 1
- `highTimeMs` ← PgmHigh (line 156)
- `lowTimeMs` ← PgmLow (line 163)
- `retryCount` ← PgmRetry (line 174)
- `rxTimeout` ← PgmTimeout (line 181)
- `pwmFreqHz` ← PgmFreq (line 192)
- `pwmDutyPercent` ← PgmDuty (line 199)
- `pwmDurationMs` ← PgmDur (line 210)
- `wdtIntervalMs` ← WdtIntervalMs (line 224)
- `isWdtVerbose` ← IsWdtVerbose (line 229)
- `watchdogTimerValue` → **NEW**: Timer value (units of 125ms)
- `rpmRatio` → **NEW**: RPM scaling factor
- `registerPollingEnabled` → **NEW**: Enable/disable register polling
- `registerPollingIntervalMs` → **NEW**: Polling interval

**Excluded** (remain in MXXXX.json pgmOptions):
- `pattern` ← PgmPattern - Chip-specific
- `cascadable` ← PgmCascadable - Chip-specific

### 1.2 Create `Models/MxxxxConfiguration.cs` (NEW)

```csharp
namespace GmtTestTool.Models
{
    /// <summary>
    /// MXXXX 系列晶片的通用編程模式配置參數
    /// </summary>
    public class MxxxxConfiguration
    {
        // ==================== 現有 UI 參數 ====================

        public int BaudRate { get; set; } = 115200;
        public int ExitOnError { get; set; } = 0;
        public int HighTimeMs { get; set; } = 100;
        public int LowTimeMs { get; set; } = 100;
        public int RetryCount { get; set; } = 3;
        public int RxTimeout { get; set; } = 1000;
        public int PwmFreqHz { get; set; } = 1000;
        public int PwmDutyPercent { get; set; } = 50;
        public int PwmDurationMs { get; set; } = 1000;
        public int WdtIntervalMs { get; set; } = 500;
        public bool IsWdtVerbose { get; set; } = true;

        // ==================== 新增參數 ====================

        /// <summary>
        /// Watchdog Timer 值 (單位: 125ms, 寫入 0x84 暫存器)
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
        /// 暫存器輪詢間隔 (毫秒)
        /// </summary>
        public int RegisterPollingIntervalMs { get; set; } = 1000;
    }
}
```

### 1.3 Create `Services/Infrastructure/MxxxxConfigService.cs` (NEW)

```csharp
using GmtTestTool.Models;
using GmtTestTool.Services.Interfaces;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace GmtTestTool.Services.Infrastructure
{
    public interface IMxxxxConfigService : IConfigService<MxxxxConfiguration> { }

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

        public override async Task<MxxxxConfiguration> LoadAsync()
        {
            // 1. Try appsettings.json (OPT-6)
            var config = await base.LoadAsync();

            // 2. If empty, load from embedded resource
            if (config.BaudRate == default && config.WdtIntervalMs == default)
            {
                _logger.Information("[MxxxxConfig] Loading from embedded resource");
                config = await LoadFromEmbeddedResourceAsync();
            }

            // 3. User override from file system
            var userConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                                              "configuration", "mxxxxConfiguration.json");
            if (File.Exists(userConfigPath))
            {
                _logger.Information($"[MxxxxConfig] User override: {userConfigPath}");
                var json = await File.ReadAllTextAsync(userConfigPath);
                config = JsonSerializer.Deserialize<MxxxxConfiguration>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? config;
            }

            return config;
        }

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
            return JsonSerializer.Deserialize<MxxxxConfiguration>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new MxxxxConfiguration();
        }
    }
}
```

### 1.4 Update `GmtTestTool.csproj`

Add embedded resource:
```xml
<ItemGroup>
  <EmbeddedResource Include="configuration\mxxxxConfiguration.json" />
</ItemGroup>
```

### 1.5 Register Service in `ServiceCollectionExtensions.cs`

```csharp
// MXXXX Configuration Service (OPT-6)
services.AddSingleton<IMxxxxConfigService, MxxxxConfigService>();
```

---

## Phase 2: UI Enhancement

### 2.1 Add 2 Rows to `Views/ProgrammingModeUserControl.xaml`

**Location**: After line 232 (before `</StackPanel>`)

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
            ToolTip="Watchdog timer value for 0x84 register. Unit: 125ms. Value 10 = 1250ms" />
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

<!--  Row 8: Register Polling Controls  -->
<UniformGrid Columns="2">
    <CheckBox
        Margin="113,5,5,5"
        VerticalAlignment="Center"
        Content="Enable Register Polling"
        IsChecked="{Binding RegisterPollingEnabled}"
        ToolTip="Enable continuous monitoring of General peripheral registers with CRC" />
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
            ToolTip="CRC-16 checksum of General peripheral registers" />
    </DockPanel>
</UniformGrid>
```

### 2.2 Update `ViewModels/ProgrammingModeViewModel.cs`

**Add dependencies**:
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
    _mxxxxOperationService = mxxxxOperationService;

    LoadConfigurationAsync();

    if (_mxxxxOperationService != null)
    {
        _mxxxxOperationService.RegisterCrcUpdated += OnRegisterCrcUpdated;
    }
}
```

**Add properties**:
```csharp
[ObservableProperty] private int _watchdogTimerValue = 10;
[ObservableProperty] private double _rpmRatio = 1.0;
[ObservableProperty] private bool _registerPollingEnabled = true;
[ObservableProperty] private ushort _registerCrc = 0x0000;
```

**Load configuration**:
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

**Add property change handlers**:
```csharp
partial void OnWatchdogTimerValueChanged(int value)
{
    _mxxxxConfigService.CurrentConfig.WatchdogTimerValue = value;
    _ = _mxxxxConfigService.SaveAsync();
    _logger.Information($"[PgmVM] WDT Timer: {value} (×125ms = {value * 125}ms)");
}

partial void OnRpmRatioChanged(double value)
{
    _mxxxxConfigService.CurrentConfig.RpmRatio = value;
    _ = _mxxxxConfigService.SaveAsync();
    _logger.Information($"[PgmVM] RPM Ratio: {value}");
}

partial void OnRegisterPollingEnabledChanged(bool value)
{
    _mxxxxConfigService.CurrentConfig.RegisterPollingEnabled = value;
    _ = _mxxxxConfigService.SaveAsync();

    if (_mxxxxOperationService != null)
    {
        _mxxxxOperationService.RegisterPollingEnabled = value;
    }
}

private void OnRegisterCrcUpdated(object? sender, ushort crc)
{
    RegisterCrc = crc;
}
```

---

## Phase 3: Watchdog Timer Setup (0x84 + A4)

### 3.1 Add `SetWatchdogTimerAsync()` to `MxxxxProtocolService.cs`

**Location**: After line 409

```csharp
/// <summary>
/// 設置 Watchdog Timer 值 (寫入 0x84 暫存器)
/// </summary>
/// <param name="timerValue">定時器值 (單位: 125ms)</param>
public async Task SetWatchdogTimerAsync(byte timerValue, CancellationToken cancellationToken = default)
{
    await _lock.WaitAsync(cancellationToken);
    try
    {
        int totalMs = timerValue * 125;
        _logger.Information($"[SetWDT] Timer={timerValue} × 125ms = {totalMs}ms");

        // A0 command: Write single register
        string command = $"UART:setb:3\nA084{timerValue:X2}\n";
        await _transport.SendCommandAsync(command, cancellationToken: cancellationToken);

        await Task.Delay(10, cancellationToken);

        // A4: Reset WDT to confirm
        await SendRawUartByteAsync(0xA4, cancellationToken);

        _logger.Information("[SetWDT] Complete");
    }
    finally
    {
        _lock.Release();
    }
}
```

### 3.2 Modify `StartWdtAsync()` in `ProgrammingModeViewModel.cs`

**Replace lines 93-132**:

```csharp
private async Task StartWdtAsync()
{
    if (IsWdtRunning || !EnsureConnected()) return;

    try
    {
        // Step 1: Set WDT timer value to 0x84
        _logger.Information($"[WDT] Step 1: Setting timer={WatchdogTimerValue}");
        await _mxxxxService.SetWatchdogTimerAsync((byte)WatchdogTimerValue);

        await Task.Delay(10);
        _logger.Information("[WDT] Step 2: Setup complete");

        // Step 3: Start periodic A4 loop
        _wdtCts = new CancellationTokenSource();
        IsWdtRunning = true;
        OnPropertyChanged(nameof(WdtStatusColor));

        _ = Task.Run(async () =>
        {
            var token = _wdtCts.Token;
            _logger.Information($"[WDT] Step 3: A4 loop (interval={WdtIntervalMs}ms)");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    await _mxxxxService.SendRawUartByteAsync(0xA4, token, !IsWdtVerbose);

                    if (IsWdtVerbose)
                        _logger.Debug($"[WDT] A4 @ {DateTime.Now:HH:mm:ss.fff}");

                    await Task.Delay(WdtIntervalMs, token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _logger.Error($"[WDT] Error: {ex.Message}");
            }
            finally
            {
                IsWdtRunning = false;
                OnPropertyChanged(nameof(WdtStatusColor));
                _logger.Information("[WDT] Stopped");
            }
        });

        StatusMessage = "WDT Started";
    }
    catch (Exception ex)
    {
        _logger.Error($"[WDT] Failed: {ex.Message}");
        StatusMessage = $"WDT Error: {ex.Message}";
    }
}
```

### 3.3 Update `StartModeTasks()` in `MxxxxOperationService.cs`

**Modify line 102**:

```csharp
private void StartModeTasks(MxxxxOperationMode mode)
{
    _cts = new CancellationTokenSource();
    var token = _cts.Token;

    switch (mode)
    {
        case MxxxxOperationMode.Programming:
            var wdtValue = (byte)_configService.CurrentConfig.WatchdogTimerValue;
            _ = Task.Run(async () =>
            {
                await _protocol.SetWatchdogTimerAsync(wdtValue, token);
                await WatchdogLoop(token);
            }, token);
            _ = Task.Run(() => RegisterPollingLoop(token), token);
            break;

        case MxxxxOperationMode.Online:
            var wdtOnline = (byte)_configService.CurrentConfig.WatchdogTimerValue;
            _ = Task.Run(async () =>
            {
                await _protocol.SetWatchdogTimerAsync(wdtOnline, token);
                await RpmPollingLoop(token);
            }, token);
            InitializeLogging();
            _onlineStopwatch.Restart();
            _ = _plotService.ShowPlotWindowAsync();
            _ = _plotService.ClearAllDataAsync();
            _ = _plotService.AddSignalAsync("RPM", false);
            break;
    }
}
```

---

## Phase 4: Register Polling with CRC

### 4.1 Add Public ChipData Property to `MxxxxSpecificStrategy.cs`

**Add after line 15**:

```csharp
public class MxxxxSpecificStrategy : IMxxxxSpecificStrategy
{
    private readonly IMxxxxProtocolService _protocol;
    private readonly ChipData _chipData;
    private readonly ILogger _logger;
    private double _rpmRatio = 1.0;

    // ✅ Expose ChipData for peripheral queries
    public ChipData ChipData => _chipData;

    // ... rest of code
}
```

### 4.2 Add `GetGeneralPeripheralInfo()` to `MxxxxOperationService.cs`

**Location**: After constructor (line ~48)

```csharp
/// <summary>
/// 獲取標記為 "General" 的周邊資訊（基址和暫存器總數）
/// </summary>
private (int baseAddress, int registerCount)? GetGeneralPeripheralInfo()
{
    if (_strategy is not MxxxxSpecificStrategy specificStrategy)
    {
        _logger.Warning("[RegPoll] Strategy is not MxxxxSpecificStrategy");
        return null;
    }

    var chipData = specificStrategy.ChipData;
    if (chipData?.Peripherals == null)
    {
        _logger.Warning("[RegPoll] ChipData or Peripherals is null");
        return null;
    }

    // ✅ Search by tag="General" (not name)
    var generalPeripheral = chipData.Peripherals
        .FirstOrDefault(p => p.Tag != null && p.Tag.Equals("General", StringComparison.OrdinalIgnoreCase));

    if (generalPeripheral == null)
    {
        _logger.Warning("[RegPoll] Peripheral with tag='General' not found");
        return null;
    }

    int baseAddress = generalPeripheral.BaseAddress;
    int registerCount = generalPeripheral.Registers?.Count ?? 0;

    if (registerCount == 0)
    {
        _logger.Warning($"[RegPoll] '{generalPeripheral.Name}' has no registers");
        return null;
    }

    _logger.Information($"[RegPoll] General: Name='{generalPeripheral.Name}', Tag='{generalPeripheral.Tag}', Base=0x{baseAddress:X}, Count={registerCount}");
    return (baseAddress, registerCount);
}
```

### 4.3 Enhanced `RegisterPollingLoop()`

**Location**: Replace lines 166-191

```csharp
private async Task RegisterPollingLoop(CancellationToken token)
{
    if (!RegisterPollingEnabled)
    {
        _logger.Information("[RegPoll] DISABLED by configuration");
        return;
    }

    _logger.Information("[RegPoll] STARTED");
    int pollInterval = _configService.CurrentConfig.RegisterPollingIntervalMs;

    // Get General peripheral info
    var generalInfo = GetGeneralPeripheralInfo();
    if (generalInfo == null)
    {
        _logger.Error("[RegPoll] Cannot determine General peripheral (tag='General' not found), aborted");
        return;
    }

    int baseAddress = generalInfo.Value.baseAddress;
    int registerCount = generalInfo.Value.registerCount;

    _logger.Information($"[RegPoll] Polling {registerCount} registers from 0x{baseAddress:X2}");

    try
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                // Read all registers from General peripheral
                var data = await _protocol.ReadMultipleBytesAsync((byte)baseAddress, registerCount, token);

                if (data != null && data.Length == registerCount)
                {
                    // Calculate CRC-16
                    ushort crc = CalculateCrc16(data);
                    RegisterCrcUpdated?.Invoke(this, crc);

                    _logger.Debug($"[RegPoll] CRC=0x{crc:X4} from {registerCount} bytes @ 0x{baseAddress:X2}-0x{baseAddress + registerCount - 1:X2}");
                }
                else
                {
                    _logger.Warning($"[RegPoll] Invalid data: Expected {registerCount} bytes, got {data?.Length ?? 0}");
                }

                await Task.Delay(pollInterval, token);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.Warning($"[RegPoll] Error: {ex.Message}");
                if (await IncrementFailureAsync()) break;
            }
        }
    }
    finally
    {
        _logger.Information("[RegPoll] STOPPED");
    }
}
```

### 4.4 Add CRC Calculation

**Location**: After line 311

```csharp
/// <summary>
/// CRC-16 Modbus calculation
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

public event EventHandler<ushort>? RegisterCrcUpdated;
```

### 4.5 Add Property

**Location**: After line 36

```csharp
private bool _registerPollingEnabled = true;

public bool RegisterPollingEnabled
{
    get => _registerPollingEnabled;
    set
    {
        _registerPollingEnabled = value;
        _logger.Information($"[RegPoll] {(value ? "ENABLED" : "DISABLED")}");
    }
}
```

### Register Count by Chip (Verified from JSON)

| Chip | Tag="General" | Base Addr | Register Count | Read Range |
|------|---------------|-----------|----------------|------------|
| M8322CA | ✅ | 0x00 | **16** | 0x00-0x0F |
| M8421AA | ✅ | 0x00 | **16** | 0x00-0x0F |
| M8314AA | ✅ | 0x00 | **12** | 0x00-0x0B |
| M8160AA | ✅ | 0x00 | **18** | 0x00-0x11 |
| G8202P | ✅ | 0x00 | **46** | 0x00-0x2D |
| G8202L | ✅ | 0x00 | **64** | 0x00-0x3F |

---

## Phase 5: RPM Ratio Implementation

### 5.1 Modify `MxxxxSpecificStrategy.cs`

**Add after line 19**:

```csharp
private double _rpmRatio = 1.0;

public void SetRpmRatio(double ratio)
{
    _rpmRatio = ratio;
    _logger.Information($"[Strategy] RPM Ratio = {ratio}");
}
```

**Modify `CalculateRpm()`** (line 79):

```csharp
public double CalculateRpm(ushort rawData)
{
    return rawData * _rpmRatio;
}
```

### 5.2 Update `MxxxxOperationService` Constructor

**Inject config and apply ratio**:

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
    _logger.Information($"Strategy: {strategy.GetType().Name}");

    // Apply RPM ratio
    if (strategy is MxxxxSpecificStrategy specificStrategy)
    {
        specificStrategy.SetRpmRatio(_configService.CurrentConfig.RpmRatio);
    }
}
```

### 5.3 Reset WDT Before RPM Read

**Modify `RpmPollingLoop()`** (line 193):

```csharp
private async Task RpmPollingLoop(CancellationToken token)
{
    _logger.Information("[RPM] STARTED");
    try
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                // Step 1: Reset WDT
                await _protocol.SendRawUartByteAsync(0xA4, token);

                // Step 2: Read RPM (0x88 LSB, 0x89 MSB)
                var raw = await _strategy.ReadRpmRawDataAsync(token);
                if (raw.HasValue)
                {
                    // Step 3: Calculate with ratio
                    double rpm = _strategy.CalculateRpm(raw.Value);
                    double timestamp = _onlineStopwatch.Elapsed.TotalSeconds;

                    await _plotService.AppendDataAsync("RPM", timestamp, rpm);
                    LogRpmValue(timestamp, rpm);

                    _logger.Debug($"[RPM] Raw={raw.Value}, Scaled={rpm:F2}, T={timestamp:F2}s");
                }

                await Task.Delay(ReadInterval, token);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.Warning($"[RPM] Error: {ex.Message}");
                if (await IncrementFailureAsync()) break;
            }
        }
    }
    finally
    {
        _logger.Information("[RPM] STOPPED");
    }
}
```

---

## Testing Checklist

### Configuration
- [ ] mxxxxConfiguration.json loads from embedded resource
- [ ] User can override in `bin/configuration/`
- [ ] All 15 parameters load correctly
- [ ] Property changes auto-save
- [ ] Config persists across restarts

### UI
- [ ] WDT Timer Value field functional
- [ ] RPM Ratio field functional
- [ ] Register Polling checkbox toggles
- [ ] Register CRC displays hex (0x0000 initial)
- [ ] All existing fields work

### Watchdog Timer
- [ ] 0x84 write before Programming mode
- [ ] 0x84 write before Online mode
- [ ] 10ms delay after write
- [ ] A4 confirmation sent
- [ ] Periodic A4 at WdtIntervalMs interval
- [ ] Verbose logging works

### Register Polling
- [ ] **Finds peripheral by tag="General"**
- [ ] Logs correct name, tag, base, count
- [ ] Reads correct byte count per chip
- [ ] CRC-16 calculation correct
- [ ] Different chips read different amounts
- [ ] Handles missing tag="General" gracefully
- [ ] CRC updates in real-time
- [ ] Enable/disable via checkbox

### RPM Scaling
- [ ] Raw RPM from 0x88/0x89
- [ ] Ratio applies correctly (test ratio=2.0)
- [ ] Plot shows scaled values
- [ ] CSV logs scaled values
- [ ] WDT reset (A4) before each read

### Edge Cases
- [ ] Peripheral name="General" but tag≠"General" → Not selected
- [ ] Peripheral tag="General" but localized name → Selected
- [ ] Multiple tag="General" → Selects first
- [ ] tag="General" with 0 registers → Warning, no crash

---

## Files Summary

### NEW FILES (3)
1. `configuration/mxxxxConfiguration.json` - All parameters (EMBEDDED)
2. `Models/MxxxxConfiguration.cs` - Config model (15 properties)
3. `Services/Infrastructure/MxxxxConfigService.cs` - OPT-6 service

### MODIFY FILES (8)
1. `GmtTestTool.csproj` - Add embedded resource
2. `Views/ProgrammingModeUserControl.xaml` - Add 2 rows (4 fields)
3. `ViewModels/ProgrammingModeViewModel.cs` - Load/save config, WDT setup, CRC
4. `Services/Hardware/MxxxxProtocolService.cs` - Add SetWatchdogTimerAsync()
5. `Services/Hardware/MxxxOperationService.cs` - GetGeneralPeripheralInfo(), RegisterPollingLoop, inject config
6. `Services/Hardware/MxxxxSpecificStrategy.cs` - Public ChipData, RPM ratio
7. `Services/Infrastructure/ServiceCollectionExtensions.cs` - Register service
8. `Services/Interfaces/IMxxxxSpecificStrategy.cs` - (Optional) Add ChipData to interface

### NO CHANGES
- `chips/MXXXX.json` - pgmOptions stays as-is (pattern, cascadable)

---

## Key Implementation Notes

### 1. Watchdog Setup Sequence
```
Write 0x84 (timer value) → Wait 10ms → Send A4 → Start periodic A4 loop
```

### 2. Register Polling by Tag
```csharp
// ✅ CORRECT: Search by tag property
var peripheral = peripherals.FirstOrDefault(p => p.Tag == "General");
```

### 3. RPM Scaling
```csharp
finalRpm = rawRpm * rpmRatio;  // Default ratio = 1.0
```

### 4. Configuration Priority
```
1. User override (bin/configuration/mxxxxConfiguration.json)
2. Embedded resource (configuration/mxxxxConfiguration.json)
3. Default values (MxxxxConfiguration model)
```

---

**Document Version**: 1.0 Final
**Last Updated**: 2026-02-05
**Status**: ✅ Ready for Implementation
**Maintainer**: Development Team
