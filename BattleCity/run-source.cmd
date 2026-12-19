@echo off
chcp 65001 >nul
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo Для запуска исходников нужен .NET 8 SDK x64.
  echo Чтобы играть без SDK, используйте готовую сборку и Run.cmd.
  pause
  exit /b 1
)
dotnet run --project BattleCity.csproj -c Release
if errorlevel 1 pause

