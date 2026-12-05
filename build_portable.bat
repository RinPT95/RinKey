@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.7.0"
if exist "%~dp0VERSION" set /p APP_VER=<"%~dp0VERSION"
title Build Ban Chay Doc Lap RinKey v%APP_VER%

echo ============================================================
echo   RinKey v%APP_VER% - Build ban chay doc lap Self-Contained x64
echo   Copyright (C) Tien Pham - Ban QLDA DTXD CT Nong nghiep TP. Dong Nai
echo ============================================================
echo.

if not exist "%~dp0src\RinKey\RinKey.csproj" (
    echo [LOI] Khong tim thay "src\RinKey\RinKey.csproj"!
    echo Hay giai nen TOAN BO file .ZIP ra thu muc rieng ^(VD: C:\RinKey^) roi chay lai.
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

set "DOTNET_EXE="
if exist "%ProgramFiles%\dotnet\dotnet.exe" set "DOTNET_EXE=%ProgramFiles%\dotnet\dotnet.exe"
if "%DOTNET_EXE%"=="" (
    for /f "delims=" %%i in ('where dotnet 2^>nul') do if "%DOTNET_EXE%"=="" set "DOTNET_EXE=%%i"
)

if "%DOTNET_EXE%"=="" (
    echo [LOI] Chua cai dat .NET 8.0+ SDK ^(x64^)!
    echo Hay tai tai: https://dotnet.microsoft.com/en-us/download/dotnet/8.0
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo Su dung dotnet: "%DOTNET_EXE%"
"%DOTNET_EXE%" --list-sdks | findstr /r /b "[89]\. [1-9][0-9]\." >nul
if %errorlevel% neq 0 (
    echo [LOI] Khong tim thay .NET 8.0+ SDK trong "%DOTNET_EXE%"!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo [1/2] Dang bien dich RinKey.exe v%APP_VER% ^(Self-Contained Single File^)...
"%DOTNET_EXE%" publish "%~dp0src\RinKey\RinKey.csproj" -c Release -r win-x64 --self-contained true -p:Version=%APP_VER% -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0publish\win-x64"

if %errorlevel% neq 0 (
    echo [LOI] Bien dich that bai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo.
echo [2/2] HOAN TAT! File chay doc lap: publish\win-x64\RinKey.exe ^(v%APP_VER%^)
popd
if /I not "%~1"=="--nopause" pause
endlocal
