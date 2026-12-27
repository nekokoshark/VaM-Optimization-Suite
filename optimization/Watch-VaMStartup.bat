@echo off
setlocal
if "%~1"=="" (
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Watch-VaMStartup.ps1"
) else (
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Watch-VaMStartup.ps1" -GameRoot "%~1"
)
set "rc=%errorlevel%"
pause
exit /b %rc%
