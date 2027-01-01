@echo off
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Restore-Render.ps1" %*
pause
