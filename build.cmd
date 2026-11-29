@echo off
rem Compile Senja Shell memakai compiler .NET Framework bawaan Windows (tanpa install apa pun)
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
cd /d "%~dp0"
"%FW%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:SenjaShell.exe /win32manifest:src\app.manifest /win32icon:src\senja.ico /resource:src\senja.ico,senja.ico /resource:CHANGELOG.md,changelog.md /resource:CHANGELOG.id.md,changelog.id.md ^
  /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:"%FW%\System.Runtime.Serialization.dll" /r:"%FW%\System.Management.dll" ^
  src\*.cs
