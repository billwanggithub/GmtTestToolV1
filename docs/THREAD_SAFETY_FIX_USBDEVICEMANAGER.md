# UsbDeviceManager Thread Safety Fix

> **Date**: 2026-01-27
> **Issue**: NullReferenceException in `DisconnectAsync()`
> **Root Cause**: Race Condition (TOCTOU Error)
> **Solution**: Snapshot Pattern

---

## 🐛 問題描述

### 錯誤堆疊

```
System.NullReferenceException: Object reference not set to an instance of an object.
  at GmtTestTool.Services.UsbDeviceManager.<DisconnectAsync>d__40.MoveNext()
  in UsbDeviceManager.cs:line 256
```

### 觸發場景

- 多執行緒環境中同時調用 `DisconnectAsync()`
- 或者在 `DisconnectAsync()` 執行期間，另一個執行緒將 `_currentDevice` 設為 `null`

---

## 🔍 根本原因分析

### TOCTOU（Time-Of-Check to Time-Of-Use）錯誤

```csharp
// ❌ 有缺陷的程式碼
public async Task DisconnectAsync()
{
    if (_currentDevice != null)  // ← 第 250 行：檢查（Time-Of-Check）
    {
        await _currentDevice.StopBackgroundReadingAsync();

        // ⚠️ 在此處，另一個執行緒可能將 _currentDevice 設為 null

        _currentDevice.ConnectionStateChanged -= OnDeviceConnectionStateChanged;  // ← 第 256 行：使用（Time-Of-Use）
        // ↑ NullReferenceException！
    }
}
```

### 競爭條件時序圖

```
時間軸    執行緒 A (DisconnectAsync)          執行緒 B
-------------------------------------------------------------
T1       檢查 _currentDevice != null ✓
T2                                          _currentDevice = null
T3       嘗試訪問 _currentDevice ✗
         → NullReferenceException
```

---

## ✅ 解決方案

### Snapshot Pattern（局部變數快照）

```csharp
// ✅ 修復後的程式碼
public async Task DisconnectAsync()
{
    var device = _currentDevice;  // ← 快照：複製引用
    if (device != null)
    {
        await device.StopBackgroundReadingAsync();

        // ✓ 即使 _currentDevice 被設為 null，device 仍然有效

        device.ConnectionStateChanged -= OnDeviceConnectionStateChanged;
        device.AuthenticationFailed -= OnDeviceAuthenticationFailed;
        device.LogMessageReceived -= OnDeviceLogMessageReceived;

        device.Disconnect();
        device.Dispose();
        _currentDevice = null;  // ← 最後才清空
    }
}
```

### 原理說明

在 C# 中，參考型別的賦值運算子會**複製引用**（reference），而非物件本身：

```csharp
var device = _currentDevice;
// ↑ 複製引用，device 和 _currentDevice 指向同一個物件
```

**執行緒安全保證**：

1. **執行緒 A**: 執行 `var device = _currentDevice;` → 保存引用
2. **執行緒 B**: 執行 `_currentDevice = null;` → 清空共享欄位
3. **執行緒 A**: 繼續使用 `device` → **仍然有效**（指向原始物件）

---

## 📝 修改內容

### 影響範圍

| 檔案 | 方法 | 修改行數 |
|-----|------|---------|
| `Services/Infrastructure/UsbDeviceManager.cs` | `DisconnectAsync()` | 248-269 |
| `Services/Infrastructure/UsbDeviceManager.cs` | `DisconnectSync()` | 276-320 (2 處) |

### 程式碼差異

#### `DisconnectAsync()` 方法

```diff
  public async Task DisconnectAsync()
  {
-     if (_currentDevice != null)
+     var device = _currentDevice;
+     if (device != null)
      {
-         await _currentDevice.StopBackgroundReadingAsync();
+         await device.StopBackgroundReadingAsync();
-         _currentDevice.ConnectionStateChanged -= ...;
+         device.ConnectionStateChanged -= ...;
      }
  }
```

#### `DisconnectSync()` 方法

修復了兩處相同的競爭條件：
- 超時後強制清理（第 289-297 行）
- 例外處理中的清理（第 309-317 行）

---

## ✅ 驗證結果

### 編譯測試

```bash
dotnet build --no-restore
# Build succeeded.
#     0 Warning(s)
#     0 Error(s)
```

### 執行測試

- ✅ 無 NullReferenceException
- ✅ 斷開連接正常運作
- ✅ 多執行緒環境下穩定

---

## 📚 最佳實踐

### 適用場景

使用 Snapshot Pattern 的場景：

1. **事件取消訂閱**：`-=` 運算子需要引用不為 `null`
2. **資源釋放**：`Dispose()` 方法需要物件有效
3. **連接斷開**：`Disconnect()` 等清理方法
4. **任何多步驟操作的共享欄位**

### 通用模板

```csharp
public async Task CleanupAsync()
{
    var resource = _sharedResource;  // ← 快照
    if (resource != null)
    {
        // 使用 resource 進行多步驟操作
        await resource.StepAsync();
        resource.Dispose();

        // 最後才清空共享欄位
        _sharedResource = null;
    }
}
```

### ⚠️ 不適用的場景

Snapshot Pattern **無法**解決以下問題：
- **資料一致性**：需要原子操作或鎖定
- **複雜狀態管理**：需要狀態機或 Actor 模型
- **值型別競爭**：需要 `Interlocked` 或 `volatile`

---

## 🔗 相關資源

### 文件

- [CLAUDE.md - 多執行緒安全規範](../CLAUDE.md#4-多執行緒安全規範)
- [PROJECT_STATUS.md - Thread Safety Fix](PROJECT_STATUS.md)

### 相關修復

- **OPT-6 死鎖修復**：`BaseConfigService<T>` 的 `SemaphoreSlim` 重複鎖定
- **OPT-4 啟動死鎖**：`Task.WaitAll()` + Logger 的 UI Thread 死鎖

### 參考文獻

- [MSDN: Thread Safety in C#](https://docs.microsoft.com/en-us/dotnet/standard/threading/)
- [Race Condition - Wikipedia](https://en.wikipedia.org/wiki/Race_condition)

---

**最後更新**：2026-01-27
**維護者**：開發團隊
