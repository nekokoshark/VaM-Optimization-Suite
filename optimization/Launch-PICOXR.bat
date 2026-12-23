@echo off
setlocal
if "%~1"=="" (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Launch-Optimization.ps1" -Profile PICOXR 
) else (
  powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Launch-Optimization.ps1" -Profile PICOXR  -GameRoot "%~1"
)
set "rc=%errorlevel%"
echo Exit status: %rc%
if not "%rc%"=="0" pause
exit /b %rc%
