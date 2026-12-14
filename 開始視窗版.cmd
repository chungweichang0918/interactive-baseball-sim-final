@echo off
cd /d "%~dp0"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "NUGET_PACKAGES=%~dp0.nuget"
echo Building the Windows Forms version...
dotnet build "src\Baseball.WinForms\Baseball.WinForms.csproj" --configuration Release --nologo -v quiet
if errorlevel 1 (
    echo.
    echo Build failed. Check that the .NET 10 SDK is installed.
    pause
    exit /b 1
)
start "" "src\Baseball.WinForms\bin\Release\net10.0-windows\Baseball.WinForms.exe"
