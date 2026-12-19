@echo off
chcp 65001 >nul
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo Для сборки нужен .NET 8 SDK x64. Готовую игру запускайте через Run.cmd.
  pause
  exit /b 1
)
dotnet build BattleCity.csproj -c Release
if errorlevel 1 (
  echo Сборка не выполнена. Проверьте сообщения выше и доступ к NuGet.
  pause
  exit /b 1
)
echo Сборка завершена.
pause

