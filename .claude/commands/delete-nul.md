# 刪除目前的保留名稱檔案

## Task
檢查「目前資料夾」中是否存在 Windows 保留名稱檔案（如 nul, con, aux, lpt1 等），並自動刪除。

## Workflow

### 1. 掃描當前目錄

執行以下命令檢查保留名稱檔案：

```bash
ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$"
```

### 2. 顯示檔案資訊（如果找到）

對於找到的檔案，顯示詳細資訊：

```bash
ls -lh <檔名>
```

### 3. 刪除檔案

使用 `rm -f` 命令刪除所有找到的保留名稱檔案：

```bash
rm -f <檔名>
```

一次刪除所有的方法：

```bash
ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$" | xargs rm -f
```

### 4. 驗證結果

確認檔案已被刪除：

```bash
ls -1 2>/dev/null | grep -E "^(nul|con|prn|aux|com[1-9]|lpt[1-9])$" && echo "⚠️ 仍存在保留名稱檔案" || echo "✅ 已成功刪除所有保留名稱檔案"
```

## 注意事項

- 僅針對目前目錄進行操作，不會遞迴搜尋子目錄
- 使用 Git Bash/Unix 命令，在 Windows 環境下最可靠
- 只刪除完全符合保留名稱的檔案（不含副檔名）

## 常見保留名稱

- `nul` - 空設備（最常見）
- `con` - 控制台
- `prn` - 印表機
- `aux` - 輔助設備
- `com1` 到 `com9` - 串列埠
- `lpt1` 到 `lpt9` - 並列埠

## 備用方案

如果 `rm -f` 失敗，可以使用 PowerShell .NET 方法：

```powershell
$path = Join-Path (Get-Location).Path "nul"
[System.IO.File]::Delete("\\?\$path")
```
