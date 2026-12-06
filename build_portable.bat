@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.8.0"
if exist "%~dp0VERSION" set /p APP_VER=<"%~dp0VERSION"
title Build Ban Chay Doc Lap RinKey v%APP_VER% (x64 + x86)

echo ============================================================
echo   RinKey v%APP_VER% - Build ban chay doc lap Self-Contained (x64 ^& x86)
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
for /f "delims=" %%i in ('where dotnet 2^>nul') do (
    if not defined DOTNET_EXE (
        "%%i" --list-sdks 2>nul | findstr /r /b "[89]\. [1-9][0-9]\." >nul && set "DOTNET_EXE=%%i"
    )
)
if not defined DOTNET_EXE if exist "%ProgramFiles%\dotnet\dotnet.exe" (
    "%ProgramFiles%\dotnet\dotnet.exe" --list-sdks 2>nul | findstr /r /b "[89]\. [1-9][0-9]\." >nul && set "DOTNET_EXE=%ProgramFiles%\dotnet\dotnet.exe"
)
if not defined DOTNET_EXE if exist "%USERPROFILE%\.dotnet\dotnet.exe" (
    "%USERPROFILE%\.dotnet\dotnet.exe" --list-sdks 2>nul | findstr /r /b "[89]\. [1-9][0-9]\." >nul && set "DOTNET_EXE=%USERPROFILE%\.dotnet\dotnet.exe"
)

if "%DOTNET_EXE%"=="" (
    echo [LOI] Chua cai dat .NET 8.0+ SDK!
    echo Hay tai tai: https://dotnet.microsoft.com/en-us/download/dotnet/8.0
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo Su dung dotnet SDK: "%DOTNET_EXE%"

echo [1/3] Dang bien dich RinKey.exe v%APP_VER% ^(Windows 64-bit / win-x64^)...
"%DOTNET_EXE%" publish "%~dp0src\RinKey\RinKey.csproj" -c Release -r win-x64 --self-contained true -p:Version=%APP_VER% -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0publish\win-x64"
if errorlevel 1 (
    echo [LOI] Bien dich win-x64 that bai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo.
echo [2/3] Dang bien dich RinKey.exe v%APP_VER% ^(Windows 32-bit / win-x86^)...
"%DOTNET_EXE%" publish "%~dp0src\RinKey\RinKey.csproj" -c Release -r win-x86 --self-contained true -p:Version=%APP_VER% -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0publish\win-x86"
if errorlevel 1 (
    echo [LOI] Bien dich win-x86 that bai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

echo.
echo [3/3] HOAN TAT!
echo   - 64-bit: publish\win-x64\RinKey.exe ^(v%APP_VER%^)
echo   - 32-bit: publish\win-x86\RinKey.exe ^(v%APP_VER%^)
popd
if /I not "%~1"=="--nopause" pause
endlocal
