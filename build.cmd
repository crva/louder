@echo off
cd /d "%~dp0"
if not exist dist mkdir dist
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /warnaserror /target:winexe /platform:x64 /win32icon:assets\icon.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:dist\Louder.exe src\*.cs
