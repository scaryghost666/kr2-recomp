@echo off
rem Rebuilds KR2Launcher.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find csc.exe from .NET Framework 4.x.
  exit /b 1
)
cd /d "%~dp0"
"%CSC%" /nologo /codepage:65001 /target:winexe /win32icon:src\app.ico /resource:src\wallpaper.jpg,KR2Launcher.wallpaper.jpg /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:..\KR2Launcher.exe src\Core.cs src\Xiso.cs src\GameSetup.cs src\MainForm.cs src\SettingsForm.cs || exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /out:tests\tests.exe src\Core.cs src\Xiso.cs src\GameSetup.cs tests\Tests.cs || exit /b 1
tests\tests.exe || exit /b 1
echo Built ..\KR2Launcher.exe
