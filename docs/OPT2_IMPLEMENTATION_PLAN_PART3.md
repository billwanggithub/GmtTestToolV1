# OPT-2 實施計劃 - Part 3: GxxxxViewModel & GenericChipFamilyViewModel

## Step 4: 重構 GxxxxViewModel

**檔案**: `ViewModels/Families/GxxxxViewModel.cs`

**特殊挑戰**: 多晶片模式需要跳過自動選擇邏輯

**解決方案**: Override `OnAfterChipsLoadedAsync()` 並提前返回

**關鍵變更**:

```csharp
// ✅ AFTER
public partial class GxxxxViewModel : ChipFamilyViewModelBase
{
    private readonly IMcuService _mcuService;
    
    public override string FamilyName => "GXXXX";
    
    // Multi-chip mode 需要自定義 RegisterView 邏輯
    public override RegisterViewViewModel RegisterView
    {
        get
        {
            if (IsMultiChipMode && SelectedTabIndex >= 0 && SelectedTabIndex < MultiChipTabs.Count)
            {
                var vm = MultiChipTabs[SelectedTabIndex].ViewModel as Base.SpecificChipViewModelBase;
                if (vm?.RegisterView is RegisterViewViewModel concreteVm)
                {
                    return concreteVm;
                }
            }
            return _registerViewViewModel;
        }
    }
    
    public GxxxxViewModel(/* params */)
        : base(sp, chipLoader, registerVm, opModeService, chipStateService, logger)
    {
        _mcuService = mcuService;
        InitializeGpio();
        
        // ❌ 不再呼叫 InitializeFamily()
    }
    
    /// <summary>
    /// Hook: 檢查多晶片模式,如果啟用則跳過自動選擇
    /// </summary>
    protected override async Task OnAfterChipsLoadedAsync()
    {
        var settings = Models.SystemSettings.Load();
        if (settings.MultiChipView?.Enabled == true && settings.MultiChipView.ChipNames.Any())
        {
            IsMultiChipMode = true;
            await LoadMultiChipViewAsync(settings.MultiChipView.ChipNames);
            
            // ⚠️ CRITICAL: Return early to skip auto-selection
            // Multi-chip mode uses tabs, no single "SelectedChip"
            return;
        }
        
        // Single-chip mode: Continue to base class auto-selection
        IsMultiChipMode = false;
        await base.OnAfterChipsLoadedAsync();
    }
    
    protected override async Task OnSelectedChipChangedCoreAsync(ChipData chipData)
    {
        if (CurrentChip is IDisposable disposable) disposable.Dispose();
        
        CurrentChip = ResolveSpecificViewModel(chipData.Name);
        
        if (CurrentChip is Base.SpecificChipViewModelBase baseVm)
        {
            baseVm.RegisterView = _registerViewViewModel;
        }
        
        await Task.CompletedTask;
    }
    
    private async Task LoadMultiChipViewAsync(List<string> chipNames)
    {
        // ... (existing logic, change void to Task)
    }
}
```

**保留**: GPIO 控制, 多晶片視圖邏輯, PEN 控制

**預期結果**: 771 lines → ~400 lines (↓48%)

---

## Step 5: 重構 GenericChipFamilyViewModel

**檔案**: `ViewModels/Families/GenericChipFamilyViewModel.cs`

**目標**: 最大程度簡化,獲得完整自動選擇功能

**最終結果** (~50 lines):

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Interfaces;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace GmtTestTool.ViewModels.Families
{
    /// <summary>
    /// 通用晶片家族 ViewModel (用於自定義家族)
    /// 完全依賴基類邏輯,只需設定 FamilyName
    /// </summary>
    public partial class GenericChipFamilyViewModel : ChipFamilyViewModelBase
    {
        [ObservableProperty]
        private string _familyName = string.Empty;

        public override string FamilyName => _familyName;

        public GenericChipFamilyViewModel(
            IServiceProvider serviceProvider,
            ChipDefinitionLoader chipDefinitionLoader,
            RegisterViewViewModel registerViewViewModel,
            IOperationModeService operationModeService,
            IChipStateService chipStateService,
            ILogger logger)
            : base(serviceProvider, chipDefinitionLoader, registerViewViewModel, 
                   operationModeService, chipStateService, logger)
        {
            // ✅ All initialization logic now in base class!
        }

        /// <summary>
        /// 設定家族名稱 (由 MainViewModel 呼叫)
        /// </summary>
        public void SetFamilyName(string familyName)
        {
            _familyName = familyName;
        }

        // ✅ That's it! All other logic inherited from base class.
        // - LoadChipDefinitionsAsync() → Base class
        // - AutoSelectChipAsync() → Base class ✅ FIX for Scenario 6
        // - OnSelectedChipChanged() → Base class
        // - SaveSnapshotCommand → Base class
        // - OpenRegisterViewCommand → Base class
    }
}
```

**預期結果**: 189 lines → ~50 lines (↓73%)

**關鍵改善**: ✅ 自動選擇功能現在可用 (修復 Scenario 6)

---

## Step 6: 更新 MainViewModel.RouteToChipFamilyAsync()

**檔案**: `ViewModels/MainViewModel.cs`

**位置**: Lines 364-411

**變更內容**:

```csharp
private async Task RouteToChipFamilyAsync()
{
    try
    {
        var settings = SystemSettings.Load();
        string chipFamily = settings.ChipFamily;

        _logger.Information($"Routing to Chip Family: {chipFamily}");

        if (CurrentFamilyViewModel != null)
        {
            CurrentFamilyViewModel.Dispose();
        }

        if (string.Equals(chipFamily, "MXXXX", StringComparison.OrdinalIgnoreCase))
        {
            var mxxxxVm = _serviceProvider.GetRequiredService<MxxxxViewModel>();
            await mxxxxVm.InitializeAsync(); // ✅ NEW
            CurrentFamilyViewModel = mxxxxVm;
        }
        else if (string.Equals(chipFamily, "GXXXX", StringComparison.OrdinalIgnoreCase))
        {
            var gxxxxVm = _serviceProvider.GetRequiredService<GxxxxViewModel>();
            await gxxxxVm.InitializeAsync(); // ✅ NEW
            CurrentFamilyViewModel = gxxxxVm;
        }
        else
        {
            var genericVM = _serviceProvider.GetRequiredService<GenericChipFamilyViewModel>();
            genericVM.SetFamilyName(string.IsNullOrEmpty(chipFamily) ? "MXXXX" : chipFamily); // ✅ UPDATED
            await genericVM.InitializeAsync(); // ✅ NEW (替換 Initialize())
            CurrentFamilyViewModel = genericVM;
        }

        // 通知屬性變更
        OnPropertyChanged(nameof(IsGxxxxChipSelected));
        OnPropertyChanged(nameof(ShowGxxxxEngineeringMenu));
        // ...
    }
    catch (Exception ex)
    {
        _logger.Error($"Failed to route to chip family: {ex.Message}");
        CustomMessageBox.Show($"Failed to load chip family. See logs for details.", 
                              "Startup Error", MsgBoxButton.OK, MsgBoxImage.Error);
    }
}
```

**測試**: 確保所有 3 種路由正常工作

