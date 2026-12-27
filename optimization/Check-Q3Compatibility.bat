@echo off
setlocal
if "%~1"=="" (
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Check-Q3Compatibility.ps1"
) else (
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Check-Q3Compatibility.ps1" -GameRoot "%~1"
)
set "rc=%errorlevel%"
echo Exit status: %rc%
pause
exit /b %rc%
