@echo off
setlocal
title Nightglass
cd /d "%~dp0"

set "GODOT=%~dp0..\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe"
if not exist "%GODOT%" if defined GODOT4 set "GODOT=%GODOT4%"
if not exist "%GODOT%" (
  echo Nightglass needs Godot 4.8 ^(.NET edition^).
  echo Expected: "%GODOT%"
  echo Set the GODOT4 environment variable to the full path of the Godot executable and try again.
  pause
  exit /b 1
)

if not exist ".godot\mono\temp\bin\Debug\Nightglass.dll" (
  echo First start: building the game...
  dotnet build Nightglass.csproj -v q -nologo -clp:NoSummary
  if errorlevel 1 ( echo Build failed. & pause & exit /b 1 )
)
if not exist ".godot\uid_cache.bin" (
  echo First start: preparing resources...
  "%GODOT%" --headless --path . --import >nul 2>&1
)

start "" "%GODOT%" --path .
endlocal
