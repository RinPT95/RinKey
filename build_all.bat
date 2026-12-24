@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.10.1"
if exist "VERSION" for /f "usebackq tokens=1" %%v in ("VERSION") do set "APP_VER=%%v"
title Tao Goi Phan Phoi Hoan Chinh RinKey v%APP_VER%

echo ============================================================
echo   RinKey v%APP_VER% - Tao Goi Phan Phoi Hoan Chinh ^(Distribution^)
echo ============================================================
echo.

call "build_installer.bat" --nopause
if errorlevel 1 (
    popd
    pause
    exit /b 1
)

if exist "Distribution_Package" rmdir /S /Q "Distribution_Package"
mkdir "Distribution_Package\Portable_x64"
mkdir "Distribution_Package\Portable_x86"
xcopy /E /I /Y /Q "publish\win-x64\*" "Distribution_Package\Portable_x64\" >nul
if exist "publish\win-x86\RinKey.exe" xcopy /E /I /Y /Q "publish\win-x86\*" "Distribution_Package\Portable_x86\" >nul
copy /Y "README.md" "Distribution_Package\README.md" >nul
copy /Y "LICENSE" "Distribution_Package\LICENSE" >nul
if exist "dist\RinKey_Setup_%APP_VER%.exe" copy /Y "dist\RinKey_Setup_%APP_VER%.exe" "Distribution_Package\RinKey_Setup_%APP_VER%.exe" >nul
if exist "dist\RinKey_Setup_%APP_VER%_x86.exe" copy /Y "dist\RinKey_Setup_%APP_VER%_x86.exe" "Distribution_Package\RinKey_Setup_%APP_VER%_x86.exe" >nul

echo.
echo ============================================================
echo   HOAN TAT GOI PHAN PHOI: Distribution_Package\
echo   - Distribution_Package\RinKey_Setup_%APP_VER%.exe     ^(Bo cai dat 64-bit 1-Click^)
echo   - Distribution_Package\RinKey_Setup_%APP_VER%_x86.exe ^(Bo cai dat 32-bit 1-Click^)
echo   - Distribution_Package\Portable_x64\RinKey.exe        ^(Ban chay ngay 64-bit^)
echo   - Distribution_Package\Portable_x86\RinKey.exe        ^(Ban chay ngay 32-bit^)
echo ============================================================
explorer "%CD%\Distribution_Package"
popd
pause
endlocal
