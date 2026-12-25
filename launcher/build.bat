@echo off
rem Builds KR2Launcher.exe (one self-contained file, .NET 8, Windows x64) and runs the core tests.
rem Needs the .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo The .NET 8 SDK is not installed. & exit /b 1)

echo == Core tests
dotnet run --project tests\Tests.csproj -c Release || exit /b 1

echo == Launcher
dotnet publish KR2Launcher.csproj -c Release -o publish || exit /b 1
copy /y publish\KR2Launcher.exe ..\KR2Launcher.exe >nul
echo.
echo Built ..\KR2Launcher.exe
