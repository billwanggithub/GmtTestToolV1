$reservedNames = @("CON", "PRN", "AUX", "NUL", 
                   "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                   "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9")

$currentPath = Get-Location

Write-Host "Scanning for reserved files in: $currentPath"

foreach ($name in $reservedNames) {
    # Find files matching the reserved names (case insensitive)
    # We use -Force to find hidden/system files as well
    $files = Get-ChildItem -Path $currentPath -Recurse -File -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq $name }

    foreach ($file in $files) {
        $fullPath = $file.FullName
        Write-Host "Found reserved file: $fullPath"
        
        # Use the \\?\ prefix to bypass Windows reserved name checks
        $uncPath = "\\?\$fullPath"
        
        try {
            # PowerShell's Remove-Item might still struggle, so we use cmd /c del
            cmd /c "del /f /q `"$uncPath`"" 2>$null
            
            if (-not (Test-Path -LiteralPath $uncPath)) {
                Write-Host "Successfully deleted: $fullPath" -ForegroundColor Green
            } else {
                Write-Host "Failed to delete: $fullPath" -ForegroundColor Red
            }
        } catch {
            Write-Host "Error deleting $fullPath : $_" -ForegroundColor Red
        }
    }
}

Write-Host "Scan and delete complete."
