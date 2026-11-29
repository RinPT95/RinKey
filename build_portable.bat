@echo off
chcp 65001 >nul
title Build Ban Chay Doc Lap RinKey v2.2.0
setlocal
pushd "%~dp0"

echo ============================================================
echo   RinKey v2.2.0 - Build ban chay doc lap Self-Contained x64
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
    echo [LOI] Chua cai dat .NET 8.0 SDK ^(x64^)!
    echo Hay tai tai: https://dotnet.microsoft.com/en-us/download/dotnet/8.0
    echo Hoac chay PowerShell: winget install -e --id Microsoft.DotNet.SDK.8 --source winget
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo Su dung dotnet: "%DOTNET_EXE%"
"%DOTNET_EXE%" --list-sdks | findstr /b "8\." >nul
if %errorlevel% neq 0 (
    echo [LOI] Khong tim thay .NET 8.0 SDK trong "%DOTNET_EXE%"!
    echo Hay cai .NET 8.0 SDK x64 tai: https://dotnet.microsoft.com/en-us/download/dotnet/8.0
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo [1/2] Dang bien dich RinKey.exe ^(Self-Contained Single File - khong thieu DLL^)...
"%DOTNET_EXE%" publish "%~dp0src\RinKey\RinKey.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0publish\win-x64"

if %errorlevel% neq 0 (
    echo [LOI] Bien dich that bai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo.
echo [2/2] HOAN TAT! File chay doc lap: publish\win-x64\RinKey.exe
echo Ban co the chep file nay sang bat ky may Windows 10/11 nao va chay ngay!
popd
if /I not "%~1"=="--nopause" pause
endlocal
