# Deadlock Fix: SendRawUartByteAsync

## Date
2026-02-05

## Problem

The MXXXX programming loop was hanging immediately when trying to send the A4 watchdog reset command. Console logs showed:

```
[20:13:06.630] [PGM Loop] Cycle #1 starting...
[20:13:06.631] [PGM Loop] Cycle #1: Sending A4 command...
```

No further output appeared, indicating a hang or deadlock.

## Root Cause

**Semaphore Re-entrance Deadlock**

The issue was caused by attempting to acquire the same `SemaphoreSlim` twice from the same execution path:

1. `SetWatchdogTimerAsync()` acquires `_lock` (line 418)
2. Inside, it calls `await SendRawUartByteAsync(0xA4, ...)` (line 433)
3. `SendRawUartByteAsync()` tries to acquire `_lock` again (line 476)
4. **Deadlock!** `SemaphoreSlim` is not re-entrant, so it blocks forever waiting for itself

Similarly, the polling loop calling `SendRawUartByteAsync()` would also hang for the same reason if it's called from within a locked context.

### Why This Matters

From CLAUDE.md Section 4.5 (Multi-threading Safety):

> **重要警告**：
> - `SemaphoreSlim` **不是可重入鎖**（non-recursive lock）
> - 同一個執行緒不能兩次獲取同一個 `SemaphoreSlim`
> - 使用 "Core" 模式分離帶鎖和不帶鎖的實現

This is a fundamental property of `SemaphoreSlim` in .NET. Unlike traditional recursive locks (`lock` keyword or `Monitor`), a semaphore cannot be re-acquired by the same thread that already holds it.

## Solution

Implemented the **"Core" pattern** to separate lock-acquiring and non-lock-acquiring implementations:

### Changes to `MxxxxProtocolService.cs`

#### 1. Created Core Version (No Lock)

```csharp
/// <summary>
/// 發送原始 UART 命令位元組（透過 UART:setb 格式）- Core 版本（無鎖）
/// 用於在已獲取鎖的上下文中調用
/// </summary>
private async Task SendRawUartByteAsyncCore(byte data, CancellationToken cancellationToken, bool silent)
{
    string command = $"UART:setb:1\n{data:X2}\n";
    await _transport.SendCommandAsync(command, silent, cancellationToken);

    if (!silent)
    {
        _logger.Debug($"發送原始 UART 位元組: 0x{data:X2}");
    }
}
```

#### 2. Updated Public Method to Use Core

```csharp
/// <summary>
/// 發送原始 UART 命令位元組（透過 UART:setb 格式）
/// 用於直接發送 A0-A9 命令
/// </summary>
public async Task SendRawUartByteAsync(byte data, CancellationToken cancellationToken = default, bool silent = false)
{
    await _lock.WaitAsync(cancellationToken);
    try
    {
        await SendRawUartByteAsyncCore(data, cancellationToken, silent);
    }
    finally
    {
        _lock.Release();
    }
}
```

#### 3. Updated SetWatchdogTimerAsync to Use Core

```csharp
public async Task SetWatchdogTimerAsync(byte timerValue, CancellationToken cancellationToken = default)
{
    await _lock.WaitAsync(cancellationToken);
    try
    {
        // ... WDT setup code ...

        // 發送 A4 命令重置 WDT 確認設置成功（使用 Core 版本避免死鎖）
        await SendRawUartByteAsyncCore(0xA4, cancellationToken, silent: false);

        _logger.Information("[SetWDT] Watchdog Timer 設置完成並已重置");
    }
    finally
    {
        _lock.Release();
    }
}
```

## Design Pattern: Core Method Pattern

This pattern is documented in CLAUDE.md and is essential for preventing deadlocks with non-reentrant locks:

**Pattern Structure:**

```csharp
// Public method: Acquires lock
public async Task MethodAsync(...)
{
    await _lock.WaitAsync(cancellationToken);
    try
    {
        await MethodAsyncCore(...);  // Call core without lock
    }
    finally
    {
        _lock.Release();
    }
}

// Core method: No lock acquisition
private async Task MethodAsyncCore(...)
{
    // Actual implementation
}
```

**When to Use:**

- When a method needs to be called both externally (needs lock) and internally (already has lock)
- When building higher-level methods that compose multiple operations under a single lock
- When implementing IDisposable patterns that need to clean up locked resources

## Testing

**Build Status:** ✅ Succeeded (0 warnings, 0 errors)

**Expected Behavior After Fix:**

1. WDT initialization should complete without hanging
2. Programming loop should successfully send A4 commands
3. Console should show:
   ```
   [PGM Loop] Cycle #1: Sending A4 command...
   [PGM Loop] Cycle #1: A4 command sent successfully
   [PGM Loop] Cycle #2: Sending A4 command...
   ... (continues)
   ```

## Related Issues

- **OPT-6 Deadlock Fix** (`BaseConfigService.cs`): Similar semaphore re-entrance issue with SaveAsync
- **UsbDeviceManager Thread Safety Fix** (2026-01-27): Different issue (TOCTOU race condition)

## References

- CLAUDE.md Section 4.5: Multi-threading Safety
- OPT6_CONFIGURATION_ARCHITECTURE.md: Core pattern usage examples
- `Services/Hardware/MxxxxProtocolService.cs`: Implementation location

## Lessons Learned

1. **Always use Core pattern with SemaphoreSlim**: When methods need to call each other, separate lock-acquiring and core implementations
2. **Test lock acquisition paths**: Verify call chains don't acquire the same lock twice
3. **Prefer explicit locks over nested calls**: When possible, acquire lock once at the highest level and use core methods throughout
4. **Document lock requirements**: Clearly mark which methods expect caller to hold locks

## Author

Claude Code (assisted by user debugging)
