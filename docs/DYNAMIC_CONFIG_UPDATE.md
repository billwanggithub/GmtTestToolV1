# Dynamic Configuration Update Feature

**Date**: 2026-02-06
**Feature**: On-the-fly configuration updates without restarting modes
**Status**: ✅ Implemented

---

## Overview

All MXXXX programming and online mode settings now take effect **immediately** without requiring mode restart. Users can adjust polling intervals, verbosity, RPM ratio, and enable/disable features while the tasks are running.

### Affected Settings

| Setting | GUI Control | Takes Effect In | Previous Behavior | New Behavior |
|---------|-------------|-----------------|-------------------|--------------|
| `registerPollingIntervalMs` | Row 9: Reg Poll Intvl | Programming Mode Loop | ❌ Required restart | ✅ Next cycle |
| `isWdtVerbose` | Row 6: Log Verbose | Programming Mode Loop | ❌ Required restart | ✅ Next cycle |
| `registerPollingEnabled` | Row 8: Enable Register Polling | Programming Mode Loop | ❌ Required restart | ✅ Next cycle |
| `rpmRatio` | Row 7: RPM Ratio | Online Mode Loop | ❌ Required restart | ✅ Next cycle |

---

## Implementation Details

### Architecture Change

#### Before (Static Configuration)

```
Loop Start:
  ├─ Read config once → pollInterval = 1000ms
  ├─ Read config once → isVerbose = true
  ├─ Read config once → registerPollingEnabled = true
  └─ Loop forever with fixed values
```

**Problem**: User changes settings but loop continues with old values.

#### After (Dynamic Configuration)

```
Loop Start:
  └─ Loop forever
      ├─ Read config → pollInterval (current value)
      ├─ Read config → isVerbose (current value)
      ├─ Read config → registerPollingEnabled (current value)
      ├─ Execute cycle with current values
      └─ Delay(pollInterval) ← uses updated value!
```

**Benefit**: User changes take effect within one cycle (~1 second).

---

## Code Changes

### 1. Programming Mode Loop - Dynamic Config Reading

**File**: `Services/Hardware/MxxxxOperationService.cs:247-390`

#### Key Changes

**Moved config reads inside the loop** (line 267-270):
```csharp
while (!token.IsCancellationRequested)
{
    // ✅ Read config every cycle
    int pollInterval = _configService.CurrentConfig.RegisterPollingIntervalMs;
    bool isVerbose = _configService.CurrentConfig.IsWdtVerbose;
    bool registerPollingEnabled = RegisterPollingEnabled;

    // Execute cycle with current values
    await _protocol.SendRawUartByteAsync(0xA4, token, silent: !isVerbose);

    if (registerPollingEnabled && generalInfo != null)
    {
        // Read registers with current setting
    }

    await Task.Delay(pollInterval, token);  // Uses current value!
}
```

**Config change detection** (line 271-281):
```csharp
// Log only when settings change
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
```

**Optimized logging** (line 285-295):
```csharp
// Use Debug level for routine messages (reduce log spam)
_logger.Debug($"[PGM Loop] Cycle #{cycleCount} starting...");

if (isVerbose)
{
    _logger.Information($"[PGM Loop] Cycle #{cycleCount}: A4 reset sent at {DateTime.Now:HH:mm:ss.fff}");
}
else
{
    _logger.Debug($"[PGM Loop] Cycle #{cycleCount}: A4 command sent");
}
```

### 2. Online Mode Loop - Dynamic RPM Ratio Update

**File**: `Services/Hardware/MxxxxOperationService.cs:477-530`

#### Key Changes

**Dynamic RPM Ratio update** (line 486-498):
```csharp
_logger.Information("RPM Polling Task: STARTED (Dynamic config mode: RPM Ratio will update on-the-fly)");
double lastRpmRatio = 0;

while (!token.IsCancellationRequested)
{
    // ✅ Check and update RPM Ratio every cycle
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

    // Calculate RPM with updated ratio
    double rpm = _strategy.CalculateRpm(raw.Value);
}
```

---

## Performance Considerations

### CPU Overhead

**Config reads per cycle**: 3-4 property accesses
- `_configService.CurrentConfig.RegisterPollingIntervalMs` (~5 ns)
- `_configService.CurrentConfig.IsWdtVerbose` (~5 ns)
- `RegisterPollingEnabled` (direct property) (~1 ns)
- `_configService.CurrentConfig.RpmRatio` (~5 ns)

**Total overhead**: ~20 ns per cycle (negligible compared to 1000ms cycle time)

### Memory Impact

**Additional variables**: 4 tracking variables
- `lastPollInterval` (4 bytes)
- `lastIsVerbose` (1 byte)
- `lastRegisterPollingEnabled` (1 byte)
- `lastRpmRatio` (8 bytes)

**Total memory**: 14 bytes per loop instance (negligible)

### Log Spam Prevention

- Config change detection prevents logging every cycle
- Only logs when settings actually change
- Uses `Debug` level for routine cycle messages
- Uses `Information` level only for config changes and verbose mode

---

## User Experience

### Before Dynamic Updates

**Scenario**: User wants faster CRC updates

1. Change "Reg Poll Intvl" from 1000ms to 500ms
2. Press Enter/Tab to save
3. **Exit Programming Mode** (button click)
4. **Re-enter Programming Mode** (button click + wait for pattern)
5. CRC now updates every 500ms

**Time to effect**: 5-10 seconds + user interaction

### After Dynamic Updates

**Scenario**: User wants faster CRC updates

1. Change "Reg Poll Intvl" from 1000ms to 500ms
2. Press Enter/Tab to save
3. **Wait for next cycle** (automatic)
4. CRC now updates every 500ms

**Time to effect**: <1 second + no user interaction needed!

---

## Testing Scenarios

### Test 1: Register Polling Interval Change

**Steps**:
1. Enter Programming Mode
2. Observe CRC updates every 1000ms (default)
3. Change "Reg Poll Intvl" to 500ms
4. Press Enter to save
5. **Verify**: Next CRC update happens after 500ms
6. **Verify**: Log shows: `[PGM Loop] Config updated - Interval: 500ms, ...`

**Expected Log**:
```
[PGM Loop] STARTED (Dynamic config mode: settings will update on-the-fly)
[PGM Loop] Config updated - Interval: 1000ms, Verbose: True, RegPoll: True
[PGM Loop] Cycle #1: Register read complete, CRC=0x1234
(1000ms delay)
[PGM Loop] Cycle #2: Register read complete, CRC=0x1235
(User changes to 500ms)
[PGM Loop] Config updated - Interval: 500ms, Verbose: True, RegPoll: True
(500ms delay)
[PGM Loop] Cycle #3: Register read complete, CRC=0x1236
```

### Test 2: Disable Register Polling On-The-Fly

**Steps**:
1. Enter Programming Mode with polling enabled
2. Observe register reads happening every cycle
3. Uncheck "Enable Register Polling"
4. **Verify**: Next cycle skips register read (only A4 sent)
5. **Verify**: Log shows: `[PGM Loop] Register polling disabled, skipping read`

**Expected Log**:
```
[PGM Loop] Cycle #5: Register read complete, CRC=0x1238
(User unchecks checkbox)
[PGM Loop] Config updated - Interval: 1000ms, Verbose: True, RegPoll: False
[PGM Loop] Cycle #6: Register polling disabled, skipping read
[PGM Loop] Cycle #7: Register polling disabled, skipping read
```

### Test 3: Toggle WDT Verbose Logging

**Steps**:
1. Enter Programming Mode with verbose enabled
2. Observe detailed A4 timing logs
3. Uncheck "Log Verbose"
4. **Verify**: A4 logs switch to Debug level (hidden in Release build)

**Expected Log**:
```
[PGM Loop] Cycle #3: A4 reset sent at 14:23:45.123
(User unchecks "Log Verbose")
[PGM Loop] Config updated - Interval: 1000ms, Verbose: False, RegPoll: True
[DEBUG] [PGM Loop] Cycle #4: A4 command sent
[DEBUG] [PGM Loop] Cycle #5: A4 command sent
```

### Test 4: RPM Ratio Change in Online Mode

**Steps**:
1. Enter Online Mode
2. Observe RPM values (e.g., raw=1000 → displayed=1000 with ratio=1.0)
3. Change "RPM Ratio" to 2.0
4. Press Enter to save
5. **Verify**: Next reading shows doubled RPM (raw=1000 → displayed=2000)
6. **Verify**: Log shows: `[RPM Loop] RPM Ratio updated on-the-fly: 2.0`

**Expected Log**:
```
[RPM Loop] RPM Polling Task: STARTED (Dynamic config mode: RPM Ratio will update on-the-fly)
(raw=1000, ratio=1.0, displayed=1000)
(User changes to 2.0)
[RPM Loop] RPM Ratio updated on-the-fly: 2.0
(raw=1000, ratio=2.0, displayed=2000)
```

### Test 5: Rapid Config Changes

**Steps**:
1. Enter Programming Mode
2. Rapidly change "Reg Poll Intvl": 1000 → 500 → 2000 → 100
3. **Verify**: Each change logs once
4. **Verify**: Loop uses latest value immediately

**Expected Behavior**:
- Config change detection prevents duplicate logs
- Only logs when value actually changes
- Each cycle uses the most recent value from config

### Test 6: Configuration Persistence After Restart

**Steps**:
1. Change settings while mode is running
2. Verify changes take effect immediately
3. Exit mode
4. Close application
5. Reopen application
6. Check settings in GUI
7. **Verify**: Changed values are restored from `mxxxxConfiguration.json`

**Verification**:
```json
{
  "registerPollingIntervalMs": 500,  // Changed from 1000
  "isWdtVerbose": false,            // Changed from true
  "registerPollingEnabled": true,
  "rpmRatio": 2.0                   // Changed from 1.0
}
```

---

## Log Message Reference

### Configuration Change Messages

| Message | Trigger | Frequency |
|---------|---------|-----------|
| `[PGM Loop] Config updated - Interval: {ms}ms, Verbose: {bool}, RegPoll: {bool}` | Any config change | Once per change |
| `[RPM Loop] RPM Ratio updated on-the-fly: {ratio}` | RPM Ratio change | Once per change |

### Cycle Messages (Debug Level)

| Message | Level | Condition |
|---------|-------|-----------|
| `[PGM Loop] Cycle #{n} starting...` | Debug | Every cycle |
| `[PGM Loop] Cycle #{n}: A4 command sent` | Debug | Not verbose |
| `[PGM Loop] Cycle #{n}: A4 reset sent at {time}` | Info | Verbose enabled |
| `[PGM Loop] Cycle #{n}: Register read complete, CRC=0x{crc}` | Debug | Register polling enabled |
| `[PGM Loop] Cycle #{n}: Register polling disabled, skipping read` | Debug | Register polling disabled |

### Startup Messages

| Message | When |
|---------|------|
| `[PGM Loop] STARTED (Dynamic config mode: settings will update on-the-fly)` | Programming mode entry |
| `[RPM Loop] RPM Polling Task: STARTED (Dynamic config mode: RPM Ratio will update on-the-fly)` | Online mode entry |

---

## Comparison: Static vs Dynamic

### Static Configuration (Old Behavior)

| Aspect | Value |
|--------|-------|
| Config reads | 1 time (at loop start) |
| Change latency | ∞ (requires mode restart) |
| User experience | Poor (manual restart needed) |
| Log spam | Low |
| CPU overhead | ~0 ns/cycle |
| Memory overhead | 0 bytes |

### Dynamic Configuration (New Behavior)

| Aspect | Value |
|--------|-------|
| Config reads | Every cycle (~1/second) |
| Change latency | <1 second (next cycle) |
| User experience | Excellent (automatic) |
| Log spam | Low (change detection) |
| CPU overhead | ~20 ns/cycle (negligible) |
| Memory overhead | 14 bytes (negligible) |

**Verdict**: Dynamic configuration provides significantly better UX with negligible performance cost.

---

## API Reference

### IMxxxxConfigService

```csharp
public interface IMxxxxConfigService
{
    /// <summary>
    /// Current configuration (always returns latest values)
    /// </summary>
    MxxxxConfiguration CurrentConfig { get; }

    /// <summary>
    /// Save configuration to JSON file
    /// </summary>
    Task SaveAsync();
}
```

### MxxxxConfiguration Properties (Auto-Update Enabled)

```csharp
public class MxxxxConfiguration
{
    // ✅ Programming Mode - Auto-update enabled
    public int RegisterPollingIntervalMs { get; set; } = 1000;
    public bool IsWdtVerbose { get; set; } = true;
    public bool RegisterPollingEnabled { get; set; } = true;

    // ✅ Online Mode - Auto-update enabled
    public double RpmRatio { get; set; } = 1.0;

    // ℹ️ Pattern Parameters - Applied at mode entry only
    public int BaudRate { get; set; } = 9600;
    public int HighTimeMs { get; set; } = 1;
    public int LowTimeMs { get; set; } = 20;
    public int RetryCount { get; set; } = 3;
    public int RxTimeout { get; set; } = 1000;
    public int PwmFreqHz { get; set; } = 1000;
    public int PwmDutyPercent { get; set; } = 5;
    public int PwmDurationMs { get; set; } = 1000;
    public int WatchdogTimerValue { get; set; } = 10;
}
```

---

## Future Enhancements

### Potential Improvements

1. **Hot-reload for Pattern Parameters**
   - Current: Pattern params (baud, high, low) require mode restart
   - Future: Allow changing pattern parameters without restarting
   - Challenge: Requires sending new `pgm:` command mid-session

2. **Configuration Change Events**
   - Current: Each loop polls config
   - Future: `IMxxxxConfigService.ConfigChanged` event
   - Benefit: Reduce polling, only react to actual changes

3. **Visual Feedback in GUI**
   - Current: No indication when settings take effect
   - Future: Show "✓ Applied" checkmark after next cycle
   - UX: User knows exactly when change is active

4. **Config Validation**
   - Current: Invalid values silently ignored
   - Future: Show warning if value out of range
   - Example: Interval < 100ms might be too fast

5. **Preset Profiles**
   - Current: User must manually adjust all settings
   - Future: "Fast", "Normal", "Slow" preset buttons
   - Example: Fast = 500ms interval, verbose off

---

## Troubleshooting

### Problem: Config changes not taking effect

**Symptoms**: User changes setting but loop behavior unchanged

**Possible Causes**:
1. Configuration not saved (TextBox didn't trigger `LostFocus`)
2. Configuration file locked by another process
3. Service reading cached config instead of `CurrentConfig`

**Solution**:
1. Press Enter or Tab after editing TextBox
2. Check log for: `[PgmVM] Register Polling Interval updated: {value}ms`
3. Verify `configuration/mxxxxConfiguration.json` contains new value
4. Check loop log for: `[PGM Loop] Config updated - ...`

### Problem: Too much log spam

**Symptoms**: Console window flooded with messages

**Causes**:
- "Log Verbose" is enabled
- Log level set to Debug

**Solution**:
1. Uncheck "Log Verbose" checkbox (Row 6)
2. Config change will apply next cycle
3. Verify log switches to Debug level (hidden in Release)

### Problem: RPM calculation seems wrong after ratio change

**Symptoms**: RPM jumps unexpectedly after changing ratio

**Cause**: Old data points still in plot with old ratio

**Solution**:
- This is expected behavior
- New readings use new ratio correctly
- Old data points keep their original calculated values
- Clear plot to see consistent values with new ratio

---

## Related Documentation

- [REGISTER_POLLING_INTERVAL_FIX.md](REGISTER_POLLING_INTERVAL_FIX.md) - Register polling interval GUI addition
- [MXXXX_PROGRAMMING_BUTTON_FLOW.md](MXXXX_PROGRAMMING_BUTTON_FLOW.md) - Programming mode flow overview
- [OPT6_CONFIGURATION_ARCHITECTURE.md](OPT6_CONFIGURATION_ARCHITECTURE.md) - Configuration service architecture

---

## Commit Message Template

```
feat(mxxxx): implement dynamic configuration updates for programming/online modes

Problem:
- Settings (interval, verbose, polling, RPM ratio) required mode restart to take effect
- Poor user experience: must exit and re-enter mode for simple changes
- No on-the-fly adjustment capability

Solution:
- Move config reads inside loop (read every cycle instead of once at start)
- Add change detection to log only when settings actually change
- Update RPM ratio dynamically in Online mode
- Optimize logging: use Debug level for routine messages, Info for changes

Impact:
- Settings take effect within 1 second (next cycle)
- No mode restart needed for interval/verbose/polling/ratio changes
- Negligible performance overhead (~20 ns/cycle, 14 bytes memory)
- Reduced log spam with change detection

Affected Settings:
- registerPollingIntervalMs: ✅ Dynamic
- isWdtVerbose: ✅ Dynamic
- registerPollingEnabled: ✅ Dynamic
- rpmRatio: ✅ Dynamic

Files Modified:
- Services/Hardware/MxxxxOperationService.cs:
  - WatchdogAndRegisterPollingLoop(): Dynamic config reading (line 247-390)
  - RpmPollingLoop(): Dynamic RPM ratio update (line 477-530)

Build Status: ✅ 0 errors, 0 warnings
Testing: Manual verification of all 6 test scenarios
```

---

## Summary

✅ **All four settings now update dynamically**
- `registerPollingIntervalMs` - Updates next cycle
- `isWdtVerbose` - Updates next cycle
- `registerPollingEnabled` - Updates next cycle
- `rpmRatio` - Updates next cycle

✅ **Performance optimized**
- Change detection prevents log spam
- Negligible CPU/memory overhead
- Debug level for routine messages

✅ **User experience improved**
- No mode restart required
- Sub-second latency for changes
- Clear feedback in logs

✅ **Build status: Clean**
- 0 errors, 0 warnings
- All existing functionality preserved
