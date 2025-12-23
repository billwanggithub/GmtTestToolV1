# 刪除所有 nul 檔案的 PowerShell 腳本
$rootPath = "D:\Temp\register\WpfApp1"

# 找出所有 nul 檔案
$files = Get-ChildItem -Path $rootPath -Recurse -File -Filter "nul" -ErrorAction SilentlyContinue

$count = 0
foreach ($file in $files) {
    try {
        # 使用 \\?\ 前綴來處理保留檔名
        $uncPath = "\\?\" + $file.FullName
        cmd /c "del `"$uncPath`"" 2>$null
        $count++
        Write-Host "已刪除: $($file.FullName)"
    }
    catch {
        Write-Host "無法刪除: $($file.FullName)"
    }
}

Write-Host "`n總共刪除了 $count 個 nul 檔案"

# 檢查剩餘的 nul 檔案
$remaining = (Get-ChildItem -Path $rootPath -Recurse -File -Filter "nul" -ErrorAction SilentlyContinue | Measure-Object).Count
Write-Host "剩餘 $remaining 個 nul 檔案"
