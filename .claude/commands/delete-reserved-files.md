# 刪除 Windows 保留名稱檔案

## 目的
自動掃描並刪除目前資料夾中的 Windows 保留名稱檔案（nul, con, aux, prn, com1-9, lpt1-9 等）。這些檔案通常是因為命令列重定向錯誤而意外創建。

## 執行步驟

請依照以下步驟執行：

### 1. 掃描保留名稱檔案

執行以下命令掃描當前目錄：

```bash
ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$"
```

如果有輸出，表示找到保留名稱檔案。

### 2. 顯示檔案詳細資訊

對於找到的每個檔案，顯示其詳細資訊：

```bash
ls -lh nul con prn aux com[1-9] lpt[1-9] 2>/dev/null
```

### 3. 刪除檔案

使用 `rm -f` 命令刪除所有找到的保留名稱檔案。例如：

```bash
rm -f nul
rm -f con
# ... 依此類推
```

或者一次刪除所有找到的檔案：

```bash
ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$" | xargs rm -f
```

### 4. 驗證刪除結果

刪除後再次掃描，確認所有保留名稱檔案已被移除：

```bash
ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$" && echo "⚠️ 仍存在保留名稱檔案" || echo "✅ 已成功刪除所有保留名稱檔案"
```

## 執行結果範例

### 成功案例：

**步驟 1：掃描**
```bash
$ ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$"
nul
```

**步驟 2：查看詳細資訊**
```bash
$ ls -lh nul
-rw-r--r-- 1 user 197610 0 一月 23 19:38 nul
```

**步驟 3：刪除**
```bash
$ rm -f nul
```

**步驟 4：驗證**
```bash
$ ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$" && echo "⚠️ 仍存在保留名稱檔案" || echo "✅ 已成功刪除所有保留名稱檔案"
✅ 已成功刪除所有保留名稱檔案
```

### 無檔案案例：

```bash
$ ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$"
$ # 無輸出表示沒有找到保留名稱檔案
```

## 注意事項

1. **僅掃描當前目錄**：命令僅處理當前工作目錄，不會遞迴搜尋子目錄
2. **使用 Git Bash 環境**：這些命令在 Git Bash 或 Unix-like 環境中最有效
3. **安全性**：僅刪除完全符合保留名稱的檔案（不含副檔名），不影響正常檔案
4. **大小寫敏感**：搜尋會忽略大小寫（使用小寫模式），但在 Windows 上檔案系統不區分大小寫

## 常見問題

**Q: 這些檔案是如何產生的？**
A: 通常是因為在 Git Bash 環境中錯誤使用 `>nul` 重定向。正確的 Windows 命令應該使用 `>NUL` 或 `2>nul`，但在 Git Bash 中可能會創建名為 "nul" 的實體檔案。

**Q: 為什麼用 `rm -f` 可以刪除，但 Windows 原生命令不行？**
A: 在 Git Bash 環境中，`rm` 命令使用 Unix 檔案系統語義，可以直接處理這些檔案。Windows 原生命令（如 `del`）會將這些名稱視為設備，需要特殊的 UNC 路徑格式。

**Q: 會刪除子目錄中的檔案嗎？**
A: 不會，這些命令僅處理當前目錄中的檔案，確保安全且快速執行。

**Q: 如果刪除失敗怎麼辦？**
A: 可以嘗試使用 PowerShell 的 .NET 方法：
```powershell
[System.IO.File]::Delete("\\?\$(Join-Path (Get-Location).Path 'nul')")
```
