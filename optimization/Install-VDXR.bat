@echo off
setlocal
if "%~1"=="" (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-Optimization.ps1" -Action Install -Profile VDXR
) else (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-Optimization.ps1" -Action Install -Profile VDXR -GameRoot "%~1"
)
set "rc=%errorlevel%"
echo Exit status: %rc%
pause
exit /b %rc%
