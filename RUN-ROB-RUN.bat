@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo ========================================
echo      ROB RUN - POTATO GRAPHICS PRO
echo ========================================
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (
  echo.
  echo BUILD FAILED. Read the error above.
  echo If you need help, send a screenshot or copy the FIRST error.
  pause
  exit /b 1
)
echo.
echo ROB RUN build completed.
pause
