---
description: 完整的 Pull Request 工作流程：建立分支、提交變更、推送並自動開啟 PR
---

# Commit Push PR

這個命令自動化完整的 Pull Request 工作流程，從建立分支到開啟 PR，一氣呵成。

## 🚀 快速使用

```bash
/commit-push-pr
```

## 完整工作流程

這個命令執行以下步驟，**全部在單一回應中完成**：

### 1. **檢查當前狀態**
```bash
git status
git branch --show-current
```

### 2. **建立功能分支**（如果在 main 上）
```bash
# 如果當前在 main/master 分支
git checkout -b feature/your-feature-name
```

**分支命名規則**：
- `feature/add-gxxxx-support` - 新功能
- `fix/memory-leak-in-plot` - 錯誤修復
- `refactor/simplify-viewmodels` - 重構
- `docs/update-readme` - 文件更新
- `chore/update-dependencies` - 雜項

### 3. **分析並暫存變更**
```bash
git add .
git diff --cached  # 查看將要提交的內容
git log -10 --oneline  # 學習 commit 風格
```

### 4. **生成 Commit 訊息**
基於變更內容和 repo 風格自動生成：

```
feat: Add G8202L and G8202P chip support to GXXXX family

- Created GxxxxViewModel, G8202lViewModel, G8202pViewModel
- Implemented multi-chip view with register value preservation
- Registered services in DI container and updated routing
- Build verified with 0 errors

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

### 6. **推送到遠端**
```bash
git push -u origin feature/your-feature-name
```

### 7. **建立 Pull Request**
使用 GitHub CLI 自動開啟 PR：

```bash
gh pr create --title "Add G8202L and G8202P chip support" --body "$(cat <<'EOF'
## 📋 Summary

- Adds support for G8202L and G8202P chips in the GXXXX family
- Implements multi-chip view architecture
- Preserves register values when switching between chips

## 🔧 Technical Changes

### New Files
- `ViewModels/Families/GxxxxViewModel.cs` - Base ViewModel for GXXXX family
- `ViewModels/G8202lViewModel.cs` - G8202L specific implementation
- `ViewModels/G8202pViewModel.cs` - G8202P specific implementation
- `Views/Families/GxxxxView.xaml` - Multi-chip UI

### Modified Files
- `Services/Infrastructure/ServiceCollectionExtensions.cs` - DI registration
- `ViewModels/MainViewModel.cs` - Navigation logic
- `Models/SystemSettings.cs` - Persistence for chip selection

## 🧪 Test Plan

- [ ] Build succeeds with 0 errors
- [ ] Can switch between G8202L and G8202P chips
- [ ] Register values are preserved when switching
- [ ] Open Register button works in multi-chip mode
- [ ] All existing tests pass

## 📸 Screenshots

(如有 UI 變更，自動包含截圖)

🤖 Generated with [Claude Code](https://claude.com/claude-code)
EOF
)"
```

### 8. **返回 PR URL**
```
✅ Pull Request created: https://github.com/user/repo/pull/123
```

## PR 描述結構

自動生成的 PR 描述包含：

### Summary 部分
- 3-5 個要點總結主要變更
- 使用清晰、簡潔的語言
- 強調「為什麼」而非「什麼」

### Technical Changes 部分
```markdown
### New Files
列出所有新增的檔案及其用途

### Modified Files
列出修改的檔案及變更原因

### Deleted Files
(如有刪除) 列出刪除的檔案及原因
```

### Test Plan 部分
```markdown
- [ ] 功能測試項目 1
- [ ] 功能測試項目 2
- [ ] 回歸測試：確保現有功能正常
- [ ] 效能測試（如適用）
```

### 額外部分（視需要）
- **Breaking Changes**：如有破壞性變更
- **Migration Guide**：如需要遷移步驟
- **Screenshots**：UI 變更的截圖
- **Related Issues**：關聯的 Issues

## 允許的 Git 操作

這個命令可以執行以下 git 命令：

```bash
git checkout -b <branch-name>  # 建立並切換分支
git add .                      # 暫存所有變更
git status                     # 查看狀態
git push -u origin <branch>    # 推送到遠端
git commit -m "message"        # 提交變更
gh pr create                   # 建立 PR（使用 GitHub CLI）
```

## 前置需求

### 必須
- ✅ Git 已安裝並配置
- ✅ GitHub CLI (`gh`) 已安裝並認證
- ✅ Remote 名稱為 `origin`
- ✅ 有權限推送到 repo

### 驗證安裝
```bash
# 檢查 Git
git --version

# 檢查 GitHub CLI
gh --version

# 檢查認證狀態
gh auth status
```

### 安裝 GitHub CLI
```bash
# Windows (使用 winget)
winget install --id GitHub.cli

# 或使用 Chocolatey
choco install gh

# macOS
brew install gh

# Linux
# 參見 https://github.com/cli/cli/blob/trunk/docs/install_linux.md
```

### 認證 GitHub CLI
```bash
gh auth login
```

## 使用範例

### 範例 1：基本使用
```bash
/commit-push-pr
```
系統自動：
1. 建立分支 `feature/your-changes`
2. 暫存並提交變更
3. 推送到 GitHub
4. 開啟 PR

### 範例 2：指定分支名稱
```bash
/commit-push-pr

請使用分支名稱 feature/add-multi-chip-support
```

### 範例 3：指定 PR 標題
```bash
/commit-push-pr

PR 標題：Add multi-chip support for GXXXX family
```

## 智慧功能

### 1. 自動分支命名
基於變更內容自動建議分支名稱：

```
新增功能 → feature/add-feature-name
修復 bug → fix/fix-issue-description
重構 → refactor/refactor-component-name
文件 → docs/update-documentation
```

### 2. 學習 PR 風格
分析 repo 中現有的 PR：

```bash
gh pr list --state merged --limit 10
```

學習：
- PR 標題格式
- 描述詳細程度
- 是否使用 emoji
- 是否關聯 Issues

### 3. 自動關聯 Issues
如果 commit 訊息或檔案變更與某個 Issue 相關：

```markdown
Closes #123
Fixes #456
Related to #789
```

### 4. 標籤建議
基於變更類型建議 PR 標籤：

```
- feature: 新功能
- bugfix: 錯誤修復
- enhancement: 改進
- refactor: 重構
- documentation: 文件
- performance: 效能
```

## 錯誤處理

### Scenario 1: 已在功能分支上
```bash
# 偵測到當前不在 main 分支
ℹ️ Already on feature branch: feature/existing-branch

# 跳過建立分支步驟，直接提交和推送
```

### Scenario 2: 有未提交的變更在 main
```bash
# 偵測到在 main 上有變更
⚠️ Warning: You have uncommitted changes on main branch

# 選項：
1. 建立新分支並移動變更
2. 暫存變更 (git stash)
3. 取消操作
```

### Scenario 3: Push 失敗
```bash
# 推送到遠端失敗
❌ Push failed: rejected (non-fast-forward)

# 建議：
git pull --rebase origin main
git push -u origin feature/branch-name
```

### Scenario 4: PR 已存在
```bash
# 偵測到 PR 已存在
ℹ️ Pull request already exists for this branch:
https://github.com/user/repo/pull/123

# 選項：
1. 更新現有 PR（強制推送）
2. 建立新的分支和 PR
3. 取消操作
```

### Scenario 5: GitHub CLI 未認證
```bash
❌ Error: gh cli not authenticated

# 解決方案：
gh auth login
```

## Pre-commit Hook 整合

如果 repo 有 pre-commit hook：

### Hook 成功執行
```bash
✅ Pre-commit hooks passed
Continuing with commit...
```

### Hook 修改了檔案
```bash
⚠️ Pre-commit hooks modified files

# 自動處理：
git add .
git commit --amend --no-edit
git push --force-with-lease origin feature/branch-name
```

### Hook 失敗
```bash
❌ Pre-commit hooks failed:
[hook 輸出]

# 選項：
1. 修復問題後重試
2. 跳過 hooks (--no-verify)
3. 取消操作
```

## 最佳實踐

### 1. PR 大小
- ✅ 好：200-500 行變更
- ⚠️ 可接受：500-1000 行
- ❌ 避免：>1000 行（考慮拆分）

### 2. 單一職責
每個 PR 只做一件事：
- ✅ 好：「Add G8202L chip support」
- ❌ 不好：「Add chips, fix bugs, update docs, refactor code」

### 3. 完整的 Test Plan
確保 Test Plan 涵蓋：
- [ ] 功能測試
- [ ] 邊界情況
- [ ] 回歸測試
- [ ] 效能影響

### 4. 及時回應
PR 建立後：
- 在 24 小時內回應評論
- 及時修復 CI/CD 失敗
- 保持分支更新 (定期 rebase)

## 故障排除

### 無法建立分支
**問題**：`git checkout -b` 失敗

**可能原因**：
1. 分支名稱已存在
2. 有未提交的變更阻礙切換
3. 工作目錄不乾淨

**解決方案**：
```bash
# 檢查現有分支
git branch -a

# 清理未追蹤的檔案
git clean -fd

# 暫存當前變更
git stash
```

### Push 被拒絕
**問題**：`git push` 被遠端拒絕

**可能原因**：
1. 分支保護規則
2. 需要強制推送（危險）
3. 遠端有新的提交

**解決方案**：
```bash
# 拉取最新變更並 rebase
git pull --rebase origin main

# 如果確定需要強制推送（謹慎使用）
git push --force-with-lease origin feature/branch-name
```

### PR 建立失敗
**問題**：`gh pr create` 失敗

**可能原因**：
1. 權限不足
2. Repo 設定不允許
3. 網路問題

**解決方案**：
```bash
# 檢查權限
gh auth status

# 檢查 repo 存取
gh repo view

# 手動建立 PR
gh pr create --web
```

## 進階選項

### 建立 Draft PR
```bash
/commit-push-pr

請建立 Draft PR（草稿）
```

生成的命令會包含：
```bash
gh pr create --draft --title "..." --body "..."
```

### 指定 Reviewers
```bash
/commit-push-pr

請指定 reviewers: @user1 @user2
```

### 指定 Base Branch
```bash
/commit-push-pr

Base branch 使用 develop 而不是 main
```

## 安全性

### 敏感檔案檢查
與 `/commit` 命令相同，自動過濾敏感檔案：
- `.env` 檔案
- `*credentials*.json`
- `*.key`, `*.pem` 等

### 分支保護
確保不會直接推送到受保護分支：
```bash
# 檢查當前分支
if [[ $(git branch --show-current) == "main" ]]; then
  echo "❌ Cannot push directly to main"
  exit 1
fi
```

---

**版本**：2.0 (Claude Code Official)
**最後更新**：2026-01-19
**特色**：完整的自動化 PR 工作流程 + GitHub CLI 整合
