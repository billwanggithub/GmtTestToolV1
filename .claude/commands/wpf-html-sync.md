---
description: 稽核特定晶片實作的常見 WPF <=> HTML 同步錯誤
---

# Debug Synchronization

當你遇到特定晶片的同步問題（循環、延遲、資料遺失）時使用此命令。

## 稽核檢查清單

### 1. JavaScript：無限循環檢查
**檔案**：`wwwroot/<chip>_interface.js`
- [ ] `isSyncing` 變數是否存在？（應該初始為 `false`）
- [ ] `updateFieldValue` 在 DOM 更新前是否設定 `isSyncing = true`？
- [ ] `updateFieldValue` 是否使用 `finally { isSyncing = false }`？
- [ ] `onUserInputChange` 是否檢查 `if (isSyncing) return`？

### 2. JavaScript：映射檢查
**檔案**：`wwwroot/<chip>_interface.js`
- [ ] `updateFieldValue` 的實作不應使用 `.find()`
- [ ] 必須過濾所有鍵：`Object.keys(fieldMappings).filter(...)`
- [ ] 必須循環所有找到的 ID：`htmlIds.forEach(...)`

### 3. WPF：內容比較檢查
**檔案**：`ViewModels/<Chip>ViewModel.cs`
- [ ] 檢查 `BroadcastFullStateToWeb`
- [ ] 是否使用 `AreDictionariesEqual`？（手動深度檢查也可以）
- [ ] 是否錯誤使用參考比較（`oldState == newState`）？-> **建置錯誤：導致過多流量**

### 4. WPF：節流檢查
**檔案**：`ViewModels/<Chip>ViewModel.cs`
- [ ] 標準欄位應使用 `ThrottleBroadcastFullStateToWeb`（防抖）
- [ ] **關鍵模式切換**（例如：Config Mode）必須使用 `BroadcastFullStateToWeb`（立即）

## 驗證命令
如果你懷疑有問題，要求代理：
> 「在 M8322CA 上執行 debug-sync」

代理將讀取相關的 `.js` 和 `.cs` 檔案並驗證第 1-4 點。
