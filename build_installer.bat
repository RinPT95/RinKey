@echo off
chcp 65001 >nul
title Dong Goi Bo Cai Dat RinKey_Setup_2.1.1.exe
setlocal
pushd "%~dp0"

echo ============================================================
echo   RinKey v2.1.1 - Dong goi Bo cai dat RinKey_Setup_2.1.1.exe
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
    echo De tao file Setup .exe, cai Inno Setup 6 ^(jrsoftware.org^) hoac day len GitHub!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 0
)

echo.
echo [2/2] Dang dong goi Bo cai dat Windows Installer...
"%ISCC%" "%~dp0installer\RinKey_Setup.iss"

if %errorlevel% equ 0 (
    echo.
    echo [THANH CONG] Bo cai dat da san sang tai: dist\RinKey_Setup_2.1.1.exe
) else (
    echo [LOI] Qua trinh dong goi Inno Setup gap su co!
)
popd
if /I not "%~1"=="--nopause" pause
endlocal
