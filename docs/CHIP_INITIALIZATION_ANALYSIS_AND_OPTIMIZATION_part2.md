# GmtTestTool 晶片初始化分析 - Part 2: 不同場景處理

## 2.2 不同晶片系列的選擇行為差異

### 2.2.1 MxxxxViewModel 行為分析

**檔案**: `ViewModels/Families/MxxxxViewModel.cs`

**現況實作邏輯**:
```csharp
public async Task InitializeAsync()
{
    // 載入晶片定義
    var devices = _chipDefinitionLoader.LoadDefinitions("MXXXX");
    AvailableChips = new ObservableCollection<ChipData>(...);

    // 嘗試從 ChipStateService 獲取晶片名稱
    string? chipName = _chipStateService.CurrentChipName;

    if (!string.IsNullOrEmpty(chipName))
    {
        // 嘗試匹配並選擇
        var match = AvailableChips.FirstOrDefault(c => c.Name == chipName);
        if (match != null)
        {
            SelectedChip = match;  // ✅ 自動選擇
            return;
        }
    }

    // ❌ 如果沒有匹配或 chipName 為 null,則不自動選擇
    // 用戶必須手動從下拉選單選擇
}
```

**決策樹**:
```
MxxxxViewModel.InitializeAsync()
         │
         ▼
  LoadDefinitions("MXXXX")
         │
         ▼
  建立 AvailableChips 列表
         │
         ▼
  讀取 ChipStateService.CurrentChipName
         │
         ▼
    ┌────────────┐
    │ chipName?  │
    └─┬────────┬─┘
      │ null   │ 有值
      ▼        ▼
  不做任何事  嘗試匹配 AvailableChips
      │        │
      │        ▼
      │   ┌─────────┐
      │   │ 匹配成功?│
      │   └─┬─────┬─┘
      │     │YES  │NO
      │     ▼     │
      │  設定 SelectedChip
      │     │     │
      └─────┴─────┘
            │
            ▼
  等待用戶手動選擇
```

---

### 2.2.2 GxxxxViewModel 行為分析

**檔案**: `ViewModels/Families/GxxxxViewModel.cs`

**特殊功能**: 支援多晶片模式

**現況實作邏輯**:
```csharp
public async Task InitializeAsync()
{
    // 載入晶片定義
    var devices = _chipDefinitionLoader.LoadDefinitions("GXXXX");
    AvailableChips = new ObservableCollection<ChipData>(...);

    // 檢查是否為多晶片模式
    var settings = SystemSettings.Load();
    if (settings.MultiChipView?.Enabled == true)
    {
        // 多晶片模式：建立多個 Tab
        foreach (var chipName in settings.MultiChipView.ChipNames)
        {
            CreateMultiChipTab(chipName);
        }
        IsMultiChipMode = true;
        return;  // ✅ 多晶片模式不使用下拉選單
    }

    // 單晶片模式：與 MxxxxViewModel 類似邏輯
    string? chipName = _chipStateService.CurrentChipName;
    if (!string.IsNullOrEmpty(chipName))
    {
        var match = AvailableChips.FirstOrDefault(c => c.Name == chipName);
        if (match != null)
        {
            SelectedChip = match;
        }
    }
}
```

**決策樹**:
```
GxxxxViewModel.InitializeAsync()
         │
         ▼
  LoadDefinitions("GXXXX")
         │
         ▼
  讀取 appsettings.json.multiChipView
         │
         ▼
    ┌─────────────┐
    │ enabled?    │
    └─┬─────────┬─┘
      │ true    │ false
      ▼         ▼
  ┌─────────┐  ┌──────────────────┐
  │多晶片模式│  │ 單晶片模式        │
  └────┬────┘  │ (與 MXXXX 類似)  │
       │       └──────────────────┘
       ▼
  遍歷 chipNames[]
       │
       ▼
  為每個晶片建立 Tab
  (MultiChipTabViewModel)
       │
       ▼
  隱藏下拉選單
  顯示 TabControl
       │
       ▼
    完成初始化
```

---

### 2.2.3 GenericChipFamilyViewModel 問題分析

**檔案**: `ViewModels/Families/GenericChipFamilyViewModel.cs`

**⚠️ 問題**: 缺少自動選擇邏輯

**現況實作**:
```csharp
public void Initialize()
{
    if (string.IsNullOrEmpty(FamilyName)) return;

    // 載入指定系列的晶片定義
    var devices = _chipDefinitionLoader.LoadDefinitions(FamilyName);
    
    if (devices.Any())
    {
        var allChips = devices.SelectMany(d => d.Chips).ToList();
        AvailableChips = new ObservableCollection<ChipData>(allChips);
    }

    // ❌ 注意：這裡沒有自動選擇邏輯！
    // 完全依賴 OnSelectedChipChanged 事件觸發
}

// 當用戶或其他 ViewModel 觸發選擇時才執行
async partial void OnSelectedChipChanged(ChipData? value)
{
    if (value == null) return;

    // 通知全域服務
    _chipStateService.SelectChip(value.Name, this);

    // 載入暫存器定義
    await _registerViewViewModel.SelectChipByNameAsync(value.Name, FamilyName);
}
```

**問題點總結**:
- ❌ 沒有讀取 `ChipStateService.CurrentChipName` 並嘗試自動選擇
- ❌ 如果 `appsettings.json` 中有設定晶片名稱,Generic Family 不會自動載入
- ❌ 用戶必須每次手動選擇,即使配置檔案已指定
- ⚠️ 與 MXXXX/GXXXX 的行為不一致

---

### 2.3 全域晶片變更同步機制

#### 2.3.1 跨系列切換流程

**場景**: 使用者從 RegisterViewWindow 或其他視窗選擇了不同系列的晶片

**檔案**: `ViewModels/MainViewModel.cs`

**實作邏輯**:
```csharp
// 在建構子中訂閱全域晶片變更事件
_chipStateService.ChipChanged += OnGlobalChipChanged;

private void OnGlobalChipChanged(string? chipName, object sender)
{
    // 防止重複處理
    if (sender == this || string.IsNullOrEmpty(chipName)) return;

    // 冷卻機制：2秒內忽略重複事件
    var now = DateTime.UtcNow;
    var elapsed = (now - _lastChipChangeTime).TotalMilliseconds;
    if (elapsed < CHIP_CHANGE_COOLDOWN_MS) return;

    _lastGlobalChipChange = chipName;
    _lastChipChangeTime = now;

    // 執行跨系列切換
    _ = GlobalSelectChipAsync(chipName);
}

public async Task<bool> GlobalSelectChipAsync(string chipTag)
{
    // 1. 搜尋所有 JSON 檔案,找出該晶片所屬的 Family
    string chipsFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips");
    string? targetFamily = null;
    
    foreach (var file in Directory.GetFiles(chipsFolder, "*.json"))
    {
        string json = File.ReadAllText(file);
        if (json.Contains($"\"name\": \"{chipTag}\""))
        {
            targetFamily = Path.GetFileNameWithoutExtension(file);
            break;
        }
    }

    if (string.IsNullOrEmpty(targetFamily)) return false;

    // 2. 如果當前 Family 不符,切換 Family ViewModel
    if (CurrentFamilyViewModel?.FamilyName != targetFamily)
    {
        if (targetFamily.Equals("MXXXX", StringComparison.OrdinalIgnoreCase))
        {
            CurrentFamilyViewModel = _serviceProvider.GetRequiredService<MxxxxViewModel>();
        }
        else
        {
            var genericVM = new GenericChipFamilyViewModel(...);
            genericVM.FamilyName = targetFamily;
            CurrentFamilyViewModel = genericVM;
        }
    }

    // 3. 在選中的系列中選中具體晶片
    await CurrentFamilyViewModel.SelectChipAsync(chipTag);
    _chipStateService.SelectChip(chipTag, this);
    return true;
}
```

**流程圖**:
```
                ChipChanged 事件觸發
                        │
                        ▼
              ┌──────────────────┐
              │ 冷卻時間檢查      │
              │ (2秒內忽略)       │
              └────┬─────────────┘
                   │ 通過
                   ▼
         ┌──────────────────────┐
         │ 遍歷 chips/*.json     │
         │ 搜尋晶片名稱          │
         └────┬─────────────────┘
              │
              ▼
         ┌────────────┐
         │ 找到 Family?│
         └─┬────────┬─┘
           │ YES    │ NO
           ▼        ▼
      比較當前 Family  返回 false
           │
           ▼
    ┌──────────────┐
    │ Family 不同?  │
    └─┬──────────┬─┘
      │ YES      │ NO
      ▼          │
  切換 FamilyVM   │
      │          │
      └──────┬───┘
             ▼
    在 Family 中選擇晶片
             │
             ▼
       返回 true
```

---

### 2.4 不同場景的處理邏輯總結表

| 場景 | appsettings.json chipName | Registry LastSelectedChip | OperationMode | 實際行為 | 結果 |
|:---|:---:|:---:|:---:|:---|:---:|
| **場景 1** | `"M8322CA"` | `"M8322BB"` | UserMode | appsettings.json 優先 | ✅ 自動選擇 M8322CA |
| **場景 2** | `null` | `"M8322BB"` | UserMode | UserMode 忽略 Registry | ❌ 不自動選擇 |
| **場景 3** | `null` | `"M8322BB"` | Engineering | Engineering 讀取 Registry | ✅ 自動選擇 M8322BB |
| **場景 4** | `null` | `null` | UserMode | 無任何配置 | ❌ 等待手動選擇 |
| **場景 5** | `"M8322CA"` | - | Any | 最高優先級 | ✅ 自動選擇 M8322CA |
| **場景 6 (Generic)** | `"CustomChip"` | - | Any | **Generic 缺少邏輯** | ⚠️ **不會自動選擇** |
| **場景 7 (GXXXX Multi)** | `multiChipView.enabled` | - | Any | 多晶片特殊模式 | ✅ 自動載入所有 chipNames |

**圖示說明**:
- ✅ **正常運作**: 符合預期行為
- ❌ **按設計不選擇**: 需要用戶互動,這是預期行為
- ⚠️ **潛在問題**: 邏輯不一致或缺失,需要修復

---

### 2.5 偽代碼總結 - 完整啟動流程

```python
# ===== App.xaml.cs =====
def OnStartup():
    # Phase 1: 前置檢查
    if not acquire_mutex("GmtTestTool"):
        show_message("應用程式已在運行")
        exit()
    
    setup_global_exception_handling()
    initialize_registry()
    register_global_hotkeys()
    
    # Phase 2: DI 容器建立
    service_provider = build_di_container()
    
    # ChipStateService 在這裡初始化
    # ↓ 內部邏輯:
    #   settings = load_system_json()
    #   if settings.chipName:
    #       current_chip = settings.chipName  # ← 優先級 1
    #   elif operation_mode != UserMode:
    #       current_chip = registry.get("LastSelectedChi
