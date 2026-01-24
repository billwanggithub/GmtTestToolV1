@echo off
taskkill /F /IM dotnet.exe 2>nul
taskkill /F /IM GmtTestTool.exe 2>nul
echo Processes killed!
pause