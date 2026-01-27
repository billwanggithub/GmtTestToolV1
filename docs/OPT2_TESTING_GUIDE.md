# OPT-2 測試指南

## 📋 測試狀態

**實施狀態**: Steps 1-6 已完成 ✅  
**編譯狀態**: 成功 (0 Warnings, 0 Errors) ✅  
**手動測試**: 待執行 ⏳  

---

## 🧪 測試場景清單

| ID | Scenario | Priority | 測試配置 | 預期行為 |
|:---:|:---|:---:|:---|:---|
| **T1** | MXXXX auto-select | 🔴 P0 | `chipFamily="MXXXX"`, `chipName="M8322CA"` | 啟動後自動選擇 M8322CA |
| **T2** | GXXXX single-chip auto-select | 🔴 P0 | `chipFamily="GXXXX"`, `chipName="G8202L"`, `multiChipView.enabled=false` | 啟動後自動選擇 G8202L |
| **T3** | GXXXX multi-chip mode | 🔴 P0 | `chipFamily="GXXXX"`, `multiChipView.enabled=true` | 顯示 Tabs,不執行自動選擇 |
| **T4** | **Generic Family auto-select** | 🔴 P0 | `chipFamily="TXXXX"`, `chipName="T1234"` | 啟動後自動選擇 T1234 (關鍵修復!) |
| **T5** | Cross-family switching | 🟡 P1 | UI 操作 | MXXXX ↔ GXXXX ↔ Generic 切換正常 |
| **T6** | UserMode restrictions | 🟡 P1 | 模式切換 | UserMode: Registry 不載入 |
| **T7** | Chip not found handling | 🟢 P2 | `chipName="NonExistent"` | 記錄警告,不選擇晶片 |
| **T8** | JSON load failure | 🟢 P2 | 刪除 `chips/*.json` | 使用嵌入式資源回退 |

---

## 📝 測試步驟詳解

### T1: MXXXX auto-select (P0)

**目的**: 驗證 MXXXX 家族的自動選擇功能

**前置作業**:
1. 編輯 `configuration/appsettings.json`:
   ```json
   {
     "chipFamily": "MXXXX",
     "chipName": "M8322CA"
   }
   ```

**測試步驟**:
1. 啟動應用程式: `dotnet run`
2. 觀察主視窗

**預期結果**:
- ✅ 主視窗自動顯示 M8322CA 晶片介面
- ✅ 日誌顯示: `[MXXXX] Priority 1: 從 appsettings.json 載入晶片 'M8322CA'`
- ✅ 日誌顯示: `[MXXXX] 成功切換至晶片: M8322CA`

**失敗指標**:
- ❌ 顯示空白或晶片選擇對話框
- ❌ 選擇錯誤的晶片

---

### T2: GXXXX single-chip auto-select (P0)

**目的**: 驗證 GXXXX 家族單晶片模式的自動選擇

**前置作業**:
1. 編輯 `configuration/appsettings.json`:
   ```json
   {
     "chipFamily": "GXXXX",
     "chipName": "G8202L",
     "multiChipView": {
       "enabled": false
     }
   }
   ```

**測試步驟**:
1. 啟動應用程式: `dotnet run`
2. 觀察主視窗

**預期結果**:
- ✅ 主視窗自動顯示 G8202L 晶片介面
- ✅ 日誌顯示: `[GXXXX] Priority 1: 從 appsettings.json 載入晶片 'G8202L'`
- ✅ 日誌顯示: `[GXXXX] 成功切換至晶片: G8202L`

---

### T3: GXXXX multi-chip mode (P0)

**目的**: 驗證 GXXXX 多晶片模式跳過自動選擇

**前置作業**:
1. 編輯 `configuration/appsettings.json`:
   ```json
   {
     "chipFamily": "GXXXX",
     "chipName": "",
     "multiChipView": {
       "enabled": true,
       "chipNames": ["G8202L", "G8202P"]
     }
   }
   ```

**測試步驟**:
1. 啟動應用程式: `dotnet run`
2. 觀察主視窗

**預期結果**:
- ✅ 主視窗顯示 Tabs (多晶片視圖)
- ✅ **不執行自動選擇** (SelectedChip = null)
- ✅ 日誌顯示: `[GXXXX] 多晶片模式啟用，跳過自動選擇邏輯`

**失敗指標**:
- ❌ 自動選擇了某個晶片
- ❌ 沒有顯示 Tabs

---

### T4: Generic Family auto-select (P0) ⭐ **關鍵測試**

**目的**: 驗證 Generic 家族的自動選擇 (修復前: 不工作 ❌ → 修復後: 工作 ✅)

**前置作業**:
1. **確認有測試用的 JSON 檔案**:
   - 如果專案中沒有 `chips/TXXXX.json`,建立一個簡單的測試檔案:
   
   `chips/TXXXX.json`:
   ```json
   {
     "devices": [
       {
         "name": "TXXXX Family",
         "type": "Generic",
         "chips": [
           {
             "name": "T1234",
             "registerDefinitionPath": "registers/generic/T1234.json"
           }
         ]
       }
     ]
   }
   ```

2. 編輯 `configuration/appsettings.json`:
   ```json
   {
     "chipFamily": "TXXXX",
     "chipName": "T1234"
   }
   ```

**測試步驟**:
1. 啟動應用程式: `dotnet run`
2. 觀察主視窗

**預期結果** (修復後):
- ✅ 主視窗自動顯示 T1234 晶片介面
- ✅ 日誌顯示: `[TXXXX] 開始初始化晶片家族...`
- ✅ 日誌顯示: `[TXXXX] Priority 1: 從 appsettings.json 載入晶片 'T1234'`
- ✅ 日誌顯示: `[TXXXX] 成功切換至晶片: T1234`

**失敗指標** (修復前的行為):
- ❌ 顯示空白視圖
- ❌ 顯示晶片選擇對話框
- ❌ 日誌沒有 `[TXXXX] 開始初始化...` 訊息

---

### T5: Cross-family switching (P1)

**目的**: 驗證家族間切換功能正常

**測試步驟**:
1. 啟動應用程式 (MXXXX 家族)
2. 修改 `appsettings.json` → `chipFamily="GXXXX"`
3. 重啟應用程式
4. 觀察是否正常切換到 GXXXX
5. 重複測試: GXXXX → TXXXX → MXXXX

**預期結果**:
- ✅ 每次切換都正常載入對應家族
- ✅ 不同家族的特定功能正常運作
- ✅ 暫存器視圖可正常開啟

---

### T6: UserMode restrictions (P1)

**目的**: 驗證 UserMode 下不從 Registry 載入晶片

**前置作業**:
1. 編輯 `configuration/appsettings.json`:
   ```json
   {
     "chipFamily": "MXXXX",
     "chipName": ""
   }
   ```
2. 切換到 UserMode

**測試步驟**:
1. 啟動應用程式
2. 觀察啟動行為

**預期結果**:
- ✅ 不自動選擇晶片 (即使 Registry 有記錄)
- ✅ 日誌顯示: `[MXXXX] Priority 3: 無預設晶片,等待使用者手動選擇`
- ✅ 需要使用者手動選擇晶片

---

### T7: Chip not found handling (P2)

**目的**: 驗證晶片未找到時的錯誤處理

**前置作業**:
1. 編輯 `configuration/appsettings.json`:
   ```json
   {
     "chipFamily": "MXXXX",
     "chipName": "NonExistent9999"
   }
   ```

**測試步驟**:
1. 啟動應用程式
2. 觀察日誌

**預期結果**:
- ✅ 日誌警告: `[MXXXX] 晶片 'NonExistent9999' 未在 AvailableChips 中找到`
- ✅ `SelectedChip` = null
- ✅ 應用程式不崩潰

---

### T8: JSON load failure (P2)

**目的**: 驗證 JSON 載入失敗時的回退機制

**前置作業**:
1. 暫時重新命名 `chips/MXXXX.json` → `chips/MXXXX.json.bak`

**測試步驟**:
1. 啟動應用程式 (chipFamily="MXXXX")
2. 觀察載入行為

**預期結果**:
- ✅ 載入嵌入式資源 (如果有)
- ✅ 日誌警告: `[MXXXX] 未找到任何晶片定義`
- ✅ 應用程式不崩潰

**清理**:
- 還原檔案: `chips/MXXXX.json.bak` → `chips/MXXXX.json`

---

## 🔍 測試日誌關鍵字

在測試時,搜尋以下日誌關鍵字以驗證行為:

| 關鍵字 | 意義 | 預期位置 |
|:---|:---|:---|
| `開始初始化晶片家族` | Template Method 開始執行 | InitializeAsync() |
| `成功載入 X 個晶片定義` | 晶片定義載入成功 | LoadChipDefinitionsAsync() |
| `Priority 1: 從 appsettings.json 載入晶片` | 使用配置檔案自動選擇 | AutoSelectChipAsync() |
| `Priority 2: 從 Registry 載入晶片` | 使用 Registry 記憶自動選擇 | AutoSelectChipAsync() |
| `Priority 3: 無預設晶片` | 等待手動選擇 | AutoSelectChipAsync() |
| `多晶片模式啟用，跳過自動選擇` | GXXXX 多晶片模式 | OnAfterChipsLoadedAsync() |
| `成功切換至晶片` | 晶片切換成功 | OnSelectedChipChangedCoreAsync() |
| `晶片 'X' 未在 AvailableChips 中找到` | 晶片未找到警告 | AutoSelectChipAsync() |

---

## ✅ 測試通過標準

**P0 測試必須全部通過** (T1-T4):
- ✅ MXXXX auto-select 正常
- ✅ GXXXX single-chip auto-select 正常
- ✅ GXXXX multi-chip mode 跳過自動選擇
- ✅ **Generic family auto-select 正常** (關鍵修復!)

**P1 測試至少通過 80%** (T5-T6):
- ✅ 家族切換正常
- ✅ UserMode 限制正常

**P2 測試可選** (T7-T8):
- 錯誤處理機制驗證

---

## 📊 測試報告範本

```markdown
## OPT-2 測試報告

**測試日期**: YYYY-MM-DD  
**測試人員**: [Your Name]  
**編譯版本**: [Commit Hash]

### 測試結果總覽

| ID | Scenario | Status | Notes |
|:---:|:---|:---:|:---|
| T1 | MXXXX auto-select | ✅ PASS | - |
| T2 | GXXXX single-chip auto-select | ✅ PASS | - |
| T3 | GXXXX multi-chip mode | ✅ PASS | - |
| T4 | Generic Family auto-select | ✅ PASS | 關鍵修復驗證成功! |
| T5 | Cross-family switching | ✅ PASS | - |
| T6 | UserMode restrictions | ✅ PASS | - |
| T7 | Chip not found handling | ✅ PASS | - |
| T8 | JSON load failure | ⚠️ SKIP | 可選測試 |

### 總結

**P0 測試通過率**: 4/4 (100%) ✅  
**整體測試通過率**: 7/8 (87.5%) ✅  

**結論**: OPT-2 實施成功,所有關鍵功能正常運作。
```

---

## 🚀 快速測試命令

```bash
# 1. 確認編譯成功
dotnet build --no-restore

# 2. 執行應用程式
dotnet run

# 3. 觀察控制台日誌輸出
# 4. 檢查主視窗晶片載入情況
```

---

## 🐛 已知問題與限制

無 (截至目前編譯通過,等待手動測試驗證)

---

**最後更新**: 2026-01-24  
**狀態**: 等待手動測試 ⏳
