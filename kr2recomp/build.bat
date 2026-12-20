@echo off
rem Builds the Ken's Rage 2 recomp (kr2.exe) with the ReXGlue SDK.
rem Double-click it. Everything it prints is also saved to build.log next to this file.
setlocal EnableDelayedExpansion
cd /d "%~dp0"
if "%~1"=="--inner" goto inner

powershell -NoProfile -ExecutionPolicy Bypass -Command "cmd /c '%~f0' --inner 2>&1 | ForEach-Object { \"$_\" } | Tee-Object -FilePath '%~dp0build.log'; exit $LASTEXITCODE"
set "RC=%ERRORLEVEL%"
echo.
if "%RC%"=="0" echo BUILD SUCCEEDED.
if not "%RC%"=="0" echo BUILD FAILED - tell Claude, it can read build.log.
pause
exit /b %RC%

:inner
rem ---- tool locations (change these if you move things) ----
set "TOOLS=D:\ninja"
set "REXSDK=%TOOLS%\win-amd64"
set "CMAKEDIR=%TOOLS%\cmake-4.5.1-windows-x86_64\bin"
set "LLVMDIR=C:\Program Files\LLVM\bin"

if not exist "%REXSDK%\bin\rexglue.exe" goto no_sdk
if not exist "%CMAKEDIR%\cmake.exe" goto no_cmake
if not exist "%TOOLS%\ninja.exe" goto no_ninja

rem ---- Visual Studio environment: Windows SDK headers and libraries ----
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" goto no_vs
set "VSDIR="
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSDIR=%%i"
if not defined VSDIR goto no_vs
call "%VSDIR%\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 goto no_vs

rem Put LLVM first so its Clang wins over the older one Visual Studio ships.
set "PATH=%LLVMDIR%;%TOOLS%;%CMAKEDIR%;%PATH%"

rem ---- ReXGlue v0.14.0 needs Clang 22 or newer on Windows ----
where clang >nul 2>nul
if errorlevel 1 goto no_clang
set "CLANGVER="
for /f "tokens=3" %%v in ('clang --version ^| findstr /b /c:"clang version"') do set "CLANGVER=%%v"
if not defined CLANGVER goto no_clang
for /f "delims=." %%m in ("!CLANGVER!") do set "CLANGMAJOR=%%m"
echo Using Clang !CLANGVER!
if !CLANGMAJOR! LSS 22 goto old_clang

echo.
echo === 1/3 Generating C++ from default.xex ===
"%REXSDK%\bin\rexglue.exe" codegen kr2_manifest.toml
if errorlevel 1 goto failed

echo.
echo === 2/3 Configuring ===
cmake --preset win-amd64 -DCMAKE_PREFIX_PATH="%REXSDK%" -DCMAKE_C_COMPILER=clang -DCMAKE_CXX_COMPILER=clang++
if errorlevel 1 goto failed

echo.
echo === 3/3 Compiling - this is about 3.3 million lines, so it takes a while ===
cmake --build --preset win-amd64-release
if errorlevel 1 goto failed

echo.
echo Output folder: %~dp0out\build\win-amd64\Release
exit /b 0

:no_sdk
echo ERROR: ReXGlue SDK not found at %REXSDK%
exit /b 1
:no_cmake
echo ERROR: cmake.exe not found in %CMAKEDIR%
exit /b 1
:no_ninja
echo ERROR: ninja.exe not found in %TOOLS%
exit /b 1
:no_vs
echo ERROR: Visual Studio 2022 with "Desktop development with C++" was not found.
exit /b 1
:no_clang
echo ERROR: Clang not found. Install LLVM 22 or newer from https://github.com/llvm/llvm-project/releases
echo        - the LLVM-*-win64.exe installer - into C:\Program Files\LLVM.
exit /b 1
:old_clang
echo ERROR: Clang !CLANGVER! is too old. ReXGlue v0.14.0 needs Clang 22 or newer on Windows.
echo        Install LLVM 22+ from https://github.com/llvm/llvm-project/releases into C:\Program Files\LLVM.
exit /b 1
:failed
echo ERROR: a build step failed. See the messages above.
exit /b 1
