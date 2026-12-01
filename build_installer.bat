@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.5.0"
if exist "%~dp0VERSION" set /p APP_VER=<"%~dp0VERSION"
title Dong Goi Bo Cai Dat RinKey_Setup_%APP_VER%.exe

echo ============================================================
echo   RinKey v%APP_VER% - Dong goi Bo cai dat RinKey_Setup_%APP_VER%.exe
echo ============================================================
echo.

if not exist "%~dp0build_portable.bat" (
    echo [LOI] Hay giai nen TOAN BO file .ZIP ra thu muc rieng ^(VD: C:\RinKey^) roi chay lai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

call "%~dp0build_portable.bat" --nopause
if %errorlevel% neq 0 (
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"

if "%ISCC%"=="" (
    echo.
    echo [THONG BAO] Khong tim thay Inno Setup 6 ^(ISCC.exe^).
    echo File Portable da san sang tai: publish\win-x64\RinKey.exe
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 0
)

echo.
echo [2/2] Dang dong goi Bo cai dat Windows Installer v%APP_VER%...
"%ISCC%" "/DMyAppVersion=%APP_VER%" "%~dp0installer\RinKey_Setup.iss"

if %errorlevel% equ 0 (
    echo.
    echo [THANH CONG] Bo cai dat da san sang tai: dist\RinKey_Setup_%APP_VER%.exe
) else (
    echo [LOI] Qua trinh dong goi Inno Setup gap su co!
)
popd
if /I not "%~1"=="--nopause" pause
endlocal
