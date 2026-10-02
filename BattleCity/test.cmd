@echo off
chcp 65001 >nul
cd /d "%~dp0Game"
set "DOTNET_ROOT=%~dp0Game\runtime"
set "DOTNET_ROOT_X64=%~dp0Game\runtime"
start "" /wait "BattleCity.exe" --self-test
if exist self-test-results.txt type self-test-results.txt
pause