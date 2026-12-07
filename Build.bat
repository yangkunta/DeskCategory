@echo off
setlocal
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF

if not exist "%CSC%" (
    echo Cannot find .NET Framework 4 C# compiler: %CSC%
    exit /b 1
)

powershell -NoProfile -Command "$ver = '1.0.0'; if (Test-Path '%~dp0Version.txt') { $v = (Get-Content '%~dp0Version.txt' -Raw).Trim(); if ($v -match '^\d+\.\d+\.\d+') { $ver = $matches[0] } }; $ts = (Get-Date).ToString('yyyy/M/d HH:mm'); $asmVer = $ver + '.0'; $lines = @('using System.Reflection;', '[assembly: AssemblyTitle(\"DeskCategory\")]', '[assembly: AssemblyProduct(\"DeskCategory\")]', ('[assembly: AssemblyVersion(\"' + $asmVer + '\")]'), ('[assembly: AssemblyFileVersion(\"' + $asmVer + '\")]'), ('[assembly: AssemblyInformationalVersion(\"' + $ver + '\")]'), '', 'namespace DeskCategory', '{', '    internal static class BuildInfo', '    {', ('        public const string Version = \"' + $ver + '\";'), ('        public const string ReleaseDate = \"' + $ts + '\";'), '    }', '}'); [System.IO.File]::WriteAllText('%~dp0BuildInfo.g.cs', (($lines -join [Environment]::NewLine) + [Environment]::NewLine), [System.Text.Encoding]::UTF8)"
if errorlevel 1 (
    echo Failed to generate BuildInfo.g.cs!
    exit /b 1
)

echo Compiling DeskCategory.exe ...
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 /checked+ /win32icon:"%~dp0DeskCategory.ico" /win32manifest:"%~dp0DeskCategory.manifest" /out:"%~dp0DeskCategory.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Xaml.dll /reference:Microsoft.VisualBasic.dll /reference:"%WPF%\PresentationFramework.dll" /reference:"%WPF%\PresentationCore.dll" /reference:"%WPF%\WindowsBase.dll" "%~dp0BuildInfo.g.cs" "%~dp0Localization.cs" "%~dp0Models.cs" "%~dp0ConfigManager.cs" "%~dp0Win32Interop.cs" "%~dp0DesktopHookService.cs" "%~dp0AutoCategorizer.cs" "%~dp0UpdateService.cs" "%~dp0GroupWindow.cs" "%~dp0Dialogs.cs" "%~dp0GroupManager.cs" "%~dp0App.cs"

if errorlevel 1 (
    echo Build failed!
    exit /b 1
)

echo Build succeeded: %~dp0DeskCategory.exe
