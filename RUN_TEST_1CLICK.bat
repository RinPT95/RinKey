@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.8.2"
if exist "%~dp0VERSION" set /p APP_VER=<"%~dp0VERSION"
title Chay Thu va Kiem Thu Tu Dong RinKey v%APP_VER% (1-Click)

set "HOST_RID=win-x64"
set "ARCH_LBL=x64"
if /I "%PROCESSOR_ARCHITECTURE%"=="x86" if "%PROCESSOR_ARCHITEW6432%"=="" (
    set "HOST_RID=win-x86"
    set "ARCH_LBL=x86"
)

echo ============================================================================
echo   RINKEY v%APP_VER% FINAL - BIEN DICH, KIEM THU TU DONG VA CHAY THU NGAY
echo   Thu muc: %~dp0 ^(%HOST_RID%^)
echo   Copyright (C) Tien Pham - Ban QLDA DTXD CT Nong nghiep TP. Dong Nai
echo ============================================================================
echo.

if not exist "%~dp0build_portable.bat" (
    echo [LOI] Khong tim thay file "build_portable.bat"! Hay giai nen TOAN BO file .ZIP truoc.
    popd
    pause
    exit /b 1
)

echo [1/4] Dang dong phien ban RinKey cu ^(ke ca ban dang chay quyen ADMIN^)...
taskkill /F /IM RinKey.exe >nul 2>&1
tasklist /FI "IMAGENAME eq RinKey.exe" 2>nul | find /I "RinKey.exe" >nul
if not errorlevel 1 (
    echo       Phat hien ban RinKey cu dang chay quyen ADMIN - dang yeu cau tat voi quyen Admin...
    powershell -NoProfile -Command "Start-Process taskkill -ArgumentList '/F','/IM','RinKey.exe' -Verb RunAs -WindowStyle Hidden -Wait" >nul 2>&1
    timeout /t 1 /nobreak >nul
)

echo [2/4] Bien dich ban chay thu RinKey.exe v%APP_VER%...
call "%~dp0build_portable.bat" --nopause
if errorlevel 1 (
    echo [LOI] Bien dich that bai!
    popd
    pause
    exit /b 1
)

echo.
echo [3/4] Dang chay bo tu kiem thu 220+ ca test loi go tieng Viet, RTF va ma hoa ^(%HOST_RID%^)...
"%~dp0publish\%HOST_RID%\RinKey.exe" --selftest --silent
set "TEST_EXIT=%errorlevel%"
if exist "%~dp0publish\%HOST_RID%\selftest_report.txt" (
    type "%~dp0publish\%HOST_RID%\selftest_report.txt"
    del /f /q "%~dp0publish\%HOST_RID%\selftest_report.txt" >nul 2>&1
)
if not "%TEST_EXIT%"=="0" (
    echo [CANH BAO] Co ca kiem thu chua dat!
    popd
    pause
    exit /b 1
)

echo.
echo [4/4] Khoi chay phan mem RinKey v%APP_VER% ^(che do thay the ban cu --replace^)...
start "" "%~dp0publish\%HOST_RID%\RinKey.exe" --replace
echo.
echo [THANH CONG] RinKey v%APP_VER% da mo! Hay kiem tra thanh tieu de hien thi "%ARCH_LBL% · %APP_VER%".
popd
pause
endlocal
