@echo off
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Build-OFXR.ps1" %*
pause
