@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.8.2"
if exist "%~dp0VERSION" set /p APP_VER=<"%~dp0VERSION"
title Tao Goi Phan Phoi Hoan Chinh RinKey v%APP_VER%

echo ============================================================
echo   RinKey v%APP_VER% - Tao Goi Phan Phoi Hoan Chinh ^(Distribution^)
echo ============================================================
echo.

call "%~dp0build_installer.bat" --nopause
if errorlevel 1 (
    popd
    pause
    exit /b 1
)

if not exist "%~dp0Distribution_Package\Portable_x64" mkdir "%~dp0Distribution_Package\Portable_x64"
if not exist "%~dp0Distribution_Package\Portable_x86" mkdir "%~dp0Distribution_Package\Portable_x86"
copy /Y "%~dp0publish\win-x64\RinKey.exe" "%~dp0Distribution_Package\Portable_x64\RinKey.exe" >nul
if exist "%~dp0publish\win-x86\RinKey.exe" copy /Y "%~dp0publish\win-x86\RinKey.exe" "%~dp0Distribution_Package\Portable_x86\RinKey.exe" >nul
copy /Y "%~dp0README.md" "%~dp0Distribution_Package\README.md" >nul
copy /Y "%~dp0LICENSE" "%~dp0Distribution_Package\LICENSE" >nul
if exist "%~dp0dist\RinKey_Setup_%APP_VER%.exe" copy /Y "%~dp0dist\RinKey_Setup_%APP_VER%.exe" "%~dp0Distribution_Package\RinKey_Setup_%APP_VER%.exe" >nul
if exist "%~dp0dist\RinKey_Setup_%APP_VER%_x86.exe" copy /Y "%~dp0dist\RinKey_Setup_%APP_VER%_x86.exe" "%~dp0Distribution_Package\RinKey_Setup_%APP_VER%_x86.exe" >nul

echo.
echo ============================================================
echo   HOAN TAT GOI PHAN PHOI: Distribution_Package\
echo   - Distribution_Package\RinKey_Setup_%APP_VER%.exe     ^(Bo cai dat 64-bit^)
echo   - Distribution_Package\RinKey_Setup_%APP_VER%_x86.exe ^(Bo cai dat 32-bit^)
echo   - Distribution_Package\Portable_x64\RinKey.exe        ^(Ban chay ngay 64-bit^)
echo   - Distribution_Package\Portable_x86\RinKey.exe        ^(Ban chay ngay 32-bit^)
echo ============================================================
explorer "%~dp0Distribution_Package"
popd
pause
endlocal
