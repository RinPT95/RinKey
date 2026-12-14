@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0"

title Tu Dong Cai Du Moi Thu Vien ^& Cong Cu Cho May Windows Moi (1-Click)

set "NO_PAUSE=0"
for %%A in (%*) do (
    if /I "%%~A"=="--nopause" set "NO_PAUSE=1"
)

echo ============================================================================
echo   RINKEY - CONG CU TU DONG CAI DU MOI THU VIEN CHO MAY WINDOWS MOI (1-CLICK)
echo   Tu dong kiem tra, tai va cai dat ngam:
echo     1. Microsoft Visual C++ 2015-2022 Redistributable ^(x64 / x86^)
echo     2. Microsoft .NET 8.0 Windows Desktop Runtime
echo     3. .NET 8.0 SDK + Inno Setup 6 + CMake + MinGW-w64 g++
echo ============================================================================
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\ensure_prerequisites.ps1" -EnsureRuntime -EnsureDotNetSdk -EnsureInnoSetup -EnsureCppToolchain
set "PS_EXIT=%errorlevel%"

echo.
if not "%PS_EXIT%"=="0" (
    echo [CANH BAO] Mot so goi chua the tai ve ^(vui long kiem tra ket noi Internet^). Ma loi: %PS_EXIT%
    popd
    if "%NO_PAUSE%"=="0" pause
    exit /b %PS_EXIT%
)

echo [HOAN TAT] May da duoc trang bi day du thu vien va cong cu!
popd
if "%NO_PAUSE%"=="0" pause
endlocal
exit /b 0
