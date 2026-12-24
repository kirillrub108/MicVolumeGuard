@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [ERROR] C# compiler csc.exe from .NET Framework 4.x not found.
    exit /b 1
)
echo Building MicVolumeGuard.exe...
"%CSC%" -nologo -utf8output -target:winexe -reference:System.dll,System.Core.dll,System.Windows.Forms.dll,System.Drawing.dll -out:"%~dp0MicVolumeGuard.exe" "%~dp0MicVolumeGuard.cs"
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] Build failed.
    exit /b %ERRORLEVEL%
)
echo [OK] Built: %~dp0MicVolumeGuard.exe
endlocal
