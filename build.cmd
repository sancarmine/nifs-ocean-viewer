@echo off
rem Builds dist\NifsOceanViewer.exe by running build.ps1.
rem "-ExecutionPolicy Bypass" applies to this one PowerShell process only;
rem it does not change the PC's execution policy setting.
rem   build.cmd              build dist\NifsOceanViewer.exe
rem   build.cmd -Test        also build and run the tests
rem   build.cmd -Test -Live  tests include one real call to the NIFS server
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
set "rc=%ERRORLEVEL%"
if "%rc%"=="0" exit /b 0
echo.
echo Build failed (exit code %rc%).
rem Started by double-click (cmd /c, no arguments): keep the window open to show the error.
if not "%~1"=="" exit /b %rc%
setlocal EnableDelayedExpansion
set "ccl=!cmdcmdline!"
if not "!ccl!"=="!ccl:/c =!" pause
exit /b %rc%
