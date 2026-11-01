@echo off
rem Windows operator: run the test, then leave the MCP server running for result inspection.
call "%~dp0Start-DumpMcp.cmd" -TestUnicode %*
