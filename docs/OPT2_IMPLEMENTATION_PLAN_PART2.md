# OPT-2 實施計劃 - Part 2: 詳細步驟

## Step 1: 更新 IChipFamilyViewModel 介面

**檔案**: `Interfaces/IChipFamilyViewModel.cs`

**變更內容**:
```csharp
public interface IChipFamilyViewModel : IDisposable, INotifyPropertyChanged
{
    // ... existing members ...
    
    // ✅ NEW: Unified initialization method
    /// <summary>
    /// 初始化晶片家族:載入晶片定義並執行自動選擇
    /// </summary>
    Task InitializeAsync();
    
    // Existing method
    Task SelectChipAsync(string chipName);
}
```

**測試**: 確保專案編譯 (現有實作會顯示錯誤,預期行為)

---

## Step 2: 建立 ChipFamilyViewModelBase 抽象基類

**檔案**: `ViewModels/Families/ChipFamilyViewModelBase.cs` (NEW FILE)

**關鍵設計**:
1. **Protected DI fields**: 子類可存取
2. **Template Method**: `InitializeAsync()` 定義標準流程
3. **Virtual Hooks**: `OnAfterChipsLoadedAsync()`, `OnSelectedChipChangedCoreAsync()`
4. **統一優先級**: `AutoSelectChipAsync()` 實作 Priority 1→2→3

**核心方法**:

```csharp
/// <summary>
/// Template Method: 初始化晶片家族的標準流程
/// </summary>
public async Task InitializeAsync()
{
    try
    {
        // Step 1: Load chip definitions
        await LoadChipDefinitionsAsync();
        
        if (!AvailableChips.Any())
        {
            _logger.Warning($"[{FamilyName}] 未找到任何晶片定義");
            return;
        }

        // Step 2: Hook - 子類可覆寫
        await OnAfterChipsLoadedAsync();

        // Step 3: Auto-select chip (統一邏輯)
        await AutoSelectChipAsync();
    }
    catch (Exception ex)
    {
        _logger.Error($"[{FamilyName}] 初始化失敗: {ex.Message}");
    }
}

/// <summary>
/// 自動選擇晶片 (Unified selection priority)
/// </summary>
protected virtual async Task AutoSelectChipAsync()
{
    string? targetChipName = null;

    // Priority 1: appsettings.json
    var settings = SystemSettings.Load();
    if (!string.IsNullOrEmpty(settings.ChipName))
    {
        targetChipName = settings.ChipName;
        _logger.Debug($"[{FamilyName}] Priority 1: appsettings.json → '{targetChipName}'");
    }

    // Priority 2: Registry (only in Engineering/BackDoor Mode)
    if (string.IsNullOrEmpty(targetChipName) && 
        _operationModeService.CurrentMode != OperationMode.UserMode)
    {
        targetChipName = LoadLastSelectedChipFromRegistry();
        if (!string.IsNullOrEmpty(targetChipName))
        {
            _logger.Debug($"[{FamilyName}] Priority 2: Registry → '{targetChipName}'");
        }
    }

    // Attempt selection
    if (!string.IsNullOrEmpty(targetChipName))
    {
        await SelectChipAsync(targetChipName);
    }
    else
    {
        _logger.Debug($"[{FamilyName}] Priority 3: 無預設晶片,等待使用者選擇");
    }
}

/// <summary>
/// Hook: 晶片定義載入後執行 (子類可覆寫)
/// </summary>
protected virtual Task OnAfterChipsLoadedAsync()
{
    return Task.CompletedTask; // Default: No-op
}

/// <summary>
/// Hook: 晶片變更時執行 (子類可覆寫)
/// </summary>
protected virtual Task OnSelectedChipChangedCoreAsync(ChipData chipData)
{
    // Default: Generic ViewModel
    if (CurrentChip is IDisposable disposable) disposable.Dispose();
    CurrentChip = new Chips.GenericSpecificChipViewModel(chipData.Name, _registerViewViewModel);
    
    if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
    {
        baseVm.RegisterView = _registerViewViewModel;
    }
    
    return Task.CompletedTask;
}
```

**完整實作**: 約 380 lines (包含 DI, 屬性, 事件處理, Registry, Proxy Commands)

---

## Step 3: 重構 MxxxxViewModel

**檔案**: `ViewModels/Families/MxxxxViewModel.cs`

**變更摘要**:
1. 繼承改為 `ChipFamilyViewModelBase`
2. 移除重複的 DI fields (Lines 23-29)
3. 移除重複的屬性 (Lines 32, 37, 54-65)
4. 建構子呼叫 `base(...)`,移除重複的事件訂閱
5. 刪除 `InitializeFamily()` 方法 (Lines 187-246)
6. 刪除 `OnGlobalChipChanged()`, `OnOperationModeChanged()` (基類已實作)
7. 刪除 Registry 方法 (Lines 320-347)
8. 刪除重複的 Proxy Commands (Lines 391-419)
9. Override `OnSelectedChipChangedCoreAsync()` 處理 MXXXX 特定邏輯
10. Override `FamilyName` 屬性

**關鍵變更**:

```csharp
// ❌ BEFORE
public partial class MxxxxViewModel : ObservableObject, IChipFamilyViewModel
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ChipDefinitionLoader _chipDefinitionLoader;
    // ...
    
    public MxxxxViewModel(IServiceProvider sp, ...) 
    {
        _serviceProvider = sp;
        // ...
        InitializeFamily();
    }
    
    private void InitializeFamily() { /* 200 lines */ }
}

// ✅ AFTER
public partial class MxxxxViewModel : ChipFamilyViewModelBase
{
    // Only MXXXX-specific fields
    private readonly IMxxxxOperationService _mxxxOpService;
    
    public override string FamilyName => "MXXXX";
    
    public MxxxxViewModel(IServiceProvider sp, ..., IMxxxxOperationService mxxxOpService)
        : base(sp, chipLoader, registerVm, opModeService, chipStateService, logger)
    {
        _mxxxOpService = mxxxOpService;
        
        _mxxxOpService.ModeChanged += (s, mode) =>
        {
            MxxxxOpMode = mode;
            OnPropertyChanged(nameof(MxxxxOpStatusColor));
            UpdateModeCommands();
        };
        
        // ❌ 不再呼叫 InitializeFamily()
        // ✅ 改由 MainViewModel 呼叫 InitializeAsync()
    }
    
    protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
    {
        if (CurrentChip is IDisposable disposable) disposable.Dispose();
        
        CurrentChip = ResolveSpecificViewModel(chipData.Name);
        
        if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
        {
            baseVm.RegisterView = _registerViewViewModel;
        }
        
        SyncPgmOptions(chipData);
        
        var protocol = _serviceProvider.GetRequiredService<IMxxxxProtocolService>();
        var strategy = new MxxxxSpecificStrategy(protocol, chipData, _logger);
        _mxxxOpService.SetStrategy(strategy);
        
        await Task.CompletedTask;
    }
}
```

**保留**: PGM 設定, MXXXX Operation Mode Commands, 特定工具開啟命令

**預期結果**: 537 lines → ~250 lines (↓53%)

