# OPT-2: 晶片選擇邏輯統一化 - 詳細實施計劃

> **版本**: v1.0  
> **日期**: 2026-01-24  
> **優先級**: 🔴 P0  
> **預估工時**: 3-4 小時  
> **狀態**: 準備實施 (Plan Mode → Implementation Ready)

---

## 📋 執行摘要

**問題**: `GenericChipFamilyViewModel` 缺少自動選擇邏輯,導致使用自定義晶片家族時,即使 `appsettings.json::chipName` 已設定,仍需手動選擇晶片。同時, `MxxxxViewModel` 與 `GxxxxViewModel` 包含約 200 行重複的初始化代碼。

**解決方案**: 使用 **Template Method Pattern** 建立抽象基類 `ChipFamilyViewModelBase`,統一晶片載入與自動選擇邏輯。

**預期效益**:
- ✅ 消除 ~200 行重複代碼
- ✅ GenericChipFamilyViewModel 獲得完整自動選擇功能 (修復 Scenario 6)
- ✅ 未來新增晶片家族更簡單 (只需繼承基類)
- ✅ 降低維護成本與 bug 風險

---

## 🎯 架構設計

### Template Method Pattern 架構圖

```
IChipFamilyViewModel (Interface)
    ↓
ChipFamilyViewModelBase (Abstract Base Class) ← NEW
    ├─ [Implemented] InitializeAsync() - Template Method
    ├─ [Implemented] LoadChipDefinitionsAsync() - Common logic
    ├─ [Implemented] AutoSelectChipAsync() - Unified selection priority
    ├─ [Virtual Hook] OnAfterChipsLoadedAsync() - Override point for family-specific logic
    └─ [Virtual Hook] OnSelectedChipChangedAsync() - Override point for chip switching logic
    ↓
    ├─ MxxxxViewModel (refactored)
    ├─ GxxxxViewModel (refactored)
    └─ GenericChipFamilyViewModel (refactored) ✅ Gets auto-selection for free
```

### 晶片選擇優先級 (統一實作於基類)

```
Priority 1: appsettings.json → chipName field
    ↓ (if empty or not found)
Priority 2: Registry → LastSelectedChip (only in Engineering/BackDoor Mode)
    ↓ (if empty or not found)
Priority 3: null (user must manually select)
```

---

## 🔧 實施步驟概覽

| Step | 檔案 | 動作 | 預估時間 |
|:---:|:---|:---|:---:|
| 1 | `Interfaces/IChipFamilyViewModel.cs` | 新增 `InitializeAsync()` 方法 | 15 min |
| 2 | `ViewModels/Families/ChipFamilyViewModelBase.cs` | 建立抽象基類 (~380 lines) | 45 min |
| 3 | `ViewModels/Families/MxxxxViewModel.cs` | 重構繼承基類 (-287 lines) | 30 min |
| 4 | `ViewModels/Families/GxxxxViewModel.cs` | 重構繼承基類 (-371 lines) | 40 min |
| 5 | `ViewModels/Families/GenericChipFamilyViewModel.cs` | 重構繼承基類 (-139 lines) | 20 min |
| 6 | `ViewModels/MainViewModel.cs` | 更新 `RouteToChipFamilyAsync()` | 10 min |

**Total**: 160 min (2.7h) + 測試 (1h) = **3.5-4h**

