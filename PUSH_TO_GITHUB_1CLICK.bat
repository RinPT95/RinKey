@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

if not exist "src\RinKey\RinKey.csproj" (
    if exist "..\src\RinKey\RinKey.csproj" (
        popd
        pushd "%~dp0.."
    ) else (
        echo [LOI] Khong tim thay thu muc ma nguon src\RinKey!
        popd
        pause
        exit /b 1
    )
)

set "CUR_VER=2.10.0"
if exist "VERSION" for /f "usebackq tokens=1" %%v in ("VERSION") do set "CUR_VER=%%v"
title Cap Nhat Version va Day RinKey len GitHub (RinPT95)

set "DEFAULT_REPO=https://github.com/RinPT95/RinKey.git"

echo ============================================================================
echo   RINKEY - TU DONG DONG BO VERSION, DAY LEN GITHUB VA BUILD WINDOWS + MACOS
echo   Version hien tai: v%CUR_VER%
echo   Repo GitHub     : %DEFAULT_REPO%
echo ============================================================================
echo.

where git >nul 2>nul
if errorlevel 1 (
    echo [THONG BAO] May chua cai Git. Dang cai dat Git tu dong qua winget...
    winget install -e --id Git.Git --source winget --accept-source-agreements --accept-package-agreements
    popd
    pause
    exit /b 1
)

echo Chon kieu cap nhat phien ban ^(tu dong dong bo toan bo Windows + macOS + Installer^):
echo   [1] Giu nguyen phien ban hien tai ^(v%CUR_VER%^) - khuyen dung khi moi giai nen ban moi
echo   [2] Tu dong tang ban va loi ^(Patch: x.y.Z+1^)
echo   [3] Tu dong tang ban tinh nang ^(Minor: x.Y+1.0^)
echo   [4] Tu dong tang ban lon ^(Major: X+1.0.0^)
echo.
set "BUMP_CHOICE=1"
set /p BUMP_CHOICE=Nhap lua chon ^(1/2/3/4, mac dinh 1^): 

set "BUMP_MODE=keep"
if "%BUMP_CHOICE%"=="2" set "BUMP_MODE=patch"
if "%BUMP_CHOICE%"=="3" set "BUMP_MODE=minor"
if "%BUMP_CHOICE%"=="4" set "BUMP_MODE=major"

echo.
echo [1/4] Dang dong bo VERSION tren toan bo du an ^(Windows, macOS, README, Plist^)...
set "NEW_VER="
for /f "delims=" %%v in ('powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\sync_version.ps1" -Mode %BUMP_MODE%') do set "NEW_VER=%%v"
if "%NEW_VER%"=="" (
    echo [LOI] Khong the dong bo phien ban qua scripts\sync_version.ps1!
    popd
    pause
    exit /b 1
)
echo       -^> Phien ban dong bo: v%NEW_VER%

set "REPO_URL="
set /p REPO_URL=Nhan Enter de dung repo mac dinh hoac dan link GitHub Repo khac: 
if "%REPO_URL%"=="" set "REPO_URL=%DEFAULT_REPO%"

echo.
echo [2/4] Khoi tao Git va dong goi thay doi...
if not exist ".git" git init
git config user.name >nul 2>&1 || git config user.name "Tien Pham"
git config user.email >nul 2>&1 || git config user.email "RinPT95@users.noreply.github.com"

git branch -M main
git remote remove origin >nul 2>&1
git remote add origin "%REPO_URL%"

git add -A
git diff --cached --quiet
if errorlevel 1 (
    git commit -m "Release RinKey v%NEW_VER% - Full Zero-Lag Vietnamese IME, RTF Converter, Font Manager & 201 Phrase Dictionary"
) else (
    echo       Khong co thay doi moi can commit, tiep tuc day len GitHub...
)

echo [3/4] Dang day ma nguon len nhanh main...
git push -u origin main
if %errorlevel% equ 0 goto :PUSH_TAG

echo.
echo [THONG BAO] Nhanh main tren GitHub dang co lich su cu khac nhau.
set "FORCE_ANS=Y"
set /p FORCE_ANS=Ban co muon cap nhat de sach bang ban v%NEW_VER% nay khong? ^(Y/N, mac dinh Y^): 
if /I not "%FORCE_ANS%"=="Y" (
    echo [HUY] Da dung thao tac push.
    popd
    pause
    exit /b 1
)
git push -f origin main
if %errorlevel% neq 0 (
    echo [LOI] Khong the push len GitHub. Kiem tra ket noi mang va dang nhap Git.
    popd
    pause
    exit /b 1
)

:PUSH_TAG
echo [4/4] Dang gan tag v%NEW_VER% de GitHub Actions tu dong build Windows + macOS...
git tag -f "v%NEW_VER%"
git push -f origin "v%NEW_VER%"

echo.
echo ============================================================================
echo   THANH CONG 100%%! PHIEN BAN v%NEW_VER% DANG DUOC BUILD TU DONG!
echo   1. Theo doi tien trinh build : https://github.com/RinPT95/RinKey/actions
echo   2. Tai Setup Windows ^& macOS : https://github.com/RinPT95/RinKey/releases
echo   ^(Sau khoang 2-3 phut se co du RinKey_Setup_%NEW_VER%.exe va .dmg^)
echo ============================================================================
popd
pause
endlocal
