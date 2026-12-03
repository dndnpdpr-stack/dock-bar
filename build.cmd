@echo off
rem Runs build.ps1 regardless of the PowerShell execution policy.
rem   build.cmd            light exe (needs .NET 8 Desktop Runtime)
rem   build.cmd -Install   build, then install/update the dock on this PC
rem   build.cmd -All       light + standalone exe (for sharing)
rem NOTE: keep this file ASCII only. cmd.exe reads .cmd files in the OEM code page,
rem       so UTF-8 Korean text here breaks line parsing.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
exit /b %ERRORLEVEL%
