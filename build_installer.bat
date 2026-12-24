@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.10.1"
if exist "VERSION" for /f "usebackq tokens=1" %%v in ("VERSION") do set "APP_VER=%%v"
title Dong Goi Bo Cai Dat RinKey_Setup_%APP_VER%.exe

echo ============================================================
echo   RinKey v%APP_VER% - Dong goi Bo cai dat RinKey_Setup_%APP_VER% ^(x64 + x86^)
echo   Tu dong tai ^& cai .NET 8 SDK va Inno Setup 6 neu may moi chua co!
echo ============================================================
echo.

if not exist "build_portable.bat" (
    echo [LOI] Hay giai nen TOAN BO file .ZIP ra thu muc rieng ^(VD: C:\RinKey^) roi chay lai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

call "build_portable.bat" --nopause
if errorlevel 1 (
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"

if not defined ISCC (
    echo.
    echo [TU DONG] May moi chua co Inno Setup 6 - dang tu dong tai va cai dat ngam...
    if exist "scripts\ensure_prerequisites.ps1" (
        powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\ensure_prerequisites.ps1" -EnsureInnoSetup
    )
    if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
    if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
    if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
)

if not defined ISCC (
    echo.
    echo [THONG BAO] Chua the tai Inno Setup 6 ^(ISCC.exe^) do thieu ket noi mang.
    echo File Portable tu chua .NET 8 da san sang tai: publish\win-x64\RinKey.exe va publish\win-x86\RinKey.exe
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 0
)

echo.
echo [2/2] Dang dong goi Bo cai dat Windows Installer v%APP_VER% ^(x64 ^& x86^)...
"%ISCC%" "/DMyAppVersion=%APP_VER%" "/DMyAppArch=x64" "installer\RinKey_Setup.iss"
if errorlevel 1 goto :ISS_FAIL
"%ISCC%" "/DMyAppVersion=%APP_VER%" "/DMyAppArch=x86" "installer\RinKey_Setup.iss"
if errorlevel 1 goto :ISS_FAIL

echo.
echo [THANH CONG] Bo cai dat 1-Click cho may moi da san sang tai:
echo   - dist\RinKey_Setup_%APP_VER%.exe
echo   - dist\RinKey_Setup_%APP_VER%_x86.exe
goto :END

:ISS_FAIL
echo [LOI] Qua trinh dong goi Inno Setup gap su co!
popd
if /I not "%~1"=="--nopause" pause
exit /b 1

:END
popd
if /I not "%~1"=="--nopause" pause
endlocal
