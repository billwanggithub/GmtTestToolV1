# OPT-2 實施計劃 - Part 4: 測試計劃與風險管理

## 🧪 測試計劃

### 測試場景矩陣

| ID | Scenario | Expected Behavior | 測試配置 | Priority | Status |
|:---:|:---|:---|:---|:---:|:---:|
| **T1** | MXXXX auto-select | 啟動後自動選擇 M8322CA | `appsettings.json`: `chipFamily="MXXXX"`, `chipName="M8322CA"` | 🔴 P0 | Pending |
| **T2** | GXXXX single-chip auto-select | 啟動後自動選擇 G8202L | `appsettings.json`: `chipFamily="GXXXX"`, `chipName="G8202L"`, `multiChipView.enabled=false` | 🔴 P0 | Pending |
| **T3** | GXXXX multi-chip mode | 顯示 Tabs,不執行自動選擇 | `appsettings.json`: `chipFamily="GXXXX"`, `multiChipView.enabled=true` | 🔴 P0 | Pending |
| **T4** | **Generic Family auto-select** | 啟動後自動選擇 T1234 | `appsettings.json`: `chipFamily="TXXXX"`, `chipName="T1234"` | 🔴 P0 | **🆕 NEW** |
| **T5** | Cross-family switching | MXXXX ↔ GXXXX ↔ Generic 切換正常 | UI 操作 | 🟡 P1 | Pending |
| **T6** | UserMode restrictions | UserMode: Registry 不載入 | 模式切換 | 🟡 P1 | Pending |
| **T7** | Chip not found handling | 記錄警告,不選擇晶片 | `appsettings.json`: `chipName="NonExistent"` | 🟢 P2 | Pending |
| **T8** | JSON load failure | 使用嵌入式資源回退 | 刪除 `chips/*.json` | 🟢 P2 | Pending |

### 測試步驟

#### Phase 1: 基礎編譯測試 (Day 1, 0.5h)
```bash
# 1. 完成 Step 1-2
# 2. 編譯測試
dotnet clean
dotnet build

# 預期: 編譯成功,現有 ViewModels 顯示錯誤 (正常)
```

#### Phase 2: MxxxxViewModel 重構測試 (Day 1, 1h)
```bash
# 1. 完成 Step 3
# 2. 編譯測試
dotnet build

# 3. 執行應用程式
dotnet run

# 4. 測試 T1
# - 配置: appsettings.json → chipFamily="MXXXX", chipName="M8322CA"
# - 預期: 啟動後自動載入 M8322CA

# 5. 測試 T5 (MXXXX → GXXXX)
# - 操作: 修改 appsettings.json → chipFamily="GXXXX"
# - 重啟應用程式
# - 預期: 正常切換

# 6. 測試 T6 (UserMode)
# - 操作: 切換到 UserMode
# - 配置: appsettings.json → chipName="" (清空)
# - 預期: 不從 Registry 載入,需手動選擇

# 7. 檢查日誌
# - 搜尋關鍵字: "[MXXXX] 開始初始化", "Priority 1", "切換至晶片"
```

#### Phase 3: GxxxxViewModel 重構測試 (Day 2, 1h)
```bash
# 1. 完成 Step 4
# 2. 編譯測試
dotnet build

# 3. 測試 T2 (Single-chip mode)
# - 配置: appsettings.json → chipFamily="GXXXX", chipName="G8202L", multiChipView.enabled=false
# - 預期: 自動選擇 G8202L

# 4. 測試 T3 (Multi-chip mode) ⚠️ CRITICAL
# - 配置: appsettings.json → chipFamily="GXXXX", multiChipView.enabled=true
# - 預期: 顯示 Tabs,不執行自動選擇
# - 檢查日誌: 應看到 "Return early to skip auto-selection"

# 5. 測試 T5 (GXXXX → MXXXX)
# - 操作: 修改 appsettings.json → chipFamily="MXXXX"
# - 重啟應用程式
# - 預期: 正常切換
```

#### Phase 4: GenericChipFamilyViewModel 重構測試 (Day 3, 0.5h)
```bash
# 1. 完成 Step 5
# 2. 編譯測試
dotnet build

# 3. 測試 T4 (Generic Family auto-select) 🎯 KEY TEST
# - 前置作業: 確保有 chips/TXXXX.json (或建立測試用 JSON)
# - 配置: appsettings.json → chipFamily="TXXXX", chipName="T1234"
# - 預期: 啟動後自動選擇 T1234 ✅
# - 檢查日誌: "[TXXXX] Priority 1: appsettings.json → 'T1234'"

# 4. 測試 T7 (Chip not found)
# - 配置: appsettings.json → chipName="NonExistent9999"
# - 預期: 日誌警告 "晶片 'NonExistent9999' 未在 AvailableChips 中找到"
# - 預期: SelectedChip = null

# 5. 測試 T8 (JSON load failure)
# - 操作: 暫時刪除 chips/TXXXX.json
# - 預期: 載入嵌入式資源 (如果有)
# - 預期: 日誌警告 "未找到任何晶片定義"
```

#### Phase 5: MainViewModel 整合測試 (Day 3, 1h)
```bash
# 1. 完成 Step 6
# 2. 編譯測試
dotnet build

# 3. 完整回歸測試 (T1-T8)
# - 依序執行所有測試場景
# - 記錄結果

# 4. 執行單元測試 (如果有)
dotnet test

# 5. 效能測試
# - 測量啟動時間 (Before vs After)
# - 預期: < 105% (允許 5% 誤差)
```

#### Phase 6: 回歸測試 (Day 4, 0.5h)
```bash
# 1. 測試所有晶片家族切換 (MXXXX → GXXXX → Generic → MXXXX)
# 2. 測試模式切換 (UserMode ↔ Engineering ↔ BackDoor)
# 3. 測試暫存器視圖開啟
# 4. 測試快照儲存/載入
# 5. 測試 MXXXX 特定功能 (PGM, Speed Curve)
# 6. 測試 GXXXX 特定功能 (GPIO, Multi-chip Tabs)
```

### 測試用配置檔案範例

**T4 測試配置** (`configuration/appsettings.json`):
```json
{
  "chipFamily": "TXXXX",
  "chipName": "T1234",
  "multiChipView": {
    "enabled": false,
    "chipNames": []
  },
  "preventSleepMode": false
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
        {
          "name": "T1234",
          "address": "0x58",
          "registerFile": "registers/T1234.json"
        },
        {
          "name": "T5678",
          "address": "0x59",
          "registerFile": "registers/T5678.json"
        }
      ]
    }
  ]
}
```

---

## 📊 風險評估與緩解策略

### 風險矩陣

| Risk | Impact | Probability | Mitigation | Owner |
|:---|:---:|:---:|:---|:---:|
| 破壞現有 MXXXX 功能 | 🔴 High | 🟡 Medium | 增量重構,每步驟測試,保留 Git commit | Dev Team |
| GXXXX 多晶片模式回歸 | 🔴 High | 🟡 Medium | 專門測試 T3,檢查 early return 邏輯 | Dev Team |
| GenericChipFamilyViewModel 無法設定 FamilyName | 🟡 Medium | 🟢 Low | 提供 `SetFamilyName()` 方法 | Dev Team |
| 基類過於通用,無法滿足特殊需求 | 🟡 Medium | 🟢 Low | 提供 Virtual Hooks (已設計) | Dev Team |
| 編譯時間增加 | 🟢 Low | 🟢 Low | Source Generators 性能影響很小 | N/A |
| 啟動時間增加 | 🟡 Medium | 🟢 Low | 效能測試驗證,目標 < 105% | Dev Team |

### 回滾策略

**如果測試失敗**:

1. **Git Revert** (推薦):
```bash
# 每個 Step 單獨 commit,可快速回滾
git log --oneline | grep "opt2"
git revert <commit-hash>
```

2. **Backup Branch**:
```bash
# 在開始前建立備份分支
git checkout -b backup/pre-opt2
git checkout main
```

3. **Feature Flag** (過度設計,不建議):
```csharp
// configuration/appsettings.json
{
  "experimental": {
    "useChipFamilyViewModelBase": false
  }
}
```

---

## 📅 實施時程 (Conservative Approach)

### Day 1 (1.5h) - 基礎建設
- ✅ **09:00-09:15** (15min): Step 1 - 更新介面
- ✅ **09:15-10:00** (45min): Step 2 - 建立基類
- ✅ **10:00-10:15** (15min): 編譯測試
- ✅ **10:15-10:30** (15min): Code Review 自檢
- 📝 **Commit**: `feat(opt2): add ChipFamilyViewModelBase abstract class`

### Day 2 (1h) - MxxxxViewModel 重構
- ✅ **09:00-09:30** (30min): Step 3 - 重構 MxxxxViewModel
- ✅ **09:30-09:50** (20min): 測試 T1, T5, T6
- ✅ **09:50-10:00** (10min): 日誌檢查與驗證
- 📝 **Commit**: `refactor(opt2): MxxxxViewModel inherits ChipFamilyViewModelBase (-287 lines)`

### Day 3 (1.5h) - GxxxxViewModel & GenericChipFamilyViewModel
- ✅ **09:00-09:40** (40min): Step 4 - 重構 GxxxxViewModel
- ✅ **09:40-10:10** (30min): 測試 T2, T3, T5
- ✅ **10:10-10:30** (20min): Step 5 - 重構 GenericChipFamilyViewModel
- ✅ **10:30-10:50** (20min): 測試 T4, T7 (關鍵測試!)
- 📝 **Commit**: `refactor(opt2): GxxxxViewModel and GenericChipFamilyViewModel inherit base class`

### Day 4 (0.5h) - 整合與文檔
- ✅ **09:00-09:10** (10min): Step 6 - 更新 MainViewModel
- ✅ **09:10-09:30** (20min): 完整回歸測試 (T1-T8)
- ✅ **09:30-09:40** (10min): 文檔更新 (AGENTS.md, CLAUDE.md)
- ✅ **09:40-09:50** (10min): Pull Request 準備
- 📝 **Final Commit**: `feat(opt2): unified chip selection logic with Template Method Pattern`

**Total**: 3.5h (實際工作) + 0.5h (緩衝) = **4h**

---

## ✅ 成功指標 (KPIs)

| Metric | Before | Target | After | Status |
|:---|:---:|:---:|:---:|:---:|
| **程式碼行數** (3 ViewModels) | 1497 lines | < 800 lines | TBD | Pending |
| **重複代碼** | ~200 lines | 0 lines | TBD | Pending |
| **GenericChipFamily 自動選擇** | ❌ 不可用 | ✅ 可用 | TBD | Pending |
| **編譯時間** | X sec | < 110% | TBD | Pending |
| **測試通過率** (T1-T8) | N/A | 100% | TBD | Pending |
| **啟動時間** | Y ms | < 105% | TBD | Pending |

---

## 📝 Commit Messages

遵循 **Conventional Commits** 格式:

```bash
# Day 1
git commit -m "feat(opt2): add IChipFamilyViewModel.InitializeAsync interface method

- Add InitializeAsync() to IChipFamilyViewModel interface
- Required for unified initialization flow
- Part of OPT-2 chip selection unification

BREAKING CHANGE: All IChipFamilyViewModel implementations must implement InitializeAsync()"

git commit -m "feat(opt2): add ChipFamilyViewModelBase abstract class with Template Method Pattern

- Implement Template Method Pattern for chip initialization
- Unified selection priority: appsettings.json → Registry → null
- Provide virtual hooks: OnAfterChipsLoadedAsync(), OnSelectedChipChangedCoreAsync()
- Implement common logic: LoadChipDefinitionsAsync(), AutoSelectChipAsync()
- Add Registry management, event handlers, and proxy commands
- ~380 lines of shared logic extracted

Related to OPT-2 chip selection unification"

# Day 2
git commit -m "refactor(opt2): MxxxxViewModel inherits ChipFamilyViewModelBase (-287 lines)

- Change inheritance from ObservableObject to ChipFamilyViewModelBase
- Remove duplicate DI fields, properties, and methods
- Re
