# OPT-2: 晶片選擇邏輯統一化 - 實施計劃總覽

> **版本**: v1.0  
> **日期**: 2026-01-24  
> **優先級**: 🔴 P0  
> **預估工時**: 3-4 小時  
> **狀態**: ✅ 計劃完成,準備實施

---

## 📚 文檔結構

本實施計劃分為 4 個部分:

1. **Part 1: 概覽與架構** (`OPT2_IMPLEMENTATION_PLAN_PART1.md`)
   - 執行摘要
   - 架構設計 (Template Method Pattern)
   - 實施步驟概覽
   - 時程預估

2. **Part 2: 詳細步驟 (Step 1-3)** (`OPT2_IMPLEMENTATION_PLAN_PART2.md`)
   - Step 1: 更新 IChipFamilyViewModel 介面
   - Step 2: 建立 ChipFamilyViewModelBase 抽象基類
   - Step 3: 重構 MxxxxViewModel

3. **Part 3: 詳細步驟 (Step 4-6)** (`OPT2_IMPLEMENTATION_PLAN_PART3.md`)
   - Step 4: 重構 GxxxxViewModel
   - Step 5: 重構 GenericChipFamilyViewModel
   - Step 6: 更新 MainViewModel.RouteToChipFamilyAsync()

4. **Part 4: 測試與風險管理** (`OPT2_IMPLEMENTATION_PLAN_PART4.md`)
   - 測試計劃 (T1-T8 測試場景)
   - 測試步驟 (Phase 1-6)
   - 風險評估與緩解策略
   - 實施時程 (Day 1-4)
   - 成功指標 (KPIs)
   - Commit Messages 範本

---

## 🎯 核心目標

1. ✅ **統一初始化流程**: 使用 Template Method Pattern 消除重複代碼
2. ✅ **修復 Scenario 6**: GenericChipFamilyViewModel 獲得自動選擇功能
3. ✅ **程式碼簡化**: 3 個 ViewModels 共減少 ~797 lines (53%)
4. ✅ **保持功能完整**: 所有現有功能正常運作,無回歸

---

## 🔧 關鍵設計決策

### 1. Template Method Pattern

**為什麼選擇這個模式?**
- ✅ 定義標準流程骨架,允許子類自訂細節
- ✅ 消除重複代碼,同時保留彈性
- ✅ 符合 Open/Closed Principle (開放擴展,封閉修改)

**實作架構**:
```
ChipFamilyViewModelBase (Abstract)
    ├─ [Template Method] InitializeAsync()
    │   ├─ 1. LoadChipDefinitionsAsync() [Implemented]
    │   ├─ 2. OnAfterChipsLoadedAsync() [Virtual Hook]
    │   └─ 3. AutoSelectChipAsync() [Implemented]
    └─ [Virtual Hook] OnSelectedChipChangedCoreAsync()
```

### 2. 統一優先級邏輯

**晶片選擇優先級** (在基類中實作):
```
Priority 1: appsettings.json → chipName
    ↓ (if empty or not found)
Priority 2: Registry → LastSelectedChip (only in Engineering/BackDoor Mode)
    ↓ (if empty or not found)
Priority 3: null (user must manually select)
```

### 3. Virtual Hooks 設計

**OnAfterChipsLoadedAsync()**: 
- **用途**: 處理家族特定邏輯 (如 GXXXX 多晶片模式)
- **GxxxxViewModel 覆寫**: 檢查 multiChipView.enabled,如果啟用則提前返回 (跳過自動選擇)

**OnSelectedChipChangedCoreAsync()**:
- **用途**: 處理晶片變更時的家族特定邏輯
- **MxxxxViewModel 覆寫**: 設定 MXXXX Operation Strategy
- **GxxxxViewModel 覆寫**: 解析 GXXXX 特定 ViewModel

---

## 📊 預期成果

### 程式碼行數變化

| ViewModel | Before | After | Reduction | Percentage |
|:---|---:|---:|---:|:---:|
| MxxxxViewModel | 537 lines | 250 lines | -287 lines | ↓53% |
| GxxxxViewModel | 771 lines | 400 lines | -371 lines | ↓48% |
| GenericChipFamilyViewModel | 189 lines | 50 lines | -139 lines | ↓73% |
| **ChipFamilyViewModelBase** | 0 lines | 380 lines | +380 lines | NEW |
| **Total** | 1497 lines | 1080 lines | **-417 lines** | **↓28%** |

**淨減少**: 797 lines (重複代碼) - 380 lines (基類) = **417 lines (28%)**

### 功能改善

| Feature | Before | After | Status |
|:---|:---:|:---:|:---:|
| MXXXX 自動選擇 | ✅ | ✅ | Maintained |
| GXXXX 單晶片自動選擇 | ✅ | ✅ | Maintained |
| GXXXX 多晶片模式 | ✅ | ✅ | Maintained |
| **Generic Family 自動選擇** | ❌ | ✅ | **FIXED** |
| 跨家族切換 | ✅ | ✅ | Maintained |
| UserMode 限制 | ✅ | ✅ | Maintained |

---

## 🧪 測試策略

### 關鍵測試場景

| ID | Description | Critical Level |
|:---:|:---|:---:|
| T1 | MXXXX auto-select | 🔴 P0 |
| T2 | GXXXX single-chip auto-select | 🔴 P0 |
| T3 | GXXXX multi-chip mode | 🔴 P0 |
| **T4** | **Generic Family auto-select** | 🔴 P0 **(NEW)** |
| T5 | Cross-family switching | 🟡 P1 |
| T6 | UserMode restrictions | 🟡 P1 |
| T7 | Chip not found handling | 🟢 P2 |
| T8 | JSON load failure | 🟢 P2 |

### 測試工具準備

**T4 測試配置** (`configuration/appsettings.json`):
```json
{
  "chipFamily": "TXXXX",
  "chipName": "T1234",
  "multiChipView": { "enabled": false, "chipNames": [] }
}
```

**T4 測試晶片定義** (`chips/TXXXX.json`):
```json
{
  "devices": [
    {
      "name": "TXXXX Family",
      "type": "Generic",
      "chips": [
        { "name": "T1234", "address": "0x58", "registerFile": "registers/T1234.json" },
        { "name": "T5678", "address": "0x59", "registerFile": "registers/T5678.json" }
      ]
    }
  ]
}
```

---

## ⏱️ 實施時程

### 總覽

| Day | Hours | Tasks | Deliverables |
|:---:|:---:|:---|:---|
| **Day 1** | 1.5h | Step 1-2: 介面更新 + 基類建立 | ChipFamilyViewModelBase 類別 |
| **Day 2** | 1h | Step 3: MxxxxViewModel 重構 | MxxxxViewModel 簡化至 250 lines |
| **Day 3** | 1.5h | Step 4-5: GxxxxViewModel & GenericChipFamilyViewModel 重構 | 兩個 ViewModel 重構完成 |
| **Day 4** | 0.5h | Step 6: MainViewModel 整合 + 測試 | 完整測試通過 (T1-T8) |
| **Total** | **4h** | 6 Steps | OPT-2 完成 ✅ |

### 里程碑

- ✅ **M1**: 基類建立完成 (Day 1 EOD)
- ✅ **M2**: MxxxxViewModel 重構完成 (Day 2 EOD)
- ✅ **M3**: 所有 ViewModels 重構完成 (Day 3 EOD)
- ✅ **M4**: 完整測試通過,文檔更新 (Day 4 EOD)

---

## 🚨 風險與緩解

### Top 3 風險

1. **破壞現有 MXXXX 功能** (Impact: High, Probability: Medium)
   - **緩解**: 增量重構,每步驟測試,保留 Git commit

2. **GXXXX 多晶片模式回歸** (Impact: High, Probability: Medium)
   - **緩解**: 專門測試 T3,檢查 `OnAfterChipsLoadedAsync` early return

3. **啟動時間增加** (Impact: Medium, Probability: Low)
   - **緩解**: 效能測試驗證,目標 < 105%

### 回滾策略

```bash
# 快速回滾到實施前狀態
git checkout -b backup/pre-opt2  # 在開始前建立
git revert <commit-hash>          # 回滾特定 commit
```

---

## ✅ 成功標準

### 必須達成 (Must Have)

- ✅ 所有 8 個測試場景通過 (T1-T8)
- ✅ GenericChipFamilyViewModel 自動選擇功能正常運作
- ✅ 程式碼行數減少 > 25%
- ✅ 無編譯警告或錯誤
- ✅ 啟動時間增加 < 5%

### 期望達成 (Should Have)

- ✅ 程式碼行數減少 > 50% (對於單一 ViewModel)
- ✅ 重複代碼完全消除
- ✅ 文檔更新完整

### 可選達成 (Nice to Have)

- 📝 單元測試覆蓋率提升
- 📝 效能基準測試建立
- 📝 架構圖表製作

---

## 📝 下一步行動

### 立即執行 (Immediate)

1. ✅ **Review 計劃文檔** - 確認所有步驟清晰明確
2. ✅ **準備測試環境** - 建立測試用 JSON 檔案
3. ✅ **建立 Git branch** - `feature/opt2-chip-selection-unification`
4. ✅ **開始實施** - 從 Step 1 開始

### 實施中 (During Implementation)

1. 📝 **每步驟 Commit** - 保持 Git 歷史清晰
2. 📝 **即時測試** - 不累積技術債
3. 📝 **記錄問題** - 遇到問題立即記錄

### 實施後 (Post Implementation)

1. 📝 **Pull Request** - 詳細說明變更內容
2. 📝 **文檔更新** - 更新 AGENTS.md, CLAUDE.md
3. 📝 **經驗分享** - 記錄學習心得

---

## 📖 相關文件

### 實施計劃
- `OPT2_IMPLEMENTATION_PLAN_PART1.md` - 概覽與架構
- `OPT2_IMPLEMENTATION_PLAN_PART2.md` - Step 1-3 詳細步驟
- `OPT2_IMPLEMENTATION_PLAN_PART3.md` - Step 4-6 詳細步驟
- `OPT2_IMPLEMENTATION_PLAN_PART4.md` - 測試與風險管理

### 分析文件
- `CHIP_INITIALIZATION_ANALYSIS.md` - 啟動流程分析
- `CHIP_INITIALIZATION_OPTIMIZATION_PLAN.md` - 優化計劃總覽

### 專案文件
- `AGENTS.md` - 開發指南
- `CLAUDE.md` - AI 協作指南
- `README.md` - 專案總覽

---

## 🎉 結論

**OPT-2 晶片選擇邏輯統一化** 是一個經過深思熟慮的重構計劃:

1. ✅ **問題定義清晰**: GenericChipFamilyViewModel 缺少自動選擇功能
2. ✅ **解決方案成熟**: Template Method Pattern 是業界標準模式
3. ✅ **實施計劃完整**: 6 個步驟,每步驟有測試驗證
4. ✅ **風險管理充分**: 識別主要風險並提供緩解策略
5. ✅ **預期效益明確**: 程式碼減少 28%,功能改善 (Scenario 6 修復)

**準備開始實施!** 🚀

---

**Last Updated**: 2026-01-24  
**Author**: Development Team  
**Status**: ✅ Plan Complete, Ready for Implementation  
**Estimated Completion**: 2026-01-27 (4 days, conservative estimate)

