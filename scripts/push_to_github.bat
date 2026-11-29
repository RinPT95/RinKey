@echo off
chcp 65001 >nul
title Day Ma Nguon RinKey v2.2.0 len GitHub (duytien19952009-byte)
setlocal
pushd "%~dp0"

if not exist "%~dp0src\RinKey\RinKey.csproj" (
    if exist "%~dp0..\src\RinKey\RinKey.csproj" (
        popd
        pushd "%~dp0.."
    ) else (
        echo [LOI] Khong tim thay thu muc ma nguon src\RinKey!
        echo Hay giai nen TOAN BO file .ZIP ra thu muc rieng ^(VD: C:\RinKey^) roi chay lai.
        popd
        pause
        exit /b 1
    )
)

set "DEFAULT_REPO=https://github.com/duytien19952009-byte/RinKey.git"

echo ============================================================================
echo   RINKEY v2.2.0 - DAY MA NGUON LEN GITHUB VA TU DONG BUILD SETUP.EXE
echo   Tai khoan GitHub: duytien19952009-byte
echo   Repo mac dinh   : %DEFAULT_REPO%
echo ============================================================================
echo.

where git >nul 2>nul
if %errorlevel% neq 0 (
    echo [THONG BAO] May chua cai Git. Dang cai dat Git tu dong qua winget...
    winget install -e --id Git.Git --source winget --accept-source-agreements --accept-package-agreements
    echo.
    echo Hay dong cua so nay va nhay dup chay lai file nay sau khi cai xong Git!
    popd
    pause
    exit /b 1
)

echo [LUU Y] Truoc khi nhan Enter, hay dam bao ban da tao 1 repo trong ten "RinKey"
echo         ^(Public, KHONG tich chon Add a README^) tren tai khoan duytien19952009-byte.
echo.
set "REPO_URL="
set /p REPO_URL=Nhan Enter de dung repo mac dinh hoac dan link repo khac: 
if "%REPO_URL%"=="" set "REPO_URL=%DEFAULT_REPO%"

echo.
echo [1/4] Khoi tao Git va cau hinh tac gia...
if not exist ".git" git init
git config user.name >nul 2>&1 || git config user.name "Tien Pham"
git config user.email >nul 2>&1 || git config user.email "duytien19952009-byte@users.noreply.github.com"

git branch -M main
git remote remove origin >nul 2>&1
git remote add origin "%REPO_URL%"

echo [2/4] Dong goi thay doi ^(git add / commit^)...
git add -A
git diff --cached --quiet
if %errorlevel% neq 0 (
    git commit -m "Release RinKey v2.2.0 - Silent startup, hardened engine & GitHub CI"
) else (
    echo       Khong co thay doi moi can commit, tiep tuc day len GitHub...
)

echo [3/4] Dang day ma nguon len nhanh main...
git push -u origin main
if %errorlevel% neq 0 (
    echo.
    echo [LOI] Khong day duoc ma nguon len GitHub!
    echo Kiem tra nhanh 2 diem sau:
    echo   1. Ban da tao repo "RinKey" ^(Public, TRONG - khong co README^) tren duytien19952009-byte chua?
    echo   2. Neu cua so dang nhap GitHub hien len, hay bam Sign in with your browser.
    echo   ^(Neu repo da co san file README, chay: git pull origin main --rebase roi push lai.^)
    popd
    pause
    exit /b 1
)

echo [4/4] Dang gan tag v2.2.0 de kich hoat GitHub Actions tu dong build Setup.exe...
git tag -f v2.2.0
git push -f origin v2.2.0

echo.
echo ============================================================================
echo   THANH CONG 100%%!
echo   1. Xem tien trinh tu dong build : https://github.com/duytien19952009-byte/RinKey/actions
echo   2. Tai file Setup.exe ^& Portable: https://github.com/duytien19952009-byte/RinKey/releases
echo   ^(Cho khoang 2-3 phut de GitHub Actions tu dong chay test va xuat Setup.exe^)
echo ============================================================================
popd
pause
endlocal
