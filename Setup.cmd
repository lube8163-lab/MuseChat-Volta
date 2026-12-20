@echo off
setlocal
cd /d "%~dp0"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Get-Models.ps1"
if errorlevel 1 (
 echo Setup failed. Please see the message above.
 pause
 exit /b 1
)
echo Models verified. Opening MuseChat Volta.
start "" "%~dp0MuseChat.exe"
