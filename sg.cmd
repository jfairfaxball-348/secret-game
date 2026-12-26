@echo off
rem One entry point for everything. See sealed\TECH.md.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\sg.ps1" %*
exit /b %ERRORLEVEL%
