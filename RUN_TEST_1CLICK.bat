@echo off
chcp 65001 >nul
title Chay Thu va Kiem Thu Tu Dong RinKey v2.1.1 (1-Click)
setlocal
pushd "%~dp0"

echo ============================================================================
echo   RINKEY v2.1.1 - BIEN DICH, KIEM THU TU DONG VA CHAY THU NGAY (1-CLICK)
echo   Copyright (C) Tien Pham - Ban QLDA DTXD CT Nong nghiep TP. Dong Nai
echo ============================================================================
echo.

if not exist "%~dp0build_portable.bat" (
    echo [LOI] Khong tim thay file "build_portable.bat" cung thu muc!
    echo.
    echo NGUYEN NHAN: Ban dang mo chay truc tiep ben trong file nen .ZIP
    echo              hoac da chep rieng file RUN_TEST_1CLICK.bat ra ngoai.
    echo.
    echo CACH KHAC PHUC:
    echo   1. Chuot phai vao file .ZIP -^> chon "Extract All..." ^(Giai nen het^)
    echo      ra mot thu muc rieng ^(vi du: C:\RinKey^).
    echo   2. Mo thu muc vua giai nen do roi nhay dup lai RUN_TEST_1CLICK.bat!
    echo.
    popd
    pause
    exit /b 1
)

if not exist "%~dp0src\RinKey\RinKey.csproj" (
    echo [LOI] Khong tim thay thu muc ma nguon "src\RinKey\RinKey.csproj"!
    echo Hay giai nen TOAN BO file .ZIP ra thu muc rieng roi chay lai.
    popd
    pause
    exit /b 1
)

echo [1/4] Tat phien ban RinKey cu neu dang chay ngam...
taskkill /F /IM RinKey.exe >nul 2>&1

echo [2/4] Bien dich ban chay thu RinKey.exe (Self-Contained win-x64)...
call "%~dp0build_portable.bat" --nopause
if %errorlevel% neq 0 (
    echo [LOI] Bien dich that bai! Kiem tra lai .NET 8.0 SDK x64.
    popd
    pause
    exit /b 1
)

echo.
echo [3/4] Dang chay bo tu kiem thu 75+ ca test loi go tieng Viet va ma hoa...
"%~dp0publish\win-x64\RinKey.exe" --selftest --silent
set "TEST_EXIT=%errorlevel%"
if exist "%~dp0publish\win-x64\selftest_report.txt" (
    type "%~dp0publish\win-x64\selftest_report.txt"
    del /f /q "%~dp0publish\win-x64\selftest_report.txt" >nul 2>&1
)
if %TEST_EXIT% neq 0 (
    echo [CANH BAO] Co ca kiem thu chua dat!
    popd
    pause
    exit /b 1
)

echo.
echo [4/4] Khoi chay phan mem RinKey v2.1.1 de ban trai nghiem thuc te...
start "" "%~dp0publish\win-x64\RinKey.exe"
echo.
echo [THANH CONG] RinKey v2.1.1 da mo! Hay kiem tra icon chu V xanh duoi khay he thong.
popd
pause
endlocal
