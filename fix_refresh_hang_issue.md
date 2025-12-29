# 修復「重新整理」按鈕造成應用程式卡住問題

## 問題描述

執行「重新整理」按鈕後，應用程式會完全卡住（hang），無法回應任何操作。

## 根本原因

在 `RegisterViewViewModel.cs:663-704` 的 `Refresh()` 方法中：

1. **同步執行**：`Refresh()` 是同步方法，直接在 UI 執行緒上執行
2. **阻塞式 I/O**：每次呼叫 `_hardwareService.ReadRegister(address)` 都是同步的 USB 通訊
3. **大量操作**：對於 AT24C02 這類裝置，有 256 個位址需要讀取，會執行數百次同步 USB 讀取操作

這導致 UI 執行緒被長時間阻塞，使用者無法操作介面，應用程式看起來像是當掉了。

## 解決方案

### 修改 1: `Refresh()` 改為非同步方法

**位置**: `ViewModels/RegisterViewViewModel.cs:663`

**變更**:
```csharp
// 之前
[RelayCommand]
private void Refresh()
{
    // 同步讀取所有暫存器...
}

// 之後
[RelayCommand]
private async Task Refresh()
{
    // 使用 Task.Run() 在背景執行緒執行讀取操作
    // 使用 Dispatcher.Invoke() 在 UI 執行緒更新值
    // 顯示進度視窗讓使用者知道正在執行中
}
```

**主要改進**:
1. 使用 `Task.Run()` 將 USB 讀取操作移到背景執行緒執行
2. 使用 `Dispatcher.Invoke()` 確保 UI 更新在正確的執行緒
3. 顯示進度視窗，讓使用者看到即時進度（每 10 個暫存器更新一次）
4. UI 執行緒不再被阻塞，應用程式保持回應

### 修改 2: `ReadAll()` 改為非同步方法

**位置**: `ViewModels/RegisterViewViewModel.cs:775`

**變更**:
```csharp
// 之前
[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
private void ReadAll()
{
    Refresh();
}

// 之後
[RelayCommand(CanExecute = nameof(CanExecuteHardwareCommands))]
private async Task ReadAll()
{
    await Refresh();
}
```

**原因**: 因為 `Refresh()` 現在是 async 方法，所以 `ReadAll()` 也需要改為 async 並使用 `await`。

## 使用者體驗改善

修復後的效果：

1. ✅ **UI 不再卡住**：即使讀取數百個暫存器，UI 仍然保持回應
2. ✅ **即時進度顯示**：顯示進度視窗，告知使用者目前讀取進度（例如：「正在讀取... (50/256)」）
3. ✅ **可以中斷**：因為 UI 不再阻塞，未來可以添加「取消」按鈕功能
4. ✅ **更好的錯誤處理**：錯誤訊息會顯示在進度視窗中

## 技術細節

### 執行緒模型

```
UI 執行緒
    ↓
  呼叫 Refresh()
    ↓
  顯示進度視窗（UI 執行緒）
    ↓
  Task.Run() → 背景執行緒
    ├─ 讀取 USB 裝置（背景執行緒）
    ├─ Dispatcher.Invoke() → 更新 UI（UI 執行緒）
    └─ Progress.Report() → 更新進度（UI 執行緒）
    ↓
  完成，關閉進度視窗
```

### 進度更新頻率

- 每讀取 10 個暫存器更新一次進度訊息
- 避免過於頻繁的 UI 更新影響效能
- 對於 256 個暫存器，約更新 25 次進度

## 測試建議

1. **測試案例 1**: AT24C02 (256 個位址)
   - 執行「重新整理」
   - 確認進度視窗顯示
   - 確認 UI 不會卡住
   - 確認所有暫存器值正確讀取

2. **測試案例 2**: 少量暫存器（<10 個）
   - 執行「重新整理」
   - 進度視窗應快速顯示並關閉

3. **測試案例 3**: USB 裝置未連線
   - 確認錯誤訊息正確顯示
   - 確認應用程式不會崩潰

## 未來改進建議

1. **批次讀取**：如果硬體支援，可以使用 `ReadMultipleRegisters()` 減少 USB 通訊次數
2. **取消功能**：為進度視窗添加「取消」按鈕，使用 `CancellationToken`
3. **非同步硬體介面**：為 `IHardwareInterface` 添加 async 版本的方法（例如 `Task<uint> ReadRegisterAsync()`）
4. **快取策略**：考慮快取最近讀取的暫存器值，避免重複讀取

## 編譯結果

✅ 編譯成功，無錯誤
⚠️  14 個警告（與此次修改無關，為既有的 null reference 警告）

## 修改日期

2025-12-29
