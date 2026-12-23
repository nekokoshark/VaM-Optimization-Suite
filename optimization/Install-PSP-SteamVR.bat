@echo off
setlocal
if "%~1"=="" (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-Optimization.ps1" -Action Install -Profile PSP-SteamVR
) else (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-Optimization.ps1" -Action Install -Profile PSP-SteamVR -GameRoot "%~1"
)
set "rc=%errorlevel%"
echo Exit status: %rc%
pause
exit /b %rc%
