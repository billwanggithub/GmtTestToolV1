@echo off
cd /d "D:\Temp\register\WpfApp1"
for /r %%i in (nul) do (
    del "\\?\%%i" 2>nul
    if not exist "%%i" echo Deleted: %%i
)
echo.
echo All nul files have been processed.
