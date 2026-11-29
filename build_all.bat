@echo off
chcp 65001 >nul
title Tao Goi Phan Phoi Hoan Chinh RinKey v2.2.0
setlocal
pushd "%~dp0"

echo ============================================================
echo   RinKey v2.2.0 - Tao Goi Phan Phoi Hoan Chinh ^(Distribution^)
echo ============================================================
echo.

if not exist "%~dp0build_installer.bat" (
    echo [LOI] Hay giai nen TOAN BO file .ZIP ra thu muc rieng ^(VD: C:\RinKey^) roi chay lai!
    popd
    pause
    exit /b 1
)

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
if exist "%~dp0dist\RinKey_Setup_2.2.0.exe" copy /Y "%~dp0dist\RinKey_Setup_2.2.0.exe" "%~dp0Distribution_Package\RinKey_Setup_2.2.0.exe" >nul

echo.
echo ============================================================
echo   HOAN TAT GOI PHAN PHOI: Distribution_Package\
echo   - Distribution_Package\RinKey_Setup_2.2.0.exe ^(Bo cai dat^)
echo   - Distribution_Package\Portable\RinKey.exe    ^(Ban chay ngay^)
echo ============================================================
explorer "%~dp0Distribution_Package"
popd
pause
endlocal
