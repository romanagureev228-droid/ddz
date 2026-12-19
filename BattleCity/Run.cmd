@echo off
chcp 65001 >nul
setlocal
if not exist "%~dp0Game\BattleCity.exe" goto incomplete
if not exist "%~dp0Game\runtime\dotnet.exe" goto incomplete
if not exist "%~dp0Game\data\game.json" goto incomplete
set "DOTNET_ROOT=%~dp0Game\runtime"
set "DOTNET_ROOT_X64=%~dp0Game\runtime"
start "" "%~dp0Game\BattleCity.exe" %*
exit /b

:incomplete
echo.
echo Не найдены все файлы игры рядом с Run.cmd.
echo Нажмите правой кнопкой по ZIP и выберите «Извлечь всё».
echo Затем откройте распакованную папку и запустите Run.cmd.
echo Рядом с ним должна находиться папка Game.
echo.
pause
exit /b 1
