# MXXXX Programming Mode Enhancement Plan (Final - Corrected)

## Change Summary
**Corrected**: `RegisterPollingLoop` reads ALL registers from the peripheral with `tag: "General"` (not by name).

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

**Location**: Insert after line 311 in `Services/Hardware/MxxxOperationService.cs`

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

## Key Correction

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
int registerCount = generalPeripheral.Registers.Count;  // e.g., 128

// Step 3: Read all registers starting from base address
var data = await _protocol.ReadMultipleBytesAsync(
    (byte)baseAddress,    // Start: 0x00
    registerCount,        // Length: 128 bytes
    token
);

// Step 4: Calculate CRC over all read bytes
ushort crc = CalculateCrc16(data);  // CRC-16 over 128 bytes
```

### Examples by Chip (Based on tag="General")

| Chip | Peripheral Name | Tag | Base Address | Register Count | Read Range |
|------|----------------|-----|--------------|----------------|------------|
| M8322CA | General | **General** | 0x00 | 16 | 0x00-0x0F |
| M8421AA | General | **General** | 0x00 | 16 | 0x00-0x0F |
| M8314AA | General | **General** | 0x00 | 12 | 0x00-0x0B |
| M8160AA | General | **General** | 0x00 | 18 | 0x00-0x11 |
| G8202P | General | **General** | 0x00 | 46 | 0x00-0x2D |
| G8202L | General | **General** | 0x00 | 64 | 0x00-0x3F |

*Note: Peripheral name can be anything, but tag must be "General". Values verified from actual JSON files.*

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

## Testing Checklist (Updated)

### Register Polling Verification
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

---

## Summary of Changes from Previous Plan

| Aspect | Before | After |
|--------|--------|-------|
| **Search criterion** | `p.Name == "General"` | `p.Tag == "General"` |
| **Null check** | Only checked Name | Checks Tag for null |
| **Log message** | "General peripheral not found" | "Peripheral with tag='General' not found" |
| **Flexibility** | Name-dependent (breaks if localized) | Tag-dependent (robust) |

---

## Files to MODIFY (Updated Count: 8)

1. **`GmtTestTool.csproj`** - Add embedded resource entry
2. **`Views/ProgrammingModeUserControl.xaml`** - Add 2 rows (4 fields)
3. **`ViewModels/ProgrammingModeViewModel.cs`** - Load/save config, WDT setup, CRC subscription
4. **`Services/Hardware/MxxxxProtocolService.cs`** - Add SetWatchdogTimerAsync()
5. **`Services/Hardware/MxxxxOperationService.cs`** - Add GetGeneralPeripheralInfo() (search by tag), enhance RegisterPollingLoop
6. **`Services/Hardware/MxxxxSpecificStrategy.cs`** - Add public ChipData property, RPM ratio
7. **`Services/Infrastructure/ServiceCollectionExtensions.cs`** - Register MxxxxConfigService
8. **`Services/Interfaces/IMxxxxSpecificStrategy.cs`** - (Optional) Add ChipData property to interface

---

**Last Updated**: 2026-02-05 (Corrected to search by tag="General")
**Maintainer**: Development Team
