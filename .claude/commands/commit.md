---
description: 自動化建立高品質、具上下文感知的 git commits，學習 repo 的 commit 風格
---

# Commit

這個命令協助根據工作區中的當前變更生成專業且具描述性的 git commit 訊息，並自動學習儲存庫的 commit 風格。

## 🚀 快速使用

```bash
/commit
```

## 工作流程

當執行此命令時，系統會自動：

### 1. **分析變更** (並行執行)
```bash
git status
git diff HEAD           # 查看所有變更（staged + unstaged）
git log -10 --oneline   # 學習 repo 的 commit 風格
```

### 2. **智慧分析**
- **風格學習**：分析最近 10 個 commits，識別：
  - Commit 訊息格式（Conventional Commits、自由格式等）
  - 常用動詞（Add、Update、Fix、Refactor）
  - 訊息長度和詳細程度
  - 是否使用 emoji 或標籤

- **變更分類**：
  - 新功能 (feat)
  - 錯誤修復 (fix)
  - 重構 (refactor)
  - 文件 (docs)
  - 樣式調整 (style)
  - 測試 (test)
  - 其他 (chore)

### 3. **自動暫存**
```bash
git add .
```

**安全檢查**：
- ❌ 不會暫存敏感檔案（.env、credentials.json、*.key）
- ⚠️ 如果偵測到敏感檔案，會警告並跳過

### 4. **生成 Commit 訊息**

根據專案風格自動生成，例如：

#### 範例 1：Conventional Commits 風格
```
feat: Add G8202L and G8202P chip support to GXXXX family

- Created GxxxxViewModel, G8202lViewModel, G8202pViewModel and GxxxxView
- Registered services in DI container and updated routing
- Build verified with 0 errors

🤖 Generated with [Claude Code](https://claude.com/claude-code)

Co-Authored-By: Claude <noreply@anthropic.com>
```

#### 範例 2：簡潔風格
```
Add multi-chip view for GXXXX family

Implement register value preservation across chip switching.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

Co-Authored-By: Claude <noreply@anthropic.com>
```

#### 範例 3：繁體中文風格
```
新增 GXXXX 系列多晶片視圖支援

- 實作晶片間暫存器值保留機制
- 優化 Open Register 行為
- 修復 Multi-Chip Register View 載入問題

🤖 Generated with [Claude Code](https://claude.com/claude-code)

Co-Authored-By: Claude <noreply@anthropic.com>
```

### 5. **執行 Commit**
```bash
git commit -m "$(cat <<'EOF'
[生成的訊息]
EOF
)"
```

### 6. **驗證**
```bash
git status  # 確認 commit 成功
```

## 訊息格式規則

### 基本規則
- ✅ 使用命令式、現在時態：「Add」而不是「Added」或「Adding」
- ✅ 首字母大寫
- ✅ 主題行不以句號結尾
- ✅ 主題與內文之間用空行分隔
- ✅ 內文使用項目符號說明變更細節

### 語言選擇
系統會自動偵測專案的慣用語言：
- 如果最近的 commits 主要使用繁體中文 → 使用繁體中文
- 如果主要使用英文 → 使用英文
- 專有名詞（class名、變數名）保持原文

### Conventional Commits 支援
如果 repo 使用 Conventional Commits，自動遵循格式：
```
<type>(<scope>): <description>

[optional body]

[optional footer]
```

支援的 types：
- `feat`: 新功能
- `fix`: 錯誤修復
- `docs`: 文件變更
- `style`: 格式調整（不影響程式碼運行）
- `refactor`: 重構
- `perf`: 效能改善
- `test`: 測試相關
- `build`: 建置系統或外部依賴
- `ci`: CI 配置變更
- `chore`: 其他雜項

## 敏感檔案保護

### 自動過濾的檔案模式
```
.env
.env.*
*credentials*.json
*secret*.json
*.key
*.pem
*.p12
*.pfx
*password*
*token*
config/production.json
```

### 處理方式
1. 偵測到敏感檔案時，顯示警告：
```
⚠️ 警告：偵測到潛在敏感檔案
以下檔案將不會被暫存：
  - .env.production
  - credentials.json

是否繼續提交其他檔案？ [Y/n]
```

2. 使用者確認後，僅暫存安全的檔案

## 智慧變更摘要

系統會分析變更並生成有意義的摘要：

### 辨識模式
- **新增檔案**：「Add」或「Create」
- **修改檔案**：「Update」或「Modify」
- **刪除檔案**：「Remove」或「Delete」
- **重新命名**：「Rename」
- **移動檔案**：「Move」

### 聚合相關變更
不會逐個列出檔案，而是摘要描述：

❌ 不好：
```
Update MainViewModel.cs
Update SettingsViewModel.cs
Update ConfigViewModel.cs
```

✅ 好：
```
Refactor ViewModels to use Source Generators

- Migrate to [ObservableProperty] and [RelayCommand]
- Remove manual INotifyPropertyChanged implementations
- Simplify 150+ lines of boilerplate code
```

## Pre-commit Hook 整合

如果 repo 有 pre-commit hook：

### Hook 成功但修改了檔案
```bash
# 1. 首次 commit
git commit -m "message"

# 2. Hook 執行並修改檔案（例如：格式化程式碼）

# 3. 系統偵測到變更
⚠️ Pre-commit hook modified files

# 4. 驗證是否安全 amend
git log -1 --format='%an %ae'        # 檢查作者
git status | grep "ahead"            # 檢查是否已推送

# 5. 如果安全，自動 amend
git add .
git commit --amend --no-edit

# 6. 驗證
git status
```

### Hook 失敗
```bash
# 1. 顯示錯誤訊息
❌ Pre-commit hook failed:
[hook 輸出]

# 2. 不執行 commit
# 3. 詢問是否修復後重試
```

## 使用範例

### 基本使用
```bash
/commit
```

### 指定訊息類型
```bash
/commit feat: 新增多晶片支援
```

### 包含詳細說明
```bash
/commit

請生成 commit 訊息，重點說明效能改善的部分
```

## 最佳實踐

### 1. 單一職責 Commit
每個 commit 只做一件事：
- ✅ 好：「Add user authentication」
- ❌ 不好：「Add auth, fix bugs, update docs」

### 2. 有意義的訊息
說明「為什麼」而不只是「什麼」：
- ✅ 好：「Fix memory leak in plot refresh to prevent app crash after 1000+ updates」
- ❌ 不好：「Fix bug」

### 3. 適當的詳細程度
- 小變更：簡短主題行即可
- 大變更：加上項目符號說明細節

### 4. 定期 Commit
不要累積太多變更：
- ✅ 好：50-200 行變更/commit
- ❌ 不好：2000+ 行變更/commit

## Claude Code 署名

所有 commits 自動包含：

```
🤖 Generated with [Claude Code](https://claude.com/claude-code)

Co-Authored-By: Claude <noreply@anthropic.com>
```

這表明：
- 這是 AI 輔助生成的 commit
- 保持透明度和可追溯性
- 符合開源貢獻規範

## 故障排除

### Commit 失敗

**問題**：`git commit` 返回錯誤

**解決方案**：
1. 檢查是否有 pre-commit hook 失敗
2. 檢查 commit 訊息是否符合 repo 要求
3. 檢查是否有未解決的合併衝突

### 訊息風格不匹配

**問題**：生成的訊息與 repo 風格不符

**解決方案**：
1. 確保 repo 有足夠的歷史 commits（>10 個）
2. 手動指定風格：`/commit --style conventional`
3. 更新 `.claude/settings.json` 設定偏好風格

### 偵測到誤報的敏感檔案

**問題**：正常檔案被標記為敏感

**解決方案**：
在 `.claude/settings.json` 中排除：
```json
{
  "commit": {
    "sensitive_file_exceptions": [
      "test_credentials.json",
      "demo.env"
    ]
  }
}
```

---

**版本**：2.0 (Claude Code Official)
**最後更新**：2026-01-19
**特色**：自動學習 repo 風格 + 敏感檔案保護
