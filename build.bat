@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
  echo.
  echo  The .NET 8 SDK is not installed.
  echo  Install it with:   winget install Microsoft.DotNet.SDK.8
  echo  or download it from https://dotnet.microsoft.com/download/dotnet/8.0
  echo  then run build.bat again.
  echo.
  pause
  exit /b 1
)

echo Building ScreenInk (single self-contained .exe, no .NET needed on the target PC)...
dotnet publish src\ScreenInk.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
if errorlevel 1 (
  echo.
  echo  Build failed - see the errors above.
  pause
  exit /b 1
)

echo.
echo  Done:  %~dp0dist\ScreenInk.exe
echo.
start "" explorer.exe "%~dp0dist"
