@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.4.1"
if exist "%~dp0VERSION" set /p APP_VER=<"%~dp0VERSION"
title Tao Goi Phan Phoi Hoan Chinh RinKey v%APP_VER%

echo ============================================================
echo   RinKey v%APP_VER% - Tao Goi Phan Phoi Hoan Chinh ^(Distribution^)
echo ============================================================
echo.

call "%~dp0build_installer.bat" --nopause
if %errorlevel% neq 0 (
    popd
    pause
    exit /b 1
)

if not exist "%~dp0Distribution_Package\Portable" mkdir "%~dp0Distribution_Package\Portable"
copy /Y "%~dp0publish\win-x64\RinKey.exe" "%~dp0Distribution_Package\Portable\RinKey.exe" >nul
copy /Y "%~dp0README.md" "%~dp0Distribution_Package\README.md" >nul
copy /Y "%~dp0LICENSE" "%~dp0Distribution_Package\LICENSE" >nul
if exist "%~dp0dist\RinKey_Setup_%APP_VER%.exe" copy /Y "%~dp0dist\RinKey_Setup_%APP_VER%.exe" "%~dp0Distribution_Package\RinKey_Setup_%APP_VER%.exe" >nul

echo.
echo ============================================================
echo   HOAN TAT GOI PHAN PHOI: Distribution_Package\
echo   - Distribution_Package\RinKey_Setup_%APP_VER%.exe ^(Bo cai dat^)
echo   - Distribution_Package\Portable\RinKey.exe        ^(Ban chay ngay^)
echo ============================================================
explorer "%~dp0Distribution_Package"
popd
pause
endlocal
