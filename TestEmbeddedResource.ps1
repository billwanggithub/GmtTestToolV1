$dllPath = "D:\github\Motor_Test_APP\GmtTestToolV1\bin\Debug\net9.0-windows\GmtTestTool.dll"
$assembly = [Reflection.Assembly]::LoadFile($dllPath)

Write-Host "=== Testing Embedded Resources ==="
Write-Host ""

# List all embedded resources
Write-Host "All chip resources:"
$resources = $assembly.GetManifestResourceNames()
$resources | Where-Object { $_ -like '*chips*' } | ForEach-Object {
    Write-Host "  $_"
}

Write-Host ""

# Try to read GXXXX.json
Write-Host "Reading GXXXX.json..."
$resourceName = "GmtTestTool.chips.GXXXX.json"
$stream = $assembly.GetManifestResourceStream($resourceName)

if ($stream) {
    $reader = New-Object System.IO.StreamReader($stream)
    $content = $reader.ReadToEnd()
    $reader.Close()
    $stream.Close()

    $contentLength = $content.Length
    Write-Host "SUCCESS: Read GXXXX.json"
    Write-Host "  Content length: $contentLength chars"

    # Show first 200 chars
    $preview = $content.Substring(0, [Math]::Min(200, $contentLength))
    Write-Host "  Preview: $preview..."
} else {
    Write-Host "FAILED: Cannot read GXXXX.json"
}
