$assembly = [Reflection.Assembly]::LoadFile("D:\github\Motor_Test_APP\GmtTestToolV1\bin\Debug\net9.0-windows\GmtTestTool.dll")
$resources = $assembly.GetManifestResourceNames()

Write-Host "所有嵌入式資源："
$resources | ForEach-Object { Write-Host "  $_" }

Write-Host "`nchips 資料夾的資源："
$resources | Where-Object { $_ -like '*chips*' } | ForEach-Object { Write-Host "  $_" }
