# Troubleshooting Guide

Complete guide for diagnosing and resolving common issues in GmtTestTool.

## 目錄

- [啟動與執行緒問題](#啟動與執行緒問題)
- [多晶片模式問題](#多晶片模式問題)
- [硬體通訊問題](#硬體通訊問題)
- [UI 效能問題](#ui-效能問題)
- [配置同步問題](#配置同步問題)

---

## 啟動與執行緒問題

### 1. 啟動死鎖 (OPT-4)

**症狀**：應用程式啟動時卡住，進度對話框重疊顯示

**根本原因**：
- 平行啟動任務中調用 Logger
- Logger 觸發 `ConsoleViewModel` 的 UI 更新
- UI 更新需要 `Dispatcher.Invoke` 到 UI Thread
- UI Thread 被 `Task.WaitAll()` 阻塞 → 死鎖

**解決方案**：
```csharp
// ❌ 錯誤：啟動任務中調用 Logger 會導致死鎖
Task.Run(async () => {
    var service = ServiceProvider.GetRequiredService<IMyService>();
    await service.InitializeAsync();
    Logger.Information("初始化完成");  // 死鎖風險！
});
Task.WaitAll(tasks);  // UI Thread 被阻塞

// ✅ 方案 1：使用 Debug.WriteLine 避免 UI Thread 依賴
Task.Run(async () => {
    var service = ServiceProvider.GetRequiredService<IMyService>();
    await service.InitializeAsync();
    System.Diagnostics.Debug.WriteLine("[Startup] 初始化完成");
});
Task.WaitAll(tasks);

// ✅ 方案 2：使用非阻塞的 Task.WhenAll
await Task.WhenAll(tasks);  // 不會阻塞 UI Thread
```

**預防措施**：
- 啟動階段使用 `Debug.WriteLine` 記錄關鍵事件
- 主視窗顯示後再使用 Logger 記錄摘要
- 優先使用 `await Task.WhenAll()` 取代 `Task.WaitAll()`

**參考文件**：`OPT4_DEADLOCK_FIX.md`

---

### 2. NullReferenceException 在 DisconnectAsync

**症狀**：USB 斷線時隨機崩潰，出現 `NullReferenceException`

**根本原因**：TOCTOU（Time-Of-Check to Time-Of-Use）錯誤

```csharp
// ❌ 錯誤：檢查與使用之間的時間差
public async Task DisconnectAsync()
{
    if (_currentDevice != null)  // ← 檢查
    {
        // 另一個執行緒可能在此處將 _currentDevice 設為 null
        await _currentDevice.StopAsync();  // ← NullReferenceException！
        _currentDevice.Dispose();
    }
}
```

**解決方案**：使用 Snapshot Pattern（局部變數快照）

```csharp
// ✅ 正確：使用局部變數快照
public async Task DisconnectAsync()
{
    var device = _currentDevice;  // ← 快照（複製引用）
    if (device != null)
    {
        await device.StopAsync();  // ← 安全：使用快照
        device.Dispose();
        _currentDevice = null;  // ← 最後才清空
    }
}
```

**原理**：
- 在 C# 中，賦值運算子會複製**引用**（reference），而非物件本身
- 局部變數 `device` 保存原始引用，即使另一個執行緒將 `_currentDevice` 設為 `null`，`device` 仍然有效
- 這種模式稱為 **Snapshot Pattern**，是避免 TOCTOU 錯誤的標準做法

**適用場景**：
- 事件取消訂閱（`-=` 運算子）
- 資源釋放（`Dispose()`）
- 連接斷開（`Disconnect()`）
- 任何需要多步驟操作的共享欄位

**參考文件**：`THREAD_SAFETY_FIX_USBDEVICEMANAGER.md`

---

### 3. SemaphoreSlim 重複鎖定死鎖 (OPT-6)

**症狀**：應用程式卡住，進度對話框重疊顯示

**根本原因**：`SemaphoreSlim` **不是可重入鎖**（non-recursive lock）

```csharp
// ❌ 錯誤：重複獲取同一個鎖
protected async Task UpdateConfigAsync(Action<T> updateAction)
{
    await _lock.WaitAsync();  // ← 第一次獲取鎖
    try
    {
        updateAction(_currentConfig);
        await SaveAsync();  // ← SaveAsync() 又嘗試獲取同一個鎖！死鎖！
    }
    finally
    {
        _lock.Release();
    }
}
```

**解決方案**：使用 "Core" 模式分離帶鎖和不帶鎖的實現

```csharp
// ✅ 正確：公開方法帶鎖
public async Task SaveAsync()
{
    await _lock.WaitAsync();
    try
    {
        await SaveAsyncCore();  // 調用不帶鎖的核心方法
    }
    finally
    {
        _lock.Release();
    }
}

// 不帶鎖的核心實現（private）
private async Task SaveAsyncCore()
{
    var settings = await Task.Run(() => SystemSettings.Load(_configFilePath));
    SetConfigToSettings(settings, _currentConfig);
    await Task.Run(() => SystemSettings.Save(settings, _configFilePath));
}

// 內部調用使用不帶鎖的版本
protected async Task UpdateConfigAsync(Action<T> updateAction)
{
    await _lock.WaitAsync();
    try
    {
        updateAction(_currentConfig);
        await SaveAsyncCore();  // ✅ 調用不帶鎖的核心方法
        OnConfigChanged(...);
    }
    finally
    {
        _lock.Release();
    }
}
```

**關鍵重點**：
- `SemaphoreSlim` 不是可重入鎖（同一執行緒不能兩次獲取）
- C# 的 `lock` 關鍵字是可重入的，但 `SemaphoreSlim` 不是
- 使用 "Core" 模式：公開方法帶鎖，私有核心方法不帶鎖

**參考文件**：[OPT6_CONFIGURATION_ARCHITECTURE.md](OPT6_CONFIGURATION_ARCHITECTURE.md)

---

## 多晶片模式問題

### 4. 重複操作和日誌爆炸 (LOG-VERBOSITY-FIX)

**症狀**：單一 bit 變更產生 30+ 行日誌，操作重複執行

**根本原因**：
- `ChipModelCacheService` 返回共享的 `RegisterModel` 實例
- 多個 ViewModel 訂閱同一個模型
- 單次屬性變更觸發多個處理器

**解決方案**：

```csharp
// 在獨立模式下禁用快取（RegisterViewViewModel.cs）
private void LoadChipDefinition()
{
    if (_isIndependentMode)
    {
        // 獨立模式：不使用快取，避免多重訂閱
        _chipModelCacheService = null;
    }
}
```

**效能改善**：
- 日誌輸出：30 行 → 5-8 行（73-83% 減少）
- 消除重複的 CRC 更新和 AutoWrite/AutoVerify 操作

**額外優化**：I2C 服務日誌減少

```csharp
// I2cOverHidService.cs - 僅在批次操作時記錄詳細資訊
public async Task<byte[]> ReadRegisterAsync(byte address, int count = 1)
{
    // 僅在批次操作時記錄
    if (count > 1)
    {
        _logger.Debug($"[I2C] 批次讀取 {count} 個暫存器，起始位址 0x{address:X2}");
    }

    // 僅在地址實際變更時記錄
    if (_currentAddress != address)
    {
        _logger.Debug($"[I2C] 切換目標地址: 0x{_previousAddress:X2} → 0x{address:X2}");
        _currentAddress = address;
    }

    // 實作...
}
```

**參考文件**：`LOG_VERBOSITY_FIX_2026-01-29.md`

---

## 硬體通訊問題

### 5. AutoVerify 驗證失敗

**症狀**：寫入成功但驗證顯示「寫入值與讀回值不符」

**常見原因**：

1. **硬體延遲**：MCU 未完成寫入前就讀取
2. **唯讀位元**：某些位元是硬體控制的唯讀位元
3. **保留位元**：某些位元寫入後自動被清零

**解決方案**：

```csharp
// 方案 1：增加寫入後延遲（WriteSingleRegister, line ~3150）
await _hardwareService.WriteRegisterAsync(address, value, token);
await Task.Delay(10, token);  // 短暫延遲讓硬體穩定
await ReadSingleRegister(registerItem, token);

// 方案 2：禁用特定暫存器的 AutoVerify
// 在 JSON 中標記為唯讀或使用特殊 tag
{
  "name": "STATUS_REG",
  "access": "RO"  // 唯讀暫存器不會觸發 AutoVerify
}

// 方案 3：使用遮罩驗證（僅驗證可寫入位元）
// 需要在 RegisterModel 中新增 WritableMask 屬性
private bool VerifyWithMask(uint written, uint readBack, uint mask)
{
    return (written & mask) == (readBack & mask);
}
```

**除錯步驟**：
1. 檢查硬體規格書，確認位元是否可寫
2. 嘗試增加延遲時間（10ms → 50ms → 100ms）
3. 使用硬體分析儀確認 I2C/UART 通訊時序
4. 檢查 JSON 定義中的 `access` 欄位是否正確

**位置**：`RegisterViewViewModel.VerifyRegisterWrite()` (line ~3644)

---

### 6. USB 連線不穩定

**症狀**：
- 連線隨機斷開
- 讀寫超時
- HID 報告遺失

**診斷步驟**：

1. **檢查 USB 配置**：
```csharp
// 查看 configuration/usbconfig.json
{
  "VendorId": "0x0483",    // 確認 VID 正確
  "ProductId": "0x5740",   // 確認 PID 正確
  "ReadTimeout": 1000,     // 增加超時時間
  "WriteTimeout": 1000
}
```

2. **檢查 HID 讀取模式**：
```csharp
// ✅ 正確：事件驅動
var data = await _hidReportParser.WaitForCommandAsync(timeout);

// ❌ 錯誤：輪詢迴圈（浪費 CPU）
while (true)
{
    if (queue.TryDequeue(out var data)) { /* ... */ }
    Thread.Sleep(10);
}
```

3. **檢查設備狀態**：
- `UsbDeviceManager._currentDevice` 是否為 null
- `UsbConnectionViewModel.IsConnected` 狀態
- ConsoleWindow 中的錯誤訊息

**常見解決方案**：
- 增加 ReadTimeout/WriteTimeout（預設 1000ms → 2000ms）
- 檢查 USB 線材品質
- 避免 USB Hub，直接連接主機
- 更新 STM32 韌體（確保 HID 描述符正確）

**參考文件**：`USB_HID自動偵測與讀寫流程.md`, `HID_REPORT_PARSER_實作說明.md`

---

## UI 效能問題

### 7. ScottPlot 渲染效能問題

**症狀**：切換速度曲線模式時 UI 卡頓 2-5 秒

**根本原因**：

1. **動態創建 UserControl**：使用 DataTrigger 每次切換都重新創建
2. **同步渲染**：Plot.Refresh() 在 UI Thread 同步執行
3. **缺少防護機制**：重複觸發渲染

**解決方案**：

```xml
<!-- ❌ 錯誤：動態創建 -->
<ContentControl>
    <DataTrigger Binding="{Binding Mode}" Value="0">
        <Setter Property="Content">
            <HeavyControl/>  <!-- 每次切換都重新創建！ -->
        </Setter>
    </DataTrigger>
</ContentControl>

<!-- ✅ 正確：預先創建 + Visibility -->
<Grid>
    <HeavyControl Visibility="{Binding Mode,
        Converter={StaticResource NumericEqualityToVisibilityConverter},
        ConverterParameter=0}"/>
    <HeavyControl2 Visibility="{Binding Mode,
        Converter={StaticResource NumericEqualityToVisibilityConverter},
        ConverterParameter=1}"/>
</Grid>
```

**非同步渲染**：

```csharp
// 1. Refresh() 使用 Background 優先級
Dispatcher.BeginInvoke(() => Plot.Refresh(), DispatcherPriority.Background);

// 2. OnDataContextChanged 使用 Loaded 優先級
Dispatcher.BeginInvoke(() => DrawSpeedCurve(), DispatcherPriority.Loaded);

// 3. 防護機制
if (!_isInitialized || _isDrawing) return;
_isDrawing = true;
try
{
    Plot.Refresh();
}
finally
{
    _isDrawing = false;
}
```

**效能改善**：
- 切換時間：2-5秒 → <100ms（95%+ 改善）
- CPU 使用率：80-100% → <5%（95% 改善）
- 權衡：首次載入 +2秒，記憶體 +4-6MB

**參考文件**：
- `M8322CA_SpeedCurve_UI_Update_Report.md`（完整報告）
- `SpeedCurve_Performance_Optimization_Summary.md`（快速摘要）

---

### 8. UI 凍結和長時間無回應

**症狀**：
- 按鈕點擊後無反應
- 視窗無法拖動
- 應用程式顯示「無回應」

**常見原因**：

1. **在 UI Thread 執行長時間 I/O 操作**：

```csharp
// ❌ 錯誤：同步 I/O 在 UI Thread
[RelayCommand]
private void ReadRegister()
{
    var value = _hardwareService.ReadRegister(address);  // 阻塞 UI Thread！
    DisplayValue = value;
}

// ✅ 正確：非同步 I/O
[RelayCommand]
private async Task ReadRegister()
{
    var value = await _hardwareService.ReadRegisterAsync(address);
    DisplayValue = value;
}
```

2. **在 PropertyChanged 中執行耗時操作**：

```csharp
// ❌ 錯誤：屬性變更觸發耗時操作
partial void OnSelectedModeChanged(int value)
{
    // 這個方法在 UI Thread 執行！
    RecalculateAllData();  // 耗時操作
    UpdateAllCharts();     // 耗時操作
}

// ✅ 正確：使用 Task.Run 移到背景執行緒
partial void OnSelectedModeChanged(int value)
{
    _ = Task.Run(async () =>
    {
        var newData = RecalculateAllData();
        await Dispatcher.InvokeAsync(() => UpdateAllCharts(newData));
    });
}
```

3. **大量 PropertyChanged 通知**：

```csharp
// ❌ 錯誤：在迴圈中觸發通知
for (int i = 0; i < 1000; i++)
{
    Items.Add(new Item());  // 每次都觸發 CollectionChanged！
}

// ✅ 正確：批次更新
var newItems = new List<Item>();
for (int i = 0; i < 1000; i++)
{
    newItems.Add(new Item());
}
Items.Clear();
Items.AddRange(newItems);  // 僅觸發一次通知
```

**診斷工具**：
- Visual Studio Profiler → Performance Profiler → CPU Usage
- 查看 UI Thread 的 Call Stack
- 使用 `Dispatcher.CheckAccess()` 確認執行緒

---

## 配置同步問題

### 9. I2C 位址不同步

**症狀**：Register View 和 I2C Test View 顯示不同的設備位址

**根本原因**：兩個 ViewModel 未使用統一的配置服務

**解決方案**：使用 `I2cConfigService` 統一管理

```csharp
// ✅ 正確：注入 I2cConfigService
public class MyViewModel : ObservableObject
{
    private readonly I2cConfigService _i2cConfigService;

    public MyViewModel(I2cConfigService i2cConfigService)
    {
        _i2cConfigService = i2cConfigService;

        // 訂閱變更事件
        _i2cConfigService.ConfigChanged += OnI2cConfigChanged;
    }

    private void OnI2cConfigChanged(object? sender, I2cConfigChangedEventArgs e)
    {
        if (sender == this) return;  // 避免循環通知
        DeviceAddress = e.Config.DeviceAddress;
    }

    private async Task UpdateDeviceAddress(byte address)
    {
        await _i2cConfigService.UpdateDeviceAddressAsync(address, sender: this);
    }
}
```

**跨視圖同步流程**：

```
Register View (變更 I2C Clock)
    ↓
I2cConfigService.UpdateClockAsync()
    ↓
I2cConfigChanged 事件觸發
    ↓
I2C Test View 收到事件
    ↓
更新 UI (Clock 屬性)
```

**注意事項**：
- 配置服務必須註冊為 **Singleton**（確保全域唯一）
- 使用 `sender` 參數避免循環通知
- 更新配置前檢查 `_isUpdatingFromService` 旗標

**參考**：[OPT6_CONFIGURATION_ARCHITECTURE.md](OPT6_CONFIGURATION_ARCHITECTURE.md)

---

## 常見問題快速索引

| 症狀 | 可能原因 | 解決方案 | 詳細章節 |
|------|---------|---------|---------|
| 啟動時卡住 | Logger + Task.WaitAll | 使用 Debug.WriteLine | [#1](#1-啟動死鎖-opt-4) |
| 斷線崩潰 | TOCTOU 競爭條件 | Snapshot Pattern | [#2](#2-nullreferenceexception-在-disconnectasync) |
| 進度對話框重疊 | SemaphoreSlim 重複鎖定 | Core 模式分離鎖 | [#3](#3-semaphoreslim-重複鎖定死鎖-opt-6) |
| 30+ 行重複日誌 | 快取共享多重訂閱 | 獨立模式禁用快取 | [#4](#4-重複操作和日誌爆炸-log-verbosity-fix) |
| AutoVerify 失敗 | 硬體延遲/唯讀位元 | 增加延遲或禁用驗證 | [#5](#5-autoverify-驗證失敗) |
| USB 連線不穩定 | 超時設定過短 | 增加 Timeout | [#6](#6-usb-連線不穩定) |
| 切換卡頓 2-5 秒 | 動態創建控制項 | 預先創建 + Visibility | [#7](#7-scottplot-渲染效能問題) |
| UI 無回應 | UI Thread 阻塞 | 使用 async/await | [#8](#8-ui-凍結和長時間無回應) |
| I2C 位址不同步 | 未使用配置服務 | 注入 I2cConfigService | [#9](#9-i2c-位址不同步) |

---

## 相關文件

- [CLAUDE.md](../CLAUDE.md) - 主要開發指南
- [OPT6_CONFIGURATION_ARCHITECTURE.md](OPT6_CONFIGURATION_ARCHITECTURE.md) - 配置架構
- [OPT4_DEADLOCK_FIX.md](OPT4_DEADLOCK_FIX.md) - 啟動死鎖修復
- [LOG_VERBOSITY_FIX_2026-01-29.md](LOG_VERBOSITY_FIX_2026-01-29.md) - 日誌詳細度修復
- [THREAD_SAFETY_FIX_USBDEVICEMANAGER.md](THREAD_SAFETY_FIX_USBDEVICEMANAGER.md) - 執行緒安全修復

---

**最後更新**：2026-02-02
**維護者**：開發團隊
