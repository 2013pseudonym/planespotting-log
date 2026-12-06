@echo off
rem builds PlanespotterLog.exe using the C# compiler that comes with Windows
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:app.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /out:PlanespotterLog.exe PlanespotterLog.cs
if errorlevel 1 (echo Build failed) else (echo Built PlanespotterLog.exe)
pause
