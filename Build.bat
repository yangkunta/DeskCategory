@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF

if not exist "%CSC%" (
    echo Cannot find .NET Framework 4 C# compiler: %CSC%
    exit /b 1
)

echo Compiling DeskCategory.exe ...
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 /checked+ /win32manifest:"%~dp0DeskCategory.manifest" /out:"%~dp0DeskCategory.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Xaml.dll /reference:Microsoft.VisualBasic.dll /reference:"%WPF%\PresentationFramework.dll" /reference:"%WPF%\PresentationCore.dll" /reference:"%WPF%\WindowsBase.dll" "%~dp0Localization.cs" "%~dp0Models.cs" "%~dp0ConfigManager.cs" "%~dp0Win32Interop.cs" "%~dp0DesktopHookService.cs" "%~dp0AutoCategorizer.cs" "%~dp0FenceWindow.cs" "%~dp0Dialogs.cs" "%~dp0FenceManager.cs" "%~dp0App.cs"

if errorlevel 1 (
    echo Build failed!
    exit /b 1
)

echo Build succeeded: %~dp0DeskCategory.exe
