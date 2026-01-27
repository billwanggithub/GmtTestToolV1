# GmtTestTool 晶片初始化與啟動流程完整分析

> **版本**: v1.0  
> **日期**: 2026-01-24  
> **作者**: Claude AI Assistant

---

## 目錄

1. [啟動流程概覽](#啟動流程概覽)
2. [晶片選擇優先級邏輯](#晶片選擇優先級邏輯)
3. [不同場景處理](#不同場景處理)
4. [實作細節](#實作細節)

---

## 啟動流程概覽

### 完整啟動序列

```
User 啟動應用
    ↓
App.xaml.cs::OnStartup()
    ├─ 1. 單實例檢查 (Mutex)
    ├─ 2. SetupGlobalExceptionHandling()
    ├─ 3. InitializeRegistry()
    ├─ 4. RegisterGlobalKeys()
    ├─ 5. BuildServiceProvider() (DI 容器建立)
    │   ├─ ChipStateService 初始化
    │   │   └─ 讀取 appsettings.json + Registry → CurrentChipName
    │   └─ UsbConnectionViewModel 初始化
    │       └─ 啟動 USB 裝置監控
    ├─ 6. Show MainWindow
    │   └─ MainViewModel.InitializeAsync()
    │       ├─ OpenConsole()
    │       ├─ PerformStartupFlowAsync()
    │       │   ├─ USB Detection (500-1500ms)
    │       │   ├─ Firmware Query (200-500ms)
    │       │   └─ Hardware Init (100-300ms)
    │       └─ RouteToChipFamilyAsync()
    │           ├─ 讀取 appsettings.json::chipFamily
    │           ├─ 創建 FamilyViewModel
    │           └─ FamilyViewModel.InitializeAsync()
    │               ├─ LoadDefinitions() (50-100ms)
    │               ├─ 自動選擇晶片
    │               └─ LoadChipDefinition() (100-300ms)
    └─ 顯示主介面
```

### 時間分析

| 階段 | 時間 | 可優化 |
|:---|:---:|:---:|
| App Startup | <50ms | ❌ |
| DI Container | 100-200ms | ✅ |
| USB Detection | 500-1500ms | ❌ (硬體限制) |
| Firmware Query | 200-500ms | ❌ |
| Chip Loading | 50-100ms | ✅ (並行) |
| Register Tree | 100-300ms | ✅ |
| **總計** | **1.0-2.7秒** | **~15% 可優化** |

---

## 晶片選擇優先級邏輯

### ChipStateService 初始化

**檔案**: `Services/Data/ChipStateService.cs`

```csharp
public ChipStateService(IRegistryCacheService registryCache, 
                       IOperationModeService operationModeService)
{
    // 優先順序: appsettings.json > Registry > null
    
    var settings = SystemSettings.Load();
    if (!string.IsNullOrEmpty(settings.ChipName))
    {
        _currentChipName = settings.ChipName;  // ← 優先級 1
    }
    else if (_operationModeService.CurrentMode != OperationMode.UserMode)
    {
        _currentChipName = _registryCache.GetValue<string?>("LastSelectedChip", null);  // ← 優先級 2
    }
    else
    {
        _currentChipName = null;  // ← 優先級 3
    }
}
```

### 決策流程圖

```
讀取 appsettings.json::chipName
         │
         ▼
    ┌─────────┐
    │ 有值?    │
    └─┬─────┬─┘
      │YES  │NO
      ▼     ▼
   使用該值  檢查 OperationMode
      │     │
      │     ▼
      │  ┌────────────┐
      │  │ UserMode?  │
      │  └─┬────────┬─┘
      │    │YES     │NO
      │    ▼        ▼
      │  設為 null  讀取 Registry
      │    │        │
      └────┴────────┘
           │
           ▼
    CurrentChipName
```

---

## 不同場景處理

### 場景總結表

| 場景 | appsettings.json | Registry | OperationMode | 結果 |
|:---|:---:|:---:|:---:|:---|
| **1** | `"M8322CA"` | `"M8322BB"` | UserMode | ✅ 自動選 M8322CA |
| **2** | `null` | `"M8322BB"` | UserMode | ❌ 不自動選 |
| **3** | `null` | `"M8322BB"` | Engineering | ✅ 自動選 M8322BB |
| **4** | `null` | `null` | UserMode | ❌ 等待手動選 |
| **5** | `"M8322CA"` | - | Any | ✅ 自動選 M8322CA |
| **6 (Generic)** | `"CustomChip"` | - | Any | ⚠️ **不會自動選** |
| **7 (GXXXX Multi)** | `enabled=true` | - | Any | ✅ 載入所有 chips |

**圖示**:
- ✅ 正常運作
- ❌ 按設計不選擇 (需用戶互動)
- ⚠️ 潛在問題 (邏輯不一致)

---

## 實作細節

### MxxxxViewModel 行為

```csharp
public async Task InitializeAsync()
{
    var devices = _chipDefinitionLoader.LoadDefinitions("MXXXX");
    AvailableChips = new ObservableCollection<ChipData>(...);

    string? chipName = _chipStateService.CurrentChipName;

    if (!string.IsNullOrEmpty(chipName))
    {
        var match = AvailableChips.FirstOrDefault(c => c.Name == chipName);
        if (match != null)
        {
            SelectedChip = match;  // ✅ 自動選擇
            return;
        }
    }
    
    // ❌ 沒有匹配則不選擇
}
```

### GenericChipFamilyViewModel 問題

```csharp
public void Initialize()
{
    var devices = _chipDefinitionLoader.LoadDefinitions(FamilyName);
    AvailableChips = new ObservableCollection<ChipData>(...);
    
    // ❌ 問題：這裡沒有自動選擇邏輯！
    // ❌ 即使 ChipStateService.CurrentChipName 有值也不處理
}
```

**影響**: 使用 Generic Family 的晶片系列無法享受自動選擇功能

---

## 跨系列切換機制

### GlobalSelectChipAsync 流程

```csharp
public async Task<bool> GlobalSelectChipAsync(string chipTag)
{
    // 1. 搜尋所有 JSON,找出該晶片所屬的 Family
    string? targetFamily = FindFamilyContainingChip(chipTag);
    
    // 2. 如果當前 Family 不符,切換 Family ViewModel
    if (CurrentFamilyViewModel?.FamilyName != targetFamily)
    {
        SwitchToFamily(targetFamily);
    }
    
    // 3. 在選中的系列中選中具體晶片
    await CurrentFamilyViewModel.SelectChipAsync(chipTag);
    return true;
}
```

**特點**:
- 支援跨系列自動切換
- 2 秒冷卻機制防止重複事件
- 事件發送者排除機制 (sender == this)

---

## 偽代碼總結

```python
# ===== 啟動流程偽代碼 =====

def app_startup():
    if not acquire_mutex():
        exit("Already running")
    
    setup_exception_handling()
    init_registry()
    
    service_provider = build_di_container()
    # ↑ ChipStateService 在此初始化並讀取配置
    
    main_window.show()
    # ↓ 觸發 MainViewModel.InitializeAsync()


async def main_vm_initialize():
    open_console()
    
    # USB 偵測與硬體初始化 (序列)
    await usb_detection()  # 500-1500ms
    await firmware_query()  # 200-500ms
    await hardware_init()  # 100-300ms
    
    # 晶片系列路由
    await route_to_chip_family()


async def route_to_chip_family():
    settings = load_system_json()
    chip_family = settings.chipFamily
    
    if chip_family == "MXXXX":
        family_vm = create_mxxxx_vm()
    elif chip_family == "GXXXX":
        family_vm = create_gxxxx_vm()
    else:
        family_vm = create_generic_vm(chip_family)
    
    await family_vm.initialize_async()


# ===== 晶片選擇偽代碼 =====

async def family_vm_initialize():
    # 載入晶片定義
    devices = load_definitions(family_name)  # 50-100ms
    available_chips = extract_chips(devices)
    
    # GXXXX 特殊邏輯
    if is_multi_chip_mode():
        create_multi_chip_tabs()
        return
    
    # 自動選擇邏輯
    target_chip = chip_state_service.current_chip_name
    
    if target_chip:
        match = find_chip(target_chip)
        if match:
            selected_chip = match  # ← 觸發載入
        else:
            log("Chip not found")
    else:
        log("No chip specified")


# ===== Generic Family 問題 =====

def generic_vm_initialize():  # ⚠️ 同步方法
    devices = load_definitions(family_name)
    available_chips = extract_chips(devices)
    
    # ❌ 缺少自動選擇邏輯！
    # ❌ 不讀取 chip_state_service.current_chip_name
```

---

## 關鍵發現與建議

### 問題總結

1. **❌ GenericChipFamilyViewModel 缺少自動選擇**
   - 影響: 使用 Generic Family 的晶片無法自動載入
   - 建議: 實作抽象基類統一邏輯

2. **⚠️ 啟動日誌可見性差**
   - 影響: USB 偵測等早期階段日誌不可見
   - 建議: 提前開啟控制台或實作啟動畫面

3. **⚠️ 錯誤處理不完整**
   - 影響: JSON 載入失敗無法恢復
   - 建議: 實作嵌入式資源回退機制

4. **⚠️ 序列化啟動流程**
   - 影響: 啟動時間 1-2.7 秒,部分可優化
   - 建議: 並行化獨立任務 (晶片載入 + USB 偵測)

### 優化優先級

1. 🔴 **P0**: 統一晶片選擇邏輯 (修復不一致)
2. 🔴 **P0**: 增強錯誤處理 (提升穩定性)
3. 🟡 **P1**: 優化啟動時間 (改善體驗)
4. 🟢 **P2**: 工作階段保存 (進階功能)

---

**完整優化方案請參考**: `CHIP_INITIALIZATION_OPTIMIZATION_PLAN.md`
