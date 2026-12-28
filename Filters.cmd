@echo off
setlocal
cd /d "%~dp0"
echo AIOStreams Desktop Filters ^| Unofficial Windows patch
echo.
echo I  Install filters and check for updates every minute while signed in
echo S  Show current status
echo R  Restore the original catalog and remove automatic repair
echo Q  Quit
choice /c ISRQ /n /m "Select I, S, R or Q: "
if errorlevel 4 exit /b
if not errorlevel 1 exit /b
if errorlevel 3 (set "action=remove") else if errorlevel 2 (set "action=status") else (set "action=install")
set "runtime=node.exe"
set "homeDir=%LOCALAPPDATA%\Programs\AIOStreams Desktop Filters"
if exist "%homeDir%\managed-by-aio-filters" if exist "%homeDir%\node.exe" set "runtime=%homeDir%\node.exe"
"%runtime%" --version >nul 2>&1
if errorlevel 1 (
  echo Please install Node.js 22 or newer from nodejs.org and try again.
  pause
  exit /b 1
)
(
  "%runtime%" setup.cjs %action%
  if not errorlevel 1 if "%action%"=="remove" if "%runtime%"=="%homeDir%\node.exe" del /q "%homeDir%\node.exe"
  pause
  exit /b
)
