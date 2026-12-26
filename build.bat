@echo off
rem Builds ChonkingCursor.exe with the C# compiler that ships with Windows.
cd /d "%~dp0"
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:ChonkingCursor.exe ChonkingCursor.cs
