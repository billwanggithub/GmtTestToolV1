# MXXXX Programming Mode Enhancement Plan (Updated - Register Polling Fix)

## Change Summary
**Updated**: `RegisterPollingLoop` now reads **ALL registers from the "General" peripheral** (dynamically determined per chip), not just hardcoded 0x00-0x0F.

---

## Phase 4: Register Polling with CRC (UPDATED)

### 4.1 Add `GetGeneralPeripheralInfo()` Helper Method

**Location**: Add to `Services/Hardware/MxxxxOperationService.cs` (after constructor)

```csharp
/// <summary>
/// 獲取 General 周邊的資訊（基址和暫存器總數）
/// </summary>
/// <returns>Tuple (baseAddress, registerCount) 如果找不到則返回 null</returns>
private (int baseAddress, int registerCount)? GetGeneralPeripheralInfo()
{
    if (_strategy == null)
    {
        _logger.Warning("[RegPoll] Strategy not set, cannot determine General peripheral info");
        return null;
    }

    // 從 Strategy 獲取 ChipData
    if (_strategy is not MxxxxSpecificStrategy specificStrategy)
    {
        _logger.Warning("[RegPoll] Strategy is not MxxxxSpecificStrategy type");
        return null;
    }

    // 透過反射或公開屬性獲取 ChipData
    var chipDataField = typeof(MxxxxSpecificStrategy).GetField("_chipData",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    if (chipDataField == null)
    {
        _logger.Warning("[RegPoll] Cannot access _chipData field from strategy");
        return null;
    }

    var chipData = chipDataField.GetValue(specificStrategy) as ChipData;
    if (chipData == null || chipData.Peripherals == null)
    {
        _logger.Warning("[RegPoll] ChipData or Peripherals is null");
        return null;
    }

    // 尋找名為 "General" 的周邊
    var generalPeripheral = chipData.Peripherals
        .FirstOrDefault(p => p.Name.Equals("General", StringComparison.OrdinalIgnoreCase));

    if (generalPeripheral == null)
    {
        _logger.Warning("[RegPoll] General peripheral not found in chip definition");
        return null;
    }

    int baseAddress = generalPeripheral.BaseAddress;
    int registerCount = generalPeripheral.Registers?.Count ?? 0;

    if (registerCount == 0)
    {
        _logger.Warning("[RegPoll] General peripheral has no registers");
        return null;
    }

    _logger.Information($"[RegPoll] General peripheral found: BaseAddress=0x{baseAddress:X}, RegisterCount={registerCount}");
    return (baseAddress, registerCount);
}
```

### 4.2 Enhanced `RegisterPollingLoop()` (UPDATED)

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

    // 獲取 General 周邊資訊
    var generalInfo = GetGeneralPeripheralInfo();
    if (generalInfo == null)
    {
        _logger.Error("[RegPoll] Cannot determine General peripheral info, polling aborted");
        return;
    }

    int baseAddress = generalInfo.Value.baseAddress;
    int registerCount = generalInfo.Value.registerCount;

    _logger.Information($"[RegPoll] Polling {registerCount} registers starting from 0x{baseAddress:X2}");

    try
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                // 讀取 General 周邊的所有暫存器
                var data = await _protocol.ReadMultipleBytesAsync((byte)baseAddress, registerCount, token);

                if (data != null && data.Length == registerCount)
                {
                    // 計算 CRC-16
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

### 4.3 Alternative: Public Property Approach (RECOMMENDED)

**Better approach**: Add public property to `MxxxxSpecificStrategy` instead of reflection.

**Modify `Services/Hardware/MxxxSpecificStrategy.cs`**:

```csharp
public class MxxxxSpecificStrategy : IMxxxxSpecificStrategy
{
    private readonly IMxxxxProtocolService _protocol;
    private readonly ChipData _chipData;
    private readonly ILogger _logger;
    private double _rpmRatio = 1.0;

    // ✅ 新增：公開 ChipData 供外部查詢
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

**Then simplify `GetGeneralPeripheralInfo()`** in `MxxxxOperationService.cs`:

```csharp
/// <summary>
/// 獲取 General 周邊的資訊（基址和暫存器總數）
/// </summary>
private (int baseAddress, int registerCount)? GetGeneralPeripheralInfo()
{
    if (_strategy is not MxxxxSpecificStrategy specificStrategy)
    {
        _logger.Warning("[RegPoll] Strategy is not MxxxxSpecificStrategy type");
        return null;
    }

    var chipData = specificStrategy.ChipData;  // ✅ 直接存取公開屬性
    if (chipData?.Peripherals == null)
    {
        _logger.Warning("[RegPoll] ChipData or Peripherals is null");
        return null;
    }

    // 尋找名為 "General" 的周邊
    var generalPeripheral = chipData.Peripherals
        .FirstOrDefault(p => p.Name.Equals("General", StringComparison.OrdinalIgnoreCase));

    if (generalPeripheral == null)
    {
        _logger.Warning("[RegPoll] General peripheral not found in chip definition");
        return null;
    }

    int baseAddress = generalPeripheral.BaseAddress;
    int registerCount = generalPeripheral.Registers?.Count ?? 0;

    if (registerCount == 0)
    {
        _logger.Warning("[RegPoll] General peripheral has no registers");
        return null;
    }

    _logger.Information($"[RegPoll] General peripheral: Base=0x{baseAddress:X2}, Count={registerCount}");
    return (baseAddress, registerCount);
}
```

---

## Updated Summary

### Files to CREATE (3)
1. **`configuration/mxxxxConfiguration.json`** - All ProgrammingModeUserControl parameters except Pattern and Cascadable (EMBEDDED RESOURCE)
2. **`Models/MxxxxConfiguration.cs`** - Configuration model (11 existing + 4 new properties = 15 total)
3. **`Services/Infrastructure/MxxxxConfigService.cs`** - Config service following OPT-6 pattern

### Files to MODIFY (8) - **UPDATED COUNT**
1. **`GmtTestTool.csproj`** - Add embedded resource entry
2. **`Views/ProgrammingModeUserControl.xaml`** - Add 2 rows (4 fields): WDT Timer Value, RPM Ratio, Register Polling checkbox, CRC display
3. **`ViewModels/ProgrammingModeViewModel.cs`** - Load/save all config parameters, add WDT setup sequence, CRC subscription
4. **`Services/Hardware/MxxxxProtocolService.cs`** - Add SetWatchdogTimerAsync() method
5. **`Services/Hardware/MxxxxOperationService.cs`** - **UPDATED**: Add GetGeneralPeripheralInfo(), enhance RegisterPollingLoop to read all General registers
6. **`Services/Hardware/MxxxxSpecificStrategy.cs`** - **UPDATED**: Add public ChipData property, add RPM ratio support
7. **`Services/Infrastructure/ServiceCollectionExtensions.cs`** - Register MxxxxConfigService
8. **`Services/Interfaces/IMxxxxSpecificStrategy.cs`** - **NEW**: Optional, add ChipData property to interface if needed

---

## Register Polling Behavior (UPDATED)

### Before (Hardcoded)
```csharp
// ❌ 只讀取固定的 0x00-0x0F (16 bytes)
var data = await _protocol.ReadMultipleBytesAsync(0x00, 16, token);
```

### After (Dynamic)
```csharp
// ✅ 從晶片定義動態決定
// 例如：M8322CA 的 General 周邊有 128 個暫存器 (0x00-0x7F)
var generalInfo = GetGeneralPeripheralInfo();
var data = await _protocol.ReadMultipleBytesAsync(
    (byte)generalInfo.baseAddress,
    generalInfo.registerCount,
    token);
```

### Examples by Chip

| Chip | General Peripheral | Base Address | Register Count | Read Range |
|------|-------------------|--------------|----------------|------------|
| M8322CA | General | 0x00 | 128 | 0x00-0x7F |
| M8421AA | General | 0x00 | 96 | 0x00-0x5F |
| M8314AA | General | 0x00 | 64 | 0x00-0x3F |
| G8202P | General | 0x00 | 48 | 0x00-0x2F |

*Note: Actual values depend on JSON chip definition files*

---

## Testing Checklist (UPDATED)

### Register Polling (UPDATED)
- [ ] Polling disabled when checkbox unchecked
- [ ] Polling enabled when checkbox checked
- [ ] **Reads ALL registers from General peripheral** (not hardcoded 16 bytes)
- [ ] **Different chips read different register counts** based on JSON definition
- [ ] CRC-16 calculation correct (verify with known data)
- [ ] CRC display updates in real-time
- [ ] Polling interval respects RegisterPollingIntervalMs
- [ ] **Log shows correct base address and register count** on startup
- [ ] **Handles chips without General peripheral gracefully** (warning log, no crash)

### Chip-Specific Tests
- [ ] M8322CA: Reads 128 registers from 0x00-0x7F
- [ ] M8421AA: Reads 96 registers from 0x00-0x5F
- [ ] M8314AA: Reads 64 registers from 0x00-0x3F
- [ ] Verify CRC changes when registers are written

---

## Implementation Notes

### Why Dynamic Reading?

1. **Scalability**: Different MXXXX chips have different numbers of registers in the General peripheral
2. **Accuracy**: Hardcoding 0x00-0x0F only works for chips with small register maps
3. **Maintainability**: JSON chip definitions are the single source of truth
4. **Future-proof**: New chips automatically work without code changes

### CRC Calculation Scope

The CRC is calculated over **all registers in the General peripheral**, providing a checksum that detects any changes in the chip's configuration state.

**Use cases**:
- Detect if chip configuration has changed unexpectedly
- Verify configuration integrity after batch writes
- Monitor for hardware errors or glitches
- Compare configurations between multiple chips

### Performance Considerations

- **Large register maps**: Some chips may have 128+ registers
- **Read time**: ~10-50ms per bulk read (depends on baud rate and protocol)
- **Default polling interval**: 1000ms (configurable)
- **CPU usage**: Minimal (event-driven, no busy-waiting)

---

**Last Updated**: 2026-02-05 (Register Polling Update)
**Maintainer**: Development Team
