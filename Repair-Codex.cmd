@echo off
setlocal
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -File "%~dp0Repair-CodexRuntime.ps1"
set "result=%errorlevel%"
if "%result%"=="0" (echo Codex runtime OK.) else (echo Repair failed. See the error above.)
if /I not "%~1"=="--check" pause
exit /b %result%
