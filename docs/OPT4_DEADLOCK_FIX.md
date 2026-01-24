# OPT-4: Startup Deadlock Fix

> **Date**: 2026-01-24  
> **Status**: ✅ Fixed  
> **Priority**: P0 (Critical)  
> **Commits**: fec98db, b4c6e52

---

## 問題描述

### 症狀

應用程式啟動時在 `App.xaml.cs` line 96 (`Task.WaitAll()`) 處無限期卡住:

```csharp
// App.xaml.cs lines 92-103
try
{
    Task.WaitAll(startupTasks.ToArray());  // ⚠️ 永久卡住
}
catch (AggregateException ex)
{
    System.Diagnostics.Debug.WriteLine($"OPT-4 啟動任務發生錯誤: {string.Join(", ", ex.InnerExceptions.Select(e => e.Message))}");
}
```

**觀察到的行為**:
- 進程啟動後持續運行,但視窗永不顯示
- CPU 使用率正常,無崩潰
- 日誌檔案為空 (0 bytes)
- 無任何錯誤訊息

---

## 根本原因分析

### 經典的 WPF 非同步死鎖模式

```
┌─────────────────────────────────────────────────┐
│ UI Thread (STA Thread)                          │
│ ┌─────────────────────────────────────────────┐ │
│ │ App.OnStartup()                             │ │
│ │   ↓                                         │ │
│ │ Task.WaitAll(startupTasks)  ← 阻塞 UI Thread │ │
│ │   │                                         │ │
│ │   └─ 等待 Background Tasks...               │ │
│ └─────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────┘
          ↑ 需要 UI Thread                ↓
          │                              │
┌─────────────────────────────────────────────────┐
│ Background Thread (Task.Run)                    │
│ ┌─────────────────────────────────────────────┐ │
│ │ RegistryCacheService.InitializeAsync()      │ │
│ │   ↓                                         │ │
│ │ Logger.Information("完成")                   │ │
│ │   ↓                                         │ │
│ │ ConsoleViewModel.WriteLine() ← 需要 UI Thread│ │
│ │   ↓                                         │ │
│ │ Dispatcher.Invoke() ← 等待 UI Thread...     │ │
│ └─────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────┘
```

### 死鎖循環依賴

1. **UI Thread**: 執行 `Task.WaitAll()` 同步等待啟動任務,**阻塞 UI Thread**
2. **Background Task**: 執行 `RegistryCacheService.InitializeAsync()`
3. **Logger Call**: 調用 `Logger.Information()` 記錄訊息
4. **ViewModel Update**: Logger 嘗試更新 `ConsoleViewModel`
5. **Dispatcher Invoke**: 需要 Marshal 回 UI Thread 執行
6. **UI Thread Blocked**: UI Thread 被 `Task.WaitAll()` 阻塞無法響應
7. **Deadlock**: Background Task 等待 UI Thread,UI Thread 等待 Background Task

### 問題程式碼位置

**File**: `Services/Infrastructure/RegistryCacheService.cs` (Lines 121, 125, 130)

```csharp
public async Task InitializeAsync()
{
    // ... 初始化邏輯 ...
    
    if (await Task.WhenAny(readTask, Task.Delay(500)).ConfigureAwait(false) == readTask)
    {
        var result = await readTask.ConfigureAwait(false);
        foreach (var kvp in result)
        {
            _cache[kvp.Key] = kvp.Value;
        }
        _isInitialized = true;
        Logger.Information($"Registry 快取初始化完成，載入 {result.Count} 個項目");  // ⚠️ 死鎖風險
    }
    else
    {
        Logger.Warning("Registry 快取初始化超時，將使用預設值");  // ⚠️ 死鎖風險
    }
    
    catch (Exception ex)
    {
        Logger.Error($"Registry 快取初始化失敗: {ex.Message}");  // ⚠️ 死鎖風險
    }
}
```

**File**: `Services/Infrastructure/SystemPowerService.cs` (Lines 35, 42, 47)

```csharp
public void PreventSleep()
{
    try
    {
        _logger.Information("正在設定系統電源狀態：防止休眠與螢幕保護程式");  // ⚠️ 死鎖風險
        // ...
        if (previousState == 0)
        {
            _logger.Warning("設定系統電源狀態可能失敗");  // ⚠️ 死鎖風險
        }
    }
    catch (Exception ex)
    {
        _logger.Error($"設定系統電源狀態時發生錯誤: {ex.Message}");  // ⚠️ 死鎖風險
    }
}
```

---

## 解決方案

### Option A: 移除啟動任務中的 Logger 調用 (已採用)

**策略**: 在平行啟動階段不使用 Logger,改用 `System.Diagnostics.Debug.WriteLine()`

#### 修改 1: RegistryCacheService.cs

```diff
  _isInitialized = true;
- Logger.Information($"Registry 快取初始化完成，載入 {result.Count} 個項目");
+ // 避免啟動時死鎖：不在平行任務中調用 Logger (改用 Debug.WriteLine)
+ System.Diagnostics.Debug.WriteLine($"[OPT-4] Registry 快取初始化完成，載入 {result.Count} 個項目");

  else
  {
-     Logger.Warning("Registry 快取初始化超時，將使用預設值");
+     // 避免啟動時死鎖：不在平行任務中調用 Logger
+     System.Diagnostics.Debug.WriteLine("[OPT-4] Registry 快取初始化超時，將使用預設值");
  }

  catch (Exception ex)
  {
-     Logger.Error($"Registry 快取初始化失敗: {ex.Message}");
+     // 避免啟動時死鎖：不在平行任務中調用 Logger
+     System.Diagnostics.Debug.WriteLine($"[OPT-4] Registry 快取初始化失敗: {ex.Message}");
  }
```

#### 修改 2: SystemPowerService.cs

```diff
  public void PreventSleep()
  {
      try
      {
-         _logger.Information("正在設定系統電源狀態：防止休眠與螢幕保護程式");
+         // 避免啟動時死鎖：不在平行任務中調用 Logger
+         System.Diagnostics.Debug.WriteLine("[OPT-4] 正在設定系統電源狀態：防止休眠與螢幕保護程式");
          
          // ...
          
          if (previousState == 0)
          {
-             _logger.Warning("設定系統電源狀態可能失敗");
+             System.Diagnostics.Debug.WriteLine("[OPT-4] 設定系統電源狀態可能失敗");
          }
      }
      catch (Exception ex)
      {
-         _logger.Error($"設定系統電源狀態時發生錯誤: {ex.Message}");
+         System.Diagnostics.Debug.WriteLine($"[OPT-4] 設定系統電源狀態時發生錯誤: {ex.Message}");
      }
  }
```

### 優點

- ✅ 簡單直接,保證不會死鎖
- ✅ `Debug.WriteLine` 輸出到 Visual Studio Output 視窗
- ✅ 可在偵錯工具中查看啟動日誌
- ✅ 啟動完成後仍可使用 Logger 記錄摘要

### 缺點

- ❌ 啟動階段無 Serilog 結構化日誌
- ❌ 不會寫入日誌檔案 (但啟動後的日誌正常)

---

## 測試結果

### 測試環境

- **OS**: Windows 11
- **Framework**: .NET 9.0
- **Build**: Debug (無最佳化)

### 測試方法

建立 PowerShell 測試腳本 (`test_startup.ps1`):

```powershell
# 1. 清理舊進程
Get-Process | Where-Object { $_.ProcessName -like "*GmtTestTool*" } | Stop-Process -Force

# 2. 啟動應用程式
$process = Start-Process -FilePath ".\bin\Debug\net9.0-windows\GmtTestTool.exe" -PassThru

# 3. 等待 10 秒
Start-Sleep -Seconds 10

# 4. 檢查進程狀態
Get-Process -Id $process.Id
```

### 測試結果

| 測試項目 | 修復前 | 修復後 | 改善 |
|---------|--------|--------|------|
| **啟動成功** | ❌ 卡住 | ✅ 成功 | 100% |
| **進程存活** | ⚠️ 存活但卡住 | ✅ 正常運行 | - |
| **視窗顯示** | ❌ 永不顯示 | ✅ 10 秒內顯示 | - |
| **CPU 時間** | 0s (卡住) | 9s (正常) | - |
| **記憶體使用** | N/A | 196 MB | 正常 |
| **日誌檔案** | 0 bytes (空) | 972 bytes | ✅ 有內容 |

### 日誌內容 (修復後)

```
[2026-01-24 17:26:31.987 INF] I2cConfigService 已初始化，已載入配置
[2026-01-24 17:26:32.011 INF] RegisterTestViewModel created. Hash: 55068905
[2026-01-24 17:26:38.465 INF] [NOTICE] Application initializing...
[2026-01-24 17:26:38.807 DBG] Step 1: USB Auto-detection...
[2026-01-24 17:26:39.851 DBG] 初始 USB 偵測已完成 (Result=True)
[2026-01-24 17:26:40.010 INF] 已載入系統設定：韌體版本=26010200, 晶片系列=MXXXX, 預設晶片=M8322CA
[2026-01-24 17:26:42.602 INF] [Sync] 載入晶片定義檔: MXXXX.json...
```

**✅ 日誌完整,啟動流程正常**

---

## 替代方案 (未採用)

### Option B: 使 Logger 線程安全

**策略**: 在 `LoggerService` 中加入 Dispatcher 檢查

```csharp
public void Information(string message, bool toFile = true)
{
    // 線程安全 UI 更新
    if (System.Windows.Application.Current?.Dispatcher != null)
    {
        if (System.Windows.Application.Current.Dispatcher.CheckAccess())
        {
            // 已在 UI Thread
            if (ShouldShowOnUI(message))
                _consoleViewModel.WriteLine(message, LogLevel.Information);
        }
        else
        {
            // Marshal 到 UI Thread (非阻塞)
            System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (ShouldShowOnUI(message))
                    _consoleViewModel.WriteLine(message, LogLevel.Information);
            });
        }
    }
    
    if (toFile)
        _serilogLogger.Information(message);
}
```

**優點**: 保留啟動階段的完整日誌

**缺點**:
- 複雜度高
- 仍有競態條件風險 (ConsoleViewModel 可能未初始化)
- 需要修改所有 Logger 方法

### Option C: 移除 OPT-4 (回退到同步啟動)

**策略**: 完全移除平行啟動最佳化

**缺點**: 放棄效能改善,不符合優化目標

---

## 關鍵經驗

### WPF 非同步程式設計最佳實務

#### ✅ DO (應該做)

1. **避免在 UI Thread 上同步等待**:
   ```csharp
   // ❌ 錯誤
   Task.WaitAll(tasks);  // 阻塞 UI Thread
   
   // ✅ 正確
   await Task.WhenAll(tasks);  // 非阻塞
   ```

2. **Library 程式碼使用 ConfigureAwait(false)**:
   ```csharp
   public async Task InitializeAsync()
   {
       var result = await ReadDataAsync().ConfigureAwait(false);
       // 不需要回到原始 Context
   }
   ```

3. **啟動階段使用 Debug 輸出**:
   ```csharp
   System.Diagnostics.Debug.WriteLine("[Startup] 初始化完成");
   ```

#### ❌ DON'T (不應該做)

1. **在平行任務中調用 UI 相依服務**:
   ```csharp
   // ❌ 錯誤
   Task.Run(() => {
       Logger.Information("訊息");  // 可能需要 UI Thread
   });
   ```

2. **在 UI Thread 上使用 .Wait() 或 .Result**:
   ```csharp
   // ❌ 錯誤
   var result = SomeAsyncMethod().Result;  // 死鎖風險
   ```

3. **假設 Logger 是線程安全的**:
   ```csharp
   // ❌ 錯誤假設
   // Logger 可能包含 UI 綁定 (ConsoleViewModel)
   ```

### 診斷死鎖的方法

1. **使用 Visual Studio Diagnostic Tools**:
   - Debug → Windows → Threads
   - 查看所有線程的 Call Stack

2. **檢查 Output Window**:
   - `Debug.WriteLine` 輸出最後一條訊息位置

3. **Process Explorer**:
   - 查看線程狀態 (Wait, Running)
   - 檢查 CPU 使用率 (死鎖時通常為 0%)

4. **添加逾時測試**:
   ```powershell
   Start-Process app.exe
   Start-Sleep -Seconds 10
   # 如果 10 秒後視窗未出現 → 可能死鎖
   ```

---

## 相關文件

- **優化計劃**: `docs/CHIP_INITIALIZATION_OPTIMIZATION_PLAN.md` (OPT-4 章節)
- **專案狀態**: `docs/PROJECT_STATUS.md` (Recently Completed)
- **開發指南**: `CLAUDE.md` (啟動時 Logger 使用規範)
- **AGENTS.md**: Code analysis & Testing Guide

---

## 總結

### 核心問題

WPF 應用程式啟動時使用 `Task.WaitAll()` 在 UI Thread 同步等待平行任務,而任務內部調用的 Logger 需要 Marshal 回 UI Thread 更新 ViewModel,形成循環依賴導致死鎖。

### 解決方案

在平行啟動任務中使用 `System.Diagnostics.Debug.WriteLine()` 取代 Logger,避免 UI Thread 依賴。啟動完成後仍可使用 Logger 記錄摘要資訊。

### 預防措施

1. **啟動代碼審查**: 檢查所有 `Task.WaitAll()` / `.Wait()` / `.Result` 的使用
2. **Logger 設計原則**: Logger 應完全獨立於 UI,或提供明確的線程安全保證
3. **單元測試**: 模擬啟動流程,使用逾時檢測死鎖
4. **架構指引**: 更新開發文件,明確禁止模式

---

**Last Updated**: 2026-01-24  
**Author**: Development Team  
**Status**: Resolved ✅
