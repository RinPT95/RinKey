@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

set "APP_VER=2.10.1"
if exist "VERSION" for /f "usebackq tokens=1" %%v in ("VERSION") do set "APP_VER=%%v"
title Build Ban Chay Doc Lap RinKey v%APP_VER% (Tu Dong Cai SDK Neu Thieu)

echo ============================================================
echo   RinKey v%APP_VER% - Build ban chay doc lap Self-Contained ^(x64 ^& x86^)
echo   Tu dong tai ^& cai .NET 8 SDK / VC++ Runtime neu may moi chua co!
echo   Copyright ^(C^) Tien Pham
echo ============================================================
echo.

if not exist "src\RinKey\RinKey.csproj" (
    echo [LOI] Khong tim thay "src\RinKey\RinKey.csproj"!
    echo Hay giai nen TOAN BO file .ZIP ra thu muc rieng ^(VD: C:\RinKey^) roi chay lai.
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

call :DETECT_DOTNET_SDK

if not defined DOTNET_EXE (
    echo [TU DONG] May moi chua co .NET 8.0+ SDK - dang tu dong tai va cai dat ngam...
    if exist "scripts\ensure_prerequisites.ps1" (
        powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\ensure_prerequisites.ps1" -EnsureRuntime -EnsureDotNetSdk
    )
    call :DETECT_DOTNET_SDK
)

if not defined DOTNET_EXE (
    echo [LOI] Khong the tu dong tai .NET 8.0+ SDK ^(vui long kiem tra ket noi Internet^)!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)

for %%D in ("%DOTNET_EXE%") do set "DOTNET_ROOT=%%~dpD"
if "%DOTNET_ROOT:~-1%"=="\" set "DOTNET_ROOT=%DOTNET_ROOT:~0,-1%"
set "PATH=%DOTNET_ROOT%;%PATH%"

echo Su dung dotnet SDK: "%DOTNET_EXE%"

echo [1/3] Dang bien dich RinKey.exe v%APP_VER% ^(Windows 64-bit / win-x64^)...
"%DOTNET_EXE%" publish "src\RinKey\RinKey.csproj" -c Release -r win-x64 --self-contained true -p:Version=%APP_VER% -p:PublishSingleFile=false -p:_SuppressWpfTrimError=true -p:PublishTrimmed=true -p:TrimMode=partial -p:Http3Support=false -p:JsonSerializerIsReflectionEnabledByDefault=true -p:BuiltInComInteropSupport=true -p:SatelliteResourceLanguages=en -o "publish\win-x64"
if errorlevel 1 (
    echo [LOI] Bien dich win-x64 that bai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)
call :PRUNE_DIR "publish\win-x64"

echo.
echo [2/3] Dang bien dich RinKey.exe v%APP_VER% ^(Windows 32-bit / win-x86^)...
"%DOTNET_EXE%" publish "src\RinKey\RinKey.csproj" -c Release -r win-x86 --self-contained true -p:Version=%APP_VER% -p:PublishSingleFile=false -p:_SuppressWpfTrimError=true -p:PublishTrimmed=true -p:TrimMode=partial -p:Http3Support=false -p:JsonSerializerIsReflectionEnabledByDefault=true -p:BuiltInComInteropSupport=true -p:SatelliteResourceLanguages=en -o "publish\win-x86"
if errorlevel 1 (
    echo [LOI] Bien dich win-x86 that bai!
    popd
    if /I not "%~1"=="--nopause" pause
    exit /b 1
)
call :PRUNE_DIR "publish\win-x86"

echo.
echo [3/3] HOAN TAT!
echo   - 64-bit: publish\win-x64\RinKey.exe ^(v%APP_VER%^)
echo   - 32-bit: publish\win-x86\RinKey.exe ^(v%APP_VER%^)
popd
if /I not "%~1"=="--nopause" pause
endlocal
exit /b 0

:DETECT_DOTNET_SDK
set "DOTNET_EXE="
for /f "delims=" %%i in ('where dotnet 2^>nul') do (
    if not defined DOTNET_EXE (
        "%%i" --list-sdks 2>nul | findstr /r /b "[89]\. [1-9][0-9]\." >nul && set "DOTNET_EXE=%%i"
    )
)
if not defined DOTNET_EXE if exist "%ProgramW6432%\dotnet\dotnet.exe" (
    "%ProgramW6432%\dotnet\dotnet.exe" --list-sdks 2>nul | findstr /r /b "[89]\. [1-9][0-9]\." >nul && set "DOTNET_EXE=%ProgramW6432%\dotnet\dotnet.exe"
)
if not defined DOTNET_EXE if exist "%ProgramFiles%\dotnet\dotnet.exe" (
    "%ProgramFiles%\dotnet\dotnet.exe" --list-sdks 2>nul | findstr /r /b "[89]\. [1-9][0-9]\." >nul && set "DOTNET_EXE=%ProgramFiles%\dotnet\dotnet.exe"
)
if not defined DOTNET_EXE if exist "%USERPROFILE%\.dotnet\dotnet.exe" (
    "%USERPROFILE%\.dotnet\dotnet.exe" --list-sdks 2>nul | findstr /r /b "[89]\. [1-9][0-9]\." >nul && set "DOTNET_EXE=%USERPROFILE%\.dotnet\dotnet.exe"
)
exit /b 0

:PRUNE_DIR
pushd "%~1" 2>nul || exit /b 0
del /f /q mscordaccore*.dll mscordbi.dll Microsoft.DiaSymReader.Native*.dll *.pdb 2>nul
del /f /q System.Windows.Forms*.dll WindowsFormsIntegration.dll Microsoft.VisualBasic*.dll System.Drawing*.dll 2>nul
del /f /q System.Data.Common.dll msquic.dll PresentationUI.dll 2>nul
del /f /q PresentationFramework.Luna.dll PresentationFramework.Royale.dll PresentationFramework.AeroLite.dll 2>nul
popd
exit /b 0
