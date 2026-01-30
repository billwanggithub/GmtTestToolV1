# MXXXX User Mode Logging Privacy

**Version:** 1.0
**Date:** 2026-01-30
**Status:** ✅ Implemented

---

## 📋 Overview

This document describes the **register logging privacy feature** implemented for MXXXX chip family in User Mode. This feature automatically hides register addresses and values from log messages to protect sensitive information when the application is operated in User Mode.

---

## 🎯 Purpose

### Problem Statement

In production environments, MXXXX chips may contain sensitive register configurations that should not be exposed in log files when used by general users. However, engineers still need access to detailed register information for debugging.

### Solution

Implement **conditional logging** that:
- ✅ Hides register addresses and values in **MXXXX chips + User Mode**
- ✅ Shows full register details in **BackDoor Mode** and **Engineering Mode**
- ✅ Does not affect other chip families (GXXXX, etc.)
- ✅ Maintains operation success/failure visibility

---

## 🔧 Technical Implementation

### Architecture

```
RegisterViewViewModel
    ↓
ShouldHideRegisterDetails()
    ↓
Check: Is MXXXX chip? AND Is User Mode?
    ↓
Yes → Log register name only
No  → Log full address and value
```

### Core Detection Logic

**File:** `ViewModels/RegisterViewViewModel.cs`

```csharp
/// <summary>
/// 檢查是否應該隱藏暫存器位址和數值的日誌（僅適用於 MXXXX 晶片在 User Mode）
/// </summary>
private bool ShouldHideRegisterDetails()
{
    // 檢查是否為 MXXXX 晶片
    bool isMxxxxChip = MainViewModel?.CurrentFamilyViewModel is Families.MxxxxViewModel;

    // 檢查是否為 User Mode
    bool isUserMode = _operationModeService.CurrentMode == OperationMode.UserMode;

    // 僅在 MXXXX 晶片 + User Mode 時隱藏
    return isMxxxxChip && isUserMode;
}
```

### Dependencies

- **MainViewModel.CurrentFamilyViewModel**: Provides chip family detection
- **IOperationModeService.CurrentMode**: Provides current operation mode
- **Families.MxxxxViewModel**: Type check for MXXXX chip family

---

## 📊 Logging Behavior Matrix

| Chip Family | Operation Mode | Register Address | Register Value | Example Log Message |
|-------------|----------------|------------------|----------------|---------------------|
| **MXXXX** | User Mode | ❌ Hidden | ❌ Hidden | `[R] 讀取暫存器 REG_CTRL` |
| **MXXXX** | BackDoor Mode | ✅ Visible | ✅ Visible | `[R] 讀取 0x0010 = 0x5A` |
| **MXXXX** | Engineering Mode | ✅ Visible | ✅ Visible | `[R] 讀取 0x0010 = 0x5A` |
| **GXXXX** | Any Mode | ✅ Visible | ✅ Visible | `[R] 讀取 0x0010 = 0x5A` |
| **Other** | Any Mode | ✅ Visible | ✅ Visible | `[R] 讀取 0x0010 = 0x5A` |

---

## 🛠️ Modified Operations

### 1. Manual Read Operation

**Location:** `RegisterViewViewModel.ReadSingleRegister()` (~line 3076)

```csharp
// MXXXX 晶片在 User Mode 下隱藏位址和數值
if (ShouldHideRegisterDetails())
{
    _logger.Information($"[R] 讀取暫存器 {registerItem.Register.Name}");
}
else
{
    _logger.Information($"[R] 讀取 0x{address:X} = 0x{hardwareValue:X}");
}
```

**Example Logs:**
- User Mode (MXXXX): `[R] 讀取暫存器 CTRL_REG`
- Other Modes: `[R] 讀取 0x0010 = 0x5A3C`

---

### 2. Manual Write Operation

**Location:** `RegisterViewViewModel.WriteSingleRegister()` (~line 3140)

```csharp
// MXXXX 晶片在 User Mode 下隱藏位址和數值
if (ShouldHideRegisterDetails())
{
    _logger.Information($"[W] 寫入暫存器 {registerItem.Register.Name}");
}
else
{
    _logger.Information($"[W] 寫入 0x{address:X} = 0x{value:X}");
}
```

**Example Logs:**
- User Mode (MXXXX): `[W] 寫入暫存器 MOTOR_SPEED`
- Other Modes: `[W] 寫入 0x0020 = 0x1234`

---

### 3. AutoWrite Operation

**Location:** `RegisterViewViewModel.PerformAutoWriteIfNeeded()` (~line 3625)

```csharp
// MXXXX 晶片在 User Mode 下隱藏位址和數值
if (ShouldHideRegisterDetails())
{
    _logger.Debug($"[AutoWrite] 寫入暫存器 {register.Name}");
}
else
{
    _logger.Debug($"[AutoWrite] 寫入 0x{address:X} = 0x{value:X}");
}
```

**Example Logs:**
- User Mode (MXXXX): `[AutoWrite] 寫入暫存器 PWM_DUTY`
- Other Modes: `[AutoWrite] 寫入 0x0030 = 0xABCD`

**Note:** Debug level logs are automatically disabled in User Mode (see OPT-4).

---

### 4. AutoVerify Operations

**Location:** `RegisterViewViewModel.VerifyRegisterWrite()` (~lines 3661, 3666, 3673)

#### 4.1 Verification Read

```csharp
if (ShouldHideRegisterDetails())
{
    _logger.Debug($"[AutoVerify] 讀取暫存器 {register.Name} 以驗證寫入");
}
else
{
    _logger.Debug($"[AutoVerify] 讀取 0x{address:X} 以驗證寫入");
}
```

#### 4.2 Verification Success

```csharp
if (ShouldHideRegisterDetails())
{
    _logger.Debug($"[AutoVerify] 驗證成功: {register.Name}");
}
else
{
    _logger.Debug($"[AutoVerify] 驗證成功: 0x{address:X} = 0x{readbackValue:X}");
}
```

#### 4.3 Verification Failure

```csharp
if (ShouldHideRegisterDetails())
{
    _logger.Warning($"[AutoVerify] 驗證失敗: {register.Name}");
}
else
{
    _logger.Warning($"[AutoVerify] 驗證失敗: 寫入=0x{writtenValue:X}, 讀回=0x{readbackValue:X}");
}
```

**Example Logs:**

| Scenario | User Mode (MXXXX) | Other Modes |
|----------|-------------------|-------------|
| Verify Read | `[AutoVerify] 讀取暫存器 SPEED_CTRL 以驗證寫入` | `[AutoVerify] 讀取 0x0040 以驗證寫入` |
| Verify Success | `[AutoVerify] 驗證成功: SPEED_CTRL` | `[AutoVerify] 驗證成功: 0x0040 = 0xFF00` |
| Verify Fail | `[AutoVerify] 驗證失敗: SPEED_CTRL` | `[AutoVerify] 驗證失敗: 寫入=0xFF00, 讀回=0x0000` |

---

## 🔒 Security Considerations

### What is Protected

✅ **Register Addresses**: Physical memory locations are hidden
✅ **Register Values**: Data written/read from hardware is hidden
✅ **Peripheral Base Addresses**: Calculated addresses are not logged

### What is Still Visible

✅ **Register Names**: Functional names (e.g., "MOTOR_SPEED") are shown
✅ **Operation Success/Failure**: Users can see if operations completed
✅ **Verification Results**: Users can see if AutoVerify passed/failed
✅ **Status Messages**: UI feedback remains unchanged

### Rationale

- **Register names** are necessary for users to understand what they're configuring
- **Success/failure** information is essential for debugging user workflows
- **Address/value hiding** prevents reverse engineering or unauthorized memory access

---

## 🧪 Testing Guide

### Test Matrix

| Test Case | Chip | Mode | Expected Behavior |
|-----------|------|------|-------------------|
| TC-01 | MXXXX (M8322CA) | User Mode | Register names only, no addresses/values |
| TC-02 | MXXXX (M8421) | BackDoor Mode | Full addresses and values visible |
| TC-03 | MXXXX (M8322CA) | Engineering Mode | Full addresses and values visible |
| TC-04 | GXXXX (G1234) | User Mode | Full addresses and values visible |
| TC-05 | Generic Chip | User Mode | Full addresses and values visible |

### Manual Test Procedure

1. **Setup**
   ```
   - Launch GmtTestTool
   - Connect to USB device
   - Select MXXXX chip (e.g., M8322CA)
   ```

2. **Test User Mode (TC-01)**
   ```
   - Set Operation Mode: User Mode
   - Perform manual read ([R] button) → Check log shows register name only
   - Perform manual write ([W] button) → Check log shows register name only
   - Enable AutoWrite → Modify register → Check DEBUG log (if enabled)
   - Enable AutoVerify → Perform write → Check verification log
   ```

3. **Test BackDoor Mode (TC-02)**
   ```
   - Set Operation Mode: BackDoor Mode
   - Perform same operations as TC-01
   - Verify all logs show full addresses and values
   ```

4. **Test Engineering Mode (TC-03)**
   ```
   - Set Operation Mode: Engineering Mode
   - Perform same operations as TC-01
   - Verify all logs show full addresses and values
   ```

5. **Test Other Chips (TC-04, TC-05)**
   ```
   - Select GXXXX chip or Generic chip
   - Set User Mode
   - Verify all logs show full addresses and values (no hiding)
   ```

### Automated Test (Recommended)

```csharp
[Fact]
public void ShouldHideRegisterDetails_MxxxxUserMode_ReturnsTrue()
{
    // Arrange
    var mainViewModel = CreateMainViewModelWithMxxxxChip();
    var operationModeService = CreateUserModeService();
    var registerViewModel = new RegisterViewViewModel(...);
    registerViewModel.MainViewModel = mainViewModel;

    // Act
    var result = registerViewModel.ShouldHideRegisterDetails();

    // Assert
    Assert.True(result);
}

[Fact]
public void ShouldHideRegisterDetails_MxxxxEngineeringMode_ReturnsFalse()
{
    // Arrange
    var mainViewModel = CreateMainViewModelWithMxxxxChip();
    var operationModeService = CreateEngineeringModeService();
    var registerViewModel = new RegisterViewViewModel(...);

    // Act
    var result = registerViewModel.ShouldHideRegisterDetails();

    // Assert
    Assert.False(result);
}

[Fact]
public void ShouldHideRegisterDetails_GxxxxUserMode_ReturnsFalse()
{
    // Arrange
    var mainViewModel = CreateMainViewModelWithGxxxxChip();
    var operationModeService = CreateUserModeService();
    var registerViewModel = new RegisterViewViewModel(...);

    // Act
    var result = registerViewModel.ShouldHideRegisterDetails();

    // Assert
    Assert.False(result);
}
```

---

## 📝 Related Documentation

- **Operation Mode System**: See `Models/OperationMode.cs` and `Services/Interfaces/IOperationModeService.cs`
- **Chip Family Architecture**: See `docs/OPT2_README.md` (Template Method Pattern)
- **Logging Infrastructure**: See `Services/Logger.cs` and `docs/OPT4_DEADLOCK_FIX.md`
- **Multi-Chip Mode**: See `docs/LOG_VERBOSITY_FIX_2026-01-29.md`

---

## 🔄 Future Enhancements

### Potential Improvements

1. **Configurable Privacy Levels**
   - Allow users to customize which information to hide (address only, value only, both)
   - Store preferences in `appsettings.json`

2. **Encrypted Log Export**
   - Add encryption for exported log files containing sensitive data
   - See existing XOR encryption in `Services/Logger.cs` (v3.7.0)

3. **Audit Trail**
   - Log mode switches (User → Engineering) for security auditing
   - Track who accessed sensitive information (requires user authentication)

4. **Per-Peripheral Privacy Control**
   - Mark specific peripherals as "sensitive" in JSON definitions
   - Hide only tagged peripherals regardless of chip family

---

## 📞 Support

### Known Issues

- **None reported** (as of 2026-01-30)

### Troubleshooting

#### Issue: Logs still show addresses in User Mode

**Check:**
1. Verify chip family is MXXXX (`MainViewModel.CurrentFamilyViewModel is MxxxxViewModel`)
2. Verify operation mode is User Mode (`Menu → Options → Operation Mode`)
3. Check log file encryption (User Mode logs may be XOR encrypted - see v3.7.0)

**Debug Steps:**
```csharp
// Add temporary debug logging in ShouldHideRegisterDetails()
_logger.Debug($"ChipFamily: {MainViewModel?.CurrentFamilyViewModel?.GetType().Name}");
_logger.Debug($"OperationMode: {_operationModeService.CurrentMode}");
_logger.Debug($"ShouldHide: {ShouldHideRegisterDetails()}");
```

#### Issue: Cannot debug because logs are too minimal

**Solution:**
- Switch to **BackDoor Mode** or **Engineering Mode** to see full register details
- Or select a different chip family (non-MXXXX) temporarily for debugging

---

## 🎓 Design Principles Applied

### Single Responsibility Principle (SRP)
- `ShouldHideRegisterDetails()` has one job: determine privacy requirement
- Logging logic separated from business logic

### Open/Closed Principle (OCP)
- Easy to extend for new chip families without modifying existing code
- Add new conditions by checking `CurrentFamilyViewModel` type

### Dependency Inversion Principle (DIP)
- Depends on `IOperationModeService` interface, not concrete implementation
- Uses polymorphism for chip family detection (`is MxxxxViewModel`)

### Don't Repeat Yourself (DRY)
- Single helper method used across 5 logging locations
- Centralized decision logic avoids inconsistencies

---

## 📄 Version History

| Version | Date | Author | Changes |
|---------|------|--------|---------|
| 1.0 | 2026-01-30 | Development Team | Initial implementation |

---

**Document Status:** ✅ Complete
**Build Status:** ✅ Passing (0 warnings, 0 errors)
**Hardware Test Status:** ⏳ Pending
