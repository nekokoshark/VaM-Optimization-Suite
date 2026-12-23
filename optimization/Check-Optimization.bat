@echo off
setlocal
if "%~1"=="" (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-Optimization.ps1" -Action Check
) else (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-Optimization.ps1" -Action Check -GameRoot "%~1"
)
set "rc=%errorlevel%"
echo Exit status: %rc%
pause
exit /b %rc%
