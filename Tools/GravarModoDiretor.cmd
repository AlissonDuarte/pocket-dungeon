@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0GravarModoDiretor.ps1"
if errorlevel 1 pause
