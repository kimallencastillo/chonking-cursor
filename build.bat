@echo off
rem Builds ChonkingCursor.exe with the C# compiler that ships with Windows.
cd /d "%~dp0"
setlocal enabledelayedexpansion
set sounds=
for %%f in (sounds\*.wav) do set sounds=!sounds! /resource:%%f,%%~nxf
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /win32icon:icon.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll%sounds% /out:ChonkingCursor.exe ChonkingCursor.cs
