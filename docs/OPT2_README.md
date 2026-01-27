# OPT-2: 晶片選擇邏輯統一化 - 文檔導覽

> **總覽**: 使用 Template Method Pattern 統一晶片選擇邏輯,消除重複代碼,修復 GenericChipFamilyViewModel 自動選擇功能

---

## 📚 文檔結構

### 1. 📖 快速開始 - 從這裡開始!

**[OPT2_IMPLEMENTATION_PLAN_SUMMARY.md](OPT2_IMPLEMENTATION_PLAN_SUMMARY.md)** (292 lines, ~10 min 閱讀)

- **目標讀者**: 所有人
- **內容摘要**:
  - 執行摘要與核心目標
  - 關鍵設計決策 (Template Method Pattern)
  - 預期成果 (程式碼減少 28%, 功能改善)
  - 測試策略概覽
  - 實施時程總覽 (4 天)
  - 風險與成功標準
- **何時閱讀**: 開始前必讀,快速了解整體計劃

---

### 2. 🎯 實施計劃 - 詳細步驟指南

#### Part 1: 概覽與架構
**[OPT2_IMPLEMENTATION_PLAN_PART1.md](OPT2_IMPLEMENTATION_PLAN_PART1.md)** (68 lines, ~3 min 閱讀)

- 執行摘要與問題陳述
- Template Method Pattern 架構圖
- 晶片選擇優先級設計
- 實施步驟概覽 (6 steps)
- 時程預估表

#### Part 2: Step 1-3 實施細節
**[OPT2_IMPLEMENTATION_PLAN_PART2.md](OPT2_IMPLEMENTATION_PLAN_PART2.md)** (221 lines, ~15 min 閱讀)

- **Step 1**: 更新 `IChipFamilyViewModel` 介面
- **Step 2**: 建立 `ChipFamilyViewModelBase` 抽象基類
  - Template Method 實作
  - Virtual Hooks 設計
  - 統一優先級邏輯
  - 完整程式碼範例 (~380 lines)
- **Step 3**: 重構 `MxxxxViewModel`
  - 繼承改為 ChipFamilyViewModelBase
  - 移除重複代碼 (-287 lines)
  - Override `OnSelectedChipChangedCoreAsync()`

#### Part 3: Step 4-6 實施細節
**[OPT2_IMPLEMENTATION_PLAN_PART3.md](OPT2_IMPLEMENTATION_PLAN_PART3.md)** (220 lines, ~15 min 閱讀)

- **Step 4**: 重構 `GxxxxViewModel`
  - 處理多晶片模式特殊邏輯
  - Override `OnAfterChipsLoadedAsync()` 提前返回
  - 自定義 `RegisterView` 屬性
  - 移除重複代碼 (-371 lines)
- **Step 5**: 重構 `GenericChipFamilyViewModel`
  - 最大程度簡化 (189 → 50 lines, ↓73%)
  - **獲得自動選擇功能** ✅ (修復 Scenario 6)
- **Step 6**: 更新 `MainViewModel.RouteToChipFamilyAsync()`
  - 統一呼叫 `InitializeAsync()`

#### Part 4: 測試與風險管理
**[OPT2_IMPLEMENTATION_PLAN_PART4.md](OPT2_IMPLEMENTATION_PLAN_PART4.md)** (289 lines, ~20 min 閱讀)

- **測試計劃**:
  - 8 個測試場景矩陣 (T1-T8)
  - 6 個測試階段 (Phase 1-6)
  - 測試用配置檔案範例
  - 日誌檢查關鍵字
- **風險管理**:
  - 風險矩陣與緩解策略
  - 回滾策略 (Git revert, Backup branch)
- **實施時程**:
  - Day 1-4 詳細排程 (每小時級別)
  - 成功指標 (KPIs)
  - Commit Messages 範本

---

## 🗺️ 閱讀路徑建議

### 路徑 A: 快速理解 (30 min)
1. 閱讀 **SUMMARY** (10 min) - 了解整體計劃
2. 瀏覽 **Part 1** (3 min) - 理解架構設計
3. 快速瀏覽 **Part 2-3** 的關鍵程式碼 (10 min)
4. 查看 **Part 4** 的測試場景矩陣 (5 min)

**適合**: 專案管理者、Code Reviewer、時間有限的開發者

---

### 路徑 B: 完整學習 (60 min)
1. 閱讀 **SUMMARY** (10 min)
2. 閱讀 **Part 1** (5 min)
3. 詳細閱讀 **Part 2** (15 min) - 理解基類設計
4. 詳細閱讀 **Part 3** (15 min) - 理解重構步驟
5. 詳細閱讀 **Part 4** (20 min) - 理解測試與風險

**適合**: 實施者、深度學習者

---

### 路徑 C: 實施者專用 (邊做邊讀)
1. 快速閱讀 **SUMMARY** (5 min)
2. **Day 1**: 閱讀 **Part 2** Step 1-2 → 實施 → 測試
3. **Day 2**: 閱讀 **Part 2** Step 3 → 實施 → 測試
4. **Day 3**: 閱讀 **Part 3** Step 4-5 → 實施 → 測試
5. **Day 4**: 閱讀 **Part 3** Step 6 + **Part 4** 測試計劃 → 實施 → 完整測試

**適合**: 執行重構的開發者

---

## 📊 文檔統計

| 文檔 | 行數 | 預估閱讀時間 | 主要內容 |
|:---|---:|---:|:---|
| **SUMMARY** | 292 lines | 10 min | 總覽、成果、風險、時程 |
| **Part 1** | 68 lines | 3 min | 架構設計、步驟概覽 |
| **Part 2** | 221 lines | 15 min | Step 1-3 詳細實施 |
| **Part 3** | 220 lines | 15 min | Step 4-6 詳細實施 |
| **Part 4** | 289 lines | 20 min | 測試、風險、時程 |
| **Total** | **1090 lines** | **63 min** | 完整實施計劃 |

---

## 🎯 關鍵文件快速索引

### 架構設計
- **Template Method Pattern 架構圖**: Part 1, SUMMARY
- **晶片選擇優先級邏輯**: Part 1, Part 2 (Step 2)
- **Virtual Hooks 設計**: Part 2 (Step 2), SUMMARY

### 實施步驟
- **Step 1** (介面更新): Part 2
- **Step 2** (基類建立): Part 2 - **最重要!**
- **Step 3** (MxxxxViewModel): Part 2
- **Step 4** (GxxxxViewModel): Part 3
- **Step 5** (GenericChipFamilyViewModel): Part 3 - **關鍵修復!**
- **Step 6** (MainViewModel): Part 3

### 測試相關
- **測試場景矩陣 (T1-T8)**: Part 4
- **測試步驟 (Phase 1-6)**: Part 4
- **測試配置檔案範例**: Part 4
- **關鍵測試 T4** (Generic Family auto-select): Part 4

### 風險管理
- **風險矩陣**: Part 4, SUMMARY
- **緩解策略**: Part 4
- **回滾策略**: Part 4, SUMMARY

### 時程與成果
- **4 天實施時程**: Part 4, SUMMARY
- **成功指標 (KPIs)**: Part 4, SUMMARY
- **預期成果**: SUMMARY
- **Commit Messages 範本**: Part 4

---

## ✅ 準備檢查清單

### 開始實施前

- [ ] 閱讀 **SUMMARY** 文檔
- [ ] 理解 **Template Method Pattern** 設計
- [ ] 準備測試環境 (測試用 JSON 檔案)
- [ ] 建立 Git branch: `feature/opt2-chip-selection-unification`
- [ ] 建立備份 branch: `backup/pre-opt2`
- [ ] 確認開發環境正常 (`dotnet build` 成功)

### 實施期間 (每步驟)

- [ ] 閱讀對應的 Part 文檔
- [ ] 實施代碼變更
- [ ] 執行 `dotnet build` 確認編譯成功
- [ ] 執行對應的測試場景
- [ ] 檢查日誌輸出
- [ ] Git commit (使用 Conventional Commits 格式)

### 實施完成後

- [ ] 執行完整回歸測試 (T1-T8)
- [ ] 檢查成功指標 (KPIs)
- [ ] 更新專案文檔 (AGENTS.md, CLAUDE.md)
- [ ] 建立 Pull Request
- [ ] Code Review
- [ ] 合併到主分支

---

## 🔗 相關文件

### 分析文件
- `CHIP_INITIALIZATION_ANALYSIS.md` - 啟動流程深度分析
- `CHIP_INITIALIZATION_OPTIMIZATION_PLAN.md` - 8 項優化計劃總覽

### 專案文件
- `../AGENTS.md` - 開發指南與技術規範
- `../CLAUDE.md` - AI 協作指南
- `../README.md` - 專案總覽

---

## 💡 提示與技巧

### 實施技巧
1. **增量提交**: 每個 Step 單獨 commit,方便回滾
2. **即時測試**: 不累積技術債,每步驟完成後立即測試
3. **保持專注**: 一次只處理一個 ViewModel,避免混亂

### 除錯技巧
1. **檢查日誌**: 搜尋 `[FamilyName]` 關鍵字
2. **對比基類與子類**: 確認 Override 方法被正確呼叫
3. **使用斷點**: 在 `InitializeAsync()`, `OnAfterChipsLoadedAsync()`, `AutoSelectChipAsync()` 設置斷點

### 測試技巧
1. **準備測試配置**: 提前建立不同的 `appsettings.json` 版本
2. **清理 Registry**: 測試前清空 Registry 中的 `LastSelectedChip`
3. **日誌比對**: 測試前後日誌輸出應一致

---

## 🎉 預期成果

完成 OPT-2 後,你將獲得:

1. ✅ **更簡潔的程式碼**: 3 個 ViewModels 共減少 ~797 lines
2. ✅ **更一致的行為**: 所有家族使用相同的選擇邏輯
3. ✅ **更好的可維護性**: 統一的基類,易於擴展
4. ✅ **修復的功能**: GenericChipFamilyViewModel 自動選擇可用
5. ✅ **深度理解**: 掌握 Template Method Pattern 實戰應用

**準備開始你的重構之旅!** 🚀

---

**Last Updated**: 2026-01-24  
**Author**: Development Team  
**Status**: Documentation Complete ✅

