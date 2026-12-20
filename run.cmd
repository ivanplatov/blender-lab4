@echo off
setlocal
pushd "%~dp0"
dotnet run --project lab4\Lab4.csproj --configuration Release -- lab4\config.json
if errorlevel 1 pause
popd
