---
description: 使用平行多代理稽核工作流程對拉取請求或變更進行自動化程式碼審查
---

# Code Review

這個命令實施嚴格的程式碼審查流程，使用**4 個平行代理**獨立稽核變更，並透過信心分數過濾確保只提供高品質、可操作的回饋。

## 平行代理架構

當執行 `/code-review` 時，系統啟動 4 個專門代理同時運行：

### Agent #1 & #2: 標準與規範稽核
- 檢查是否遵守 `CLAUDE.md` 中定義的專案標準
- 驗證 MVVM 模式、DI 規範、XAML 佈局規則
- 確認 Source Generator 使用（`[ObservableProperty]`、`[RelayCommand]`）
- 驗證錯誤處理和日誌記錄規範

### Agent #3: 邏輯與錯誤掃描
- 深度掃描邏輯錯誤和潛在 bug
- 識別邊界情況和異常處理缺失
- 檢查空值處理和資源洩漏風險
- 驗證執行緒安全和非同步模式

### Agent #4: 上下文與歷史分析
- 分析 git blame/history 了解變更脈絡
- 評估對其他模組的潛在影響
- 檢查是否破壞現有 API 契約
- 識別重複程式碼或架構不一致

## 信心分數過濾

每個識別的問題都會被評分（0-100）：

| 分數範圍 | 處理方式 | 說明 |
|---------|---------|------|
| **80-100** | ✅ 回報 | 高信心發現，需要修正 |
| **60-79** | ⚠️ 建議 | 中等信心，建議檢視 |
| **0-59** | ❌ 過濾 | 低信心，可能為誤報 |

**預設閾值**：80（可在命令檔案中調整）

## 自動化篩選機制

以下情況自動跳過審查：
- ✅ 已關閉的 PR
- ✅ 草稿 PR（Draft）
- ✅ 已有審查註解的 PR
- ✅ 微小變更（<10 行）

## 審查輸出格式

```markdown
## 🔍 Code Review Results

### ⚠️ High Priority Issues (Score: 85+)

**Issue #1: Potential Memory Leak**
- **File**: `ViewModels/MainViewModel.cs:45-52`
- **Confidence**: 92/100
- **Agent**: #3 (Logic & Bugs)
- **Description**: EventHandler subscription without unsubscribe
- **Suggestion**: Implement IDisposable and unsubscribe in Dispose()

### 💡 Recommendations (Score: 80-84)

**Issue #2: MVVM Pattern Violation**
- **File**: `Views/MainWindow.xaml.cs:30`
- **Confidence**: 82/100
- **Agent**: #1 (Standards)
- **Description**: Business logic in code-behind
- **Suggestion**: Move logic to ViewModel using [RelayCommand]
```

## 使用方式

### 審查當前變更
```
/code-review
```

### 審查特定 PR
```
/code-review PR #123
```

### 審查特定檔案
```
/code-review ViewModels/MainViewModel.cs
```

## 指導原則

### 1. 客觀性
- 專注於程式碼品質和專案目標
- 避免主觀偏好的評論
- 基於專案標準（CLAUDE.md）進行評估

### 2. 可操作性
- 每個問題都提供具體的修正建議
- 包含程式碼範例說明正確做法
- 標註修改的檔案和行號

### 3. 優先排序
- **Critical (90+)**: 必須修正的錯誤或安全問題
- **High (80-89)**: 應該修正的品質問題
- **Medium (70-79)**: 建議改進的項目
- **Low (<70)**: 可選的優化建議（通常過濾）

### 4. 解釋「為什麼」
不要只指出錯誤，要解釋：
- 為什麼這是問題？
- 會導致什麼後果？
- 如何修復？
- 正確的做法是什麼？

## 專案特定檢查項目

### WPF MVVM 檢查
- [ ] ViewModel 繼承自 `ObservableObject` 或 `ObservableValidator`
- [ ] 使用 `[ObservableProperty]` 而非手動 INotifyPropertyChanged
- [ ] 使用 `[RelayCommand]` 而非手動 ICommand 實作
- [ ] 所有依賴透過建構子注入
- [ ] ViewModel 不引用 UI 元素（System.Windows.Controls）

### XAML 佈局檢查
- [ ] TextBox 使用 `UpdateSourceTrigger=LostFocus`
- [ ] Grid 嵌套不超過 3 層
- [ ] 優先使用 DockPanel 進行主要區塊劃分
- [ ] 重量級控制項使用預先創建 + Visibility 切換

### 錯誤處理檢查
- [ ] 所有 async Command 包含 try-catch
- [ ] 使用者錯誤顯示提示但不記錄
- [ ] 系統錯誤記錄並顯示通用訊息
- [ ] 使用 ILogger 而非 Console.WriteLine

### 效能檢查
- [ ] 所有 I/O 操作使用 async/await
- [ ] ScottPlot Refresh 使用 Dispatcher.BeginInvoke
- [ ] 避免在屬性 getter 中執行耗時操作
- [ ] 適當使用 SemaphoreSlim 保護共享資源

## 設定信心閾值

在 `.claude/commands/code-review.md` 中調整：

```yaml
confidence_threshold: 80  # 預設值
report_medium_confidence: false  # 是否回報 60-79 分的問題
```

## 最佳實踐

1. **定期審查**：在所有非微小 PR 上執行審查
2. **維護 CLAUDE.md**：保持專案標準文件更新
3. **信任分數**：通常信心分數 85+ 的問題都是真實問題
4. **持續改進**：根據誤報情況調整閾值

---

**版本**：2.0 (Claude Code Official)
**最後更新**：2026-01-19
