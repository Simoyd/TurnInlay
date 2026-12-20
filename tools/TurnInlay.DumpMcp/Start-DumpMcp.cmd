@echo off
setlocal DisableDelayedExpansion
rem Windows-native operator only. Double-click starts with private LocalAppData defaults.
rem Optional: -PrepareFixture -CdbPath "C:\...\Debuggers\x64\cdb.exe". Agents open dump paths through MCP.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-DumpMcp.ps1" %*
set "result=%ERRORLEVEL%"
if not "%result%"=="0" echo Dump MCP stopped with an error. See the prerequisite message above.
pause
exit /b %result%
