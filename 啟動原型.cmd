@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "MSBuildEnableWorkloadResolver=false"
dotnet run --project "Baseball\Baseball.csproj" --configuration Release -- --data-dir "%~dp0MyBaseballData"
if errorlevel 1 echo 程式無法執行，請確認已安裝 .NET 10 SDK，並查看上方錯誤訊息。
pause
