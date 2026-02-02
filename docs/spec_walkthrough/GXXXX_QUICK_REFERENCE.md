# GXXXX 快速參考手冊

> **快速檢查清單與常見模式**  
> 完整文件請參考：[GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md](GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md)

## 📋 30 秒檢查清單

### ✅ 架構檢查
- [ ] GxxxxViewModel 繼承 `ChipFamilyViewModelBase`
- [ ] G8202pViewModel / G8202lViewModel 繼承 `SpecificChipViewModelBase`
- [ ] 實作 `FamilyName` / `ChipName` 抽象屬性
- [ ] 覆寫 `OnAfterChipsLoadedAsync` 和 `OnSelectedChipChangedCoreAsync`

### ✅ DI 註冊檢查
- [ ] Family ViewModel: `AddTransient<GxxxxViewModel>()`
- [ ] Specific ViewModel: `AddTransient<G8202pViewModel>()`, `AddTransient<G8202lViewModel>()`
- [ ] RegisterViewViewModel: `AddSingleton<RegisterViewViewModel>()`

### ✅ 多晶片模式檢查
- [ ] 每個 Tab 有獨立的 `RegisterViewViewModel`
- [ ] 呼叫 `SetIndependentMode(true)` + `HideChipSelectionToolbar()`
- [ ] 覆寫 `RegisterView` 屬性返回當前 Tab 的實例
- [ ] `OnSelectedTabIndexChanged` 強制更新 CRC

### ✅ BackDoor 模式檢查
- [ ] **G8202P**: 簡單序列 (0xAB → 0xBA)，無 GPIO
- [ ] **G8202L**: HV 模式 (GPIO P1.2) + 驗證序列，使用 `try...finally`

---

## 🚀 常見程式碼模式

### 1. Family ViewModel 建構子

```csharp
public GxxxxViewModel(
    IServiceProvider serviceProvider,
    ChipDefinitionLoader chipDefinitionLoader,
    RegisterViewViewModel registerViewViewModel,
    IOperationModeService operationModeService,
    IChipStateService chipStateService,
    ILogger logger,
    IMcuService mcuService)  // 額外注入
    : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, 
           operationModeService, chipStateService, logger)
{
    _mcuService = mcuService;
    InitializeGpio();  // Family-specific 初始化
}
```

**關鍵點**:
- ✅ 呼叫 `base()` 傳遞所有基類參數
- ✅ 不手動呼叫 `InitializeFamily()`（由 MainViewModel 呼叫 `InitializeAsync()`）
- ✅ 建構子中初始化 Family-specific 的東西（如 GPIO）

---

### 2. Hook 覆寫模式

#### OnAfterChipsLoadedAsync

```csharp
protected override async Task OnAfterChipsLoadedAsync()
{
    try
    {
        var settings = Models.SystemSettings.Load();
        if (settings.MultiChipView?.Enabled == true && settings.MultiChipView.ChipNames.Any())
        {
            _logger.Information("[GXXXX] Multi-chip mode enabled");
            IsMultiChipMode = true;
            LoadMultiChipView(settings.MultiChipView.ChipNames);
            return;  // 跳過基類的自動選擇
        }
    }
    catch (Exception ex)
    {
        _logger.Error($"[GXXXX] Failed to check multi-chip mode: {ex.Message}");
    }
    
    await base.OnAfterChipsLoadedAsync();  // 單晶片模式
}
```

**關鍵點**:
- ✅ 檢查多晶片模式配置
- ✅ 多晶片模式時 `return` 跳過基類邏輯
- ✅ 單晶片模式時呼叫 `base.OnAfterChipsLoadedAsync()`

#### OnSelectedChipChangedCoreAsync

```csharp
protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
{
    try
    {
        // 1. Dispose 舊的 ViewModel
        if (CurrentChip is IDisposable disposable)
        {
            disposable.Dispose();
        }
        
        // 2. 解析 GXXXX-specific ViewModel
        CurrentChip = ResolveSpecificViewModel(chipData.Name);
        
        // 3. 注入 RegisterView
        if (CurrentChip is SpecificChipViewModelBase baseVm)
        {
            baseVm.RegisterView = _registerViewViewModel;
        }
        
        // 4. 選擇晶片定義
        await _registerViewViewModel.SelectChipByNameAsync(chipData.Name, FamilyName);
    }
    catch (Exception ex)
    {
        _logger.Error($"[GXXXX] Failed to switch chip: {ex.Message}");
    }
}
```

**關鍵點**:
- ✅ Dispose 舊的 ViewModel（避免記憶體洩漏）
- ✅ 使用 DI 取得 Specific ViewModel
- ✅ 注入 RegisterView
- ✅ 載入晶片定義

---

### 3. RegisterView 屬性覆寫

```csharp
public override RegisterViewViewModel RegisterView
{
    get
    {
        if (IsMultiChipMode && SelectedTabIndex >= 0 && SelectedTabIndex < MultiChipTabs.Count)
        {
            var vm = MultiChipTabs[SelectedTabIndex].ViewModel as SpecificChipViewModelBase;
            if (vm?.RegisterView is RegisterViewViewModel concreteVm)
            {
                return concreteVm;
            }
        }
        return _registerViewViewModel;
    }
}
```

**關鍵點**:
- ✅ 多晶片模式返回當前 Tab 的 RegisterView
- ✅ 單晶片模式返回共用的 RegisterView
- ✅ 確保 CRC 計算在正確的實例上

---

### 4. LoadMultiChipView 模式

```csharp
private async void LoadMultiChipView(List<string> chipNames)
{
    MultiChipTabs.Clear();
    
    foreach (var chipName in chipNames)
    {
        var chipData = AvailableChips.FirstOrDefault(c =>
            c.Name.Equals(chipName, StringComparison.OrdinalIgnoreCase));
        
        if (chipData != null)
        {
            // 1. 解析 ViewModel
            var viewModel = ResolveSpecificViewModel(chipName);
            
            // 2. 建立獨立 RegisterViewViewModel
            var independentRegisterView = _serviceProvider.GetRequiredService<RegisterViewViewModel>();
            independentRegisterView.SetIndependentMode(true);
            independentRegisterView.HideChipSelectionToolbar();
            
            // 3. 預先載入晶片定義
            await independentRegisterView.SelectChipByNameAsync(chipName, FamilyName);
            
            // 4. 注入
            if (viewModel is SpecificChipViewModelBase baseVm)
            {
                baseVm.RegisterView = independentRegisterView;
            }
            
            // 5. 建立 Tab
            MultiChipTabs.Add(new MultiChipTabItem
            {
                ChipName = chipName,
                ChipData = chipData,
                ViewModel = viewModel
            });
        }
    }
    
    if (MultiChipTabs.Count > 0)
    {
        SelectedTabIndex = 0;
    }
}
```

**關鍵點**:
- ✅ 每個 Tab 建立獨立的 RegisterViewViewModel
- ✅ 呼叫 `SetIndependentMode(true)`
- ✅ 預先載入晶片定義
- ✅ 不使用快照機制（V1 使用快照，V2 使用多實例）

---

### 5. BackDoor 實作模式

#### G8202P (簡單序列)

```csharp
[RelayCommand]
private async Task EnterBackDoor()
{
    try
    {
        byte deviceAddress = GetI2cAddress(0x48);
        
        // Step 1: Write 0xAB to 0xF0
        if (!await _i2cService.WriteBytesAsync(deviceAddress, 0xF0, new byte[] { 0xAB }))
        {
            UpdateStatus("NACK (Step 1)", Brushes.Red);
            return;
        }
        await Task.Delay(50);
        
        // Step 2: Write 0xBA to 0xF0
        if (!await _i2cService.WriteBytesAsync(deviceAddress, 0xF0, new byte[] { 0xBA }))
        {
            UpdateStatus("NACK (Step 2)", Brushes.Red);
            return;
        }
        
        UpdateStatus("BackDoor", Brushes.Blue);
    }
    catch (Exception ex)
    {
        _logger.Error(ex.Message);
        UpdateStatus("Error", Brushes.Red);
    }
}
```

**關鍵點**:
- ✅ 簡單序列：0xAB → 0xBA
- ✅ 不需要 GPIO 控制
- ✅ 不需要驗證步驟

#### G8202L (HV + 驗證序列)

```csharp
[RelayCommand]
private async Task EnterBackDoor()
{
    try
    {
        // 啟用 HV 模式
        await _mcuService.SetGpioPinAsync(1, 2, 1);
        await Task.Delay(100);
        
        byte deviceAddress = GetI2cAddress(0x72);
        
        // 解鎖序列
        bool step1 = await _i2cService.WriteBytesAsync(deviceAddress, 0x80, new byte[] { 0x0A });
        if (!step1) { UpdateStatus("NACK (Step 1)", Brushes.Red); return; }
        await Task.Delay(50);
        
        bool step2 = await _i2cService.WriteBytesAsync(deviceAddress, 0x81, new byte[] { 0xCE });
        if (!step2) { UpdateStatus("NACK (Step 2)", Brushes.Red); return; }
        await Task.Delay(50);
        
        // 驗證 0x83 讀寫
        byte[] originalData = await _i2cService.ReadBytesAsync(deviceAddress, 0x83, 1);
        byte originalValue = originalData[0];
        
        await _i2cService.WriteBytesAsync(deviceAddress, 0x83, new byte[] { 0xFF });
        byte[] verifyData = await _i2cService.ReadBytesAsync(deviceAddress, 0x83, 1);
        bool verified = verifyData[0] == 0xFF;
        
        await _i2cService.WriteBytesAsync(deviceAddress, 0x83, new byte[] { originalValue });
        
        if (!verified) { UpdateStatus("Verify Failed", Brushes.Red); return; }
        
        UpdateStatus("BackDoor", Brushes.Blue);
    }
    catch (Exception ex)
    {
        _logger.Error($"[G8202L] Enter BackDoor Exception: {ex.Message}");
        UpdateStatus("Error", Brushes.Red);
    }
    finally
    {
        // 確保 HV 模式關閉
        await _mcuService.SetGpioPinAsync(1, 2, 0);
    }
}
```

**關鍵點**:
- ✅ 啟用 HV 模式 (GPIO Port 1, Pin 2 = High)
- ✅ 解鎖序列：0x80: 0x0A, 0x81: 0xCE
- ✅ 驗證 0x83 讀寫功能
- ✅ **使用 `try...finally` 確保 HV 模式一定關閉**

---

### 6. GPIO Enable Loop 模式

```csharp
[RelayCommand]
private async Task StartEnableLoopAsync()
{
    _gpioCts = new CancellationTokenSource();
    var ct = _gpioCts.Token;
    
    var tasks = new List<Task>
    {
        // Task 1: 進度條更新
        Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                EnableLoopValue = (EnableLoopValue + 1) % 11;
                await Task.Delay(1000, ct);
            }
        }, ct),
        
        // Task 2: GPIO 切換
        Task.Run(async () =>
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    EnablePin.Value = true;
                    await Task.Delay(EnableHighTime, ct);
                    
                    EnablePin.Value = false;
                    
                    if (!IsGpioLoopRepeat)
                    {
                        _gpioCts?.Cancel();
                        break;
                    }
                    
                    await Task.Delay(EnableLowTime, ct);
                }
            }
            catch (OperationCanceledException) { }
        }, ct)
    };
    
    try
    {
        await Task.WhenAll(tasks);
    }
    catch (OperationCanceledException) { }
    
    EnablePin.Value = false;  // 確保結束時為 LOW
}
```

**關鍵點**:
- ✅ 使用 `CancellationTokenSource` 控制取消
- ✅ 兩個並行任務：進度條 + GPIO 切換
- ✅ 結束時確保 GPIO 為 LOW

---

### 7. PEN Control 模式

```csharp
[ObservableProperty]
private bool _isPenEnabled = false;

partial void OnIsPenEnabledChanged(bool value)
{
    _ = ExecutePenControlAsync(value);  // Fire and forget
}

private async Task ExecutePenControlAsync(bool value)
{
    if (PenControl == null) return;
    
    try
    {
        await PenControl.SetEnabledAsync(value);
    }
    catch (Exception ex)
    {
        _logger?.Error($"PEN operation failed: {ex.Message}");
    }
}
```

**PenControlViewModel**:
```csharp
public async Task SetEnabledAsync(bool enabled)
{
    if (enabled)
    {
        // Enable: IO1 High → Delay Td1 → IO2 High → Delay Td2
        if (_io1Pin != null)
        {
            _io1Pin.Value = true;
            await Task.Delay((int)Td1Duration);
        }
        if (_io2Pin != null)
        {
            _io2Pin.Value = true;
            await Task.Delay((int)Td2Duration);
        }
    }
    else
    {
        // Disable: IO2 Low → Delay Td2 → IO1 Low → Delay Td1
        if (_io2Pin != null)
        {
            _io2Pin.Value = false;
            await Task.Delay((int)Td2Duration);
        }
        if (_io1Pin != null)
        {
            _io1Pin.Value = false;
            await Task.Delay((int)Td1Duration);
        }
    }
}
```

**關鍵點**:
- ✅ Fire-and-forget 執行模式
- ✅ 啟用序列：IO1 → Td1 → IO2 → Td2
- ✅ 禁用序列：IO2 → Td2 → IO1 → Td1

---

## 🔍 快速故障排除

| 問題 | 可能原因 | 解決方案 |
|------|---------|---------|
| **多晶片模式不生效** | `appsettings.json` 配置錯誤 | 檢查 `MultiChipView.Enabled = true` 和 `ChipNames` |
| **切換 Tab 時 CRC 不更新** | 未覆寫 `RegisterView` 屬性 | 檢查 GxxxxViewModel 是否覆寫 `RegisterView` |
| **BackDoor 進入失敗** | I2C 位址錯誤 | 檢查 `GetI2cAddress()` 是否正確轉換 7-bit → 8-bit |
| **G8202L BackDoor 卡住** | HV 模式未關閉 | 確保使用 `try...finally` 模式 |
| **GPIO Loop 無法停止** | 未實作 `CancellationTokenSource` | 檢查 `_gpioCts?.Cancel()` 是否被呼叫 |
| **Open Register 重複開啟視窗** | 未追蹤已開啟的視窗 | 檢查 `_openRegisterWindows` 字典邏輯 |
| **記憶體洩漏** | Specific ViewModel 未 Dispose | 檢查 `OnSelectedChipChangedCoreAsync` 是否 Dispose 舊 ViewModel |
| **G8202P 電壓控制重複寫入** (已修復) | 手動 WriteRegisterCommand | 使用 AutoWrite 機制，更新 Register.Value 即可 (commit 3a2e73c) |
| **視窗與標籤不同步** (已修復) | 未共享 ViewModel | 使用 `_tabRegisterViewModels` 共享實例 (commit a48e6a5) |

---

## 📚 關鍵檔案位置

| 類型 | 檔案路徑 |
|------|---------|
| **Family ViewModel** | `ViewModels/Families/GxxxxViewModel.cs` |
| **Specific ViewModels** | `ViewModels/G8202lViewModel.cs`<br/>`ViewModels/G8202pViewModel.cs` |
| **Base Classes** | `ViewModels/Base/ChipFamilyViewModelBase.cs`<br/>`ViewModels/Base/SpecificChipViewModelBase.cs` |
| **晶片定義** | `chips/GXXXX.json` |
| **GPIO 配置** | `configuration/gpio_config.json` |
| **系統設定** | `appsettings.json` (根目錄) |
| **DI 註冊** | `Services/Infrastructure/ServiceCollectionExtensions.cs` |

---

## 🎯 關鍵設計原則

1. **OPT-2 Template Method**: 基類定義流程，子類覆寫 Hook
2. **多實例 vs 快照**: V2 多晶片模式使用獨立 RegisterViewViewModel 實例，不使用快照
3. **RegisterView 覆寫**: 多晶片模式下返回當前 Tab 的實例
4. **Shared ViewModel**: Tab 與 Window 共享同一 ViewModel 實例實現零延遲同步 (2026-02-02)
5. **AutoWrite 優先**: G8202P 電壓控制依賴 AutoWrite，避免手動 WriteRegisterCommand (2026-02-02)
6. **Try...Finally**: G8202L BackDoor 必須使用以確保 HV 模式關閉
7. **Fire-and-Forget**: PEN Control 使用非同步模式避免 UI 阻塞
8. **CancellationToken**: GPIO Loop 使用 CTS 實現乾淨的取消邏輯

---

## 📝 最近更新

### 2026-02-02
- **G8202P 電壓控制優化** (commit 3a2e73c): 消除重複硬體寫入，減少 50% I2C 匯流排負載
- **視窗-標籤同步** (commit a48e6a5): 實作共享 ViewModel 架構，實現零延遲雙向同步
- **標籤切換行為文件** (commit 423de27): 新增完整的標籤切換行為說明

---

**最後更新**: 2026-02-02
**完整文件**: [GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md](GXXXX_IMPLEMENTATION_DESIGN_GUIDE.md)
**維護者**: Bill Wang
