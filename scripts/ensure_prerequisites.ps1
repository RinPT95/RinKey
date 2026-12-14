# ============================================================================
# RinKey — Tự động kiểm tra, tải và cài đặt mọi thư viện / bộ biên dịch còn thiếu trên máy mới
# Hỗ trợ:
#   -EnsureRuntime      : Microsoft Visual C++ 2015-2022 Redistributable (x64/x86) + .NET 8 Desktop Runtime
#   -EnsureDotNetSdk    : .NET 8.0 SDK (dotnet-install.ps1 không cần quyền Admin + ghi DOTNET_ROOT & User PATH)
#   -EnsureInnoSetup    : Inno Setup 6 (ISCC.exe — cài tự động vào CurrentUser không cần Admin)
#   -EnsureCppToolchain : CMake + MinGW-w64 g++ (kèm portable fallback w64devkit cho máy Win10 thiếu winget)
# Copyright (C) Tien Pham
# ============================================================================
param(
    [switch]$EnsureRuntime,
    [switch]$EnsureDotNetSdk,
    [switch]$EnsureInnoSetup,
    [switch]$EnsureCppToolchain
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

function Get-NativeSystem32Dir {
    if ([Environment]::Is64BitOperatingSystem -and -not [Environment]::Is64BitProcess) {
        $sysnative = Join-Path $env:SystemRoot "Sysnative"
        if (Test-Path $sysnative) { return $sysnative }
    }
    return (Join-Path $env:SystemRoot "System32")
}

function Get-NativeProgramFiles64 {
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramW6432)) { return $env:ProgramW6432 }
    return $env:ProgramFiles
}

function Add-ToUserPath {
    param([string]$DirToAdd)
    if ([string]::IsNullOrWhiteSpace($DirToAdd) -or -not (Test-Path $DirToAdd)) { return }
    $norm = $DirToAdd.TrimEnd('\', '/')
    if (($env:PATH -split ';') -notcontains $norm) {
        $env:PATH = "$norm;$env:PATH"
    }
    try {
        $userPath = [Environment]::GetEnvironmentVariable("Path", "User")
        if ([string]::IsNullOrWhiteSpace($userPath)) {
            [Environment]::SetEnvironmentVariable("Path", $norm, "User")
        } elseif (($userPath -split ';' | ForEach-Object { $_.TrimEnd('\', '/') }) -notcontains $norm) {
            [Environment]::SetEnvironmentVariable("Path", "$userPath;$norm", "User")
        }
    } catch { }
}

function Invoke-FastDownload {
    param([string]$Url, [string]$OutFile)
    if (Test-Path $OutFile) { Remove-Item $OutFile -Force -ErrorAction SilentlyContinue }
    $curl = Join-Path (Get-NativeSystem32Dir) "curl.exe"
    if (Test-Path $curl) {
        $prevPref = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        & $curl -fSL --connect-timeout 20 --retry 3 -o $OutFile $Url 2>$null
        $code = $LASTEXITCODE
        $ErrorActionPreference = $prevPref
        if ($code -eq 0 -and (Test-Path $OutFile)) { return $true }
    }
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $OutFile
        return (Test-Path $OutFile)
    } catch {
        return $false
    }
}

function Install-ExeSilently {
    param([string]$FilePath, [string[]]$ArgumentList, [switch]$NeedsAdmin)
    if (-not (Test-Path $FilePath)) { return $false }
    $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    try {
        if ($NeedsAdmin -and -not $isAdmin) {
            $p = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -Verb RunAs -Wait -PassThru
        } else {
            $p = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -WindowStyle Hidden -Wait -PassThru
        }
        return ($p.ExitCode -eq 0 -or $p.ExitCode -eq 3010 -or $p.ExitCode -eq 1638)
    } catch {
        return $false
    }
}

function Test-VcRedistInstalled {
    $sys = Get-NativeSystem32Dir
    if (-not (Test-Path (Join-Path $sys "ucrtbase.dll"))) { return $false }
    if (-not (Test-Path (Join-Path $sys "vcruntime140.dll"))) { return $false }
    if ([Environment]::Is64BitOperatingSystem -and -not (Test-Path (Join-Path $sys "vcruntime140_1.dll"))) { return $false }
    return $true
}

function Test-DotNet8DesktopInstalled {
    $pf64 = Get-NativeProgramFiles64
    $roots = @(
        $env:DOTNET_ROOT,
        (if ($pf64) { Join-Path $pf64 "dotnet" } else { $null }),
        (if ($env:ProgramFiles) { Join-Path $env:ProgramFiles "dotnet" } else { $null }),
        (if ($env:USERPROFILE) { Join-Path $env:USERPROFILE ".dotnet" } else { $null })
    ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique
    foreach ($r in $roots) {
        $fx = Join-Path $r "shared\Microsoft.WindowsDesktop.App"
        if (Test-Path $fx) {
            $v8 = Get-ChildItem -Path $fx -Directory -Filter "8.*" -ErrorAction SilentlyContinue
            if ($v8) { return $true }
        }
    }
    return $false
}

function Find-DotNet8Sdk {
    $pf64 = Get-NativeProgramFiles64
    $cmdSrc = Get-Command dotnet -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue
    $candidates = @(
        $cmdSrc,
        (if ($pf64) { Join-Path $pf64 "dotnet\dotnet.exe" } else { $null }),
        (if ($env:ProgramFiles) { Join-Path $env:ProgramFiles "dotnet\dotnet.exe" } else { $null }),
        (if ($env:USERPROFILE) { Join-Path $env:USERPROFILE ".dotnet\dotnet.exe" } else { $null })
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -Unique

    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        foreach ($exe in $candidates) {
            $sdks = & $exe --list-sdks 2>$null
            if ($LASTEXITCODE -eq 0 -and ($sdks -match '^(8|9|[1-9][0-9])\.')) {
                return $exe
            }
        }
    } finally {
        $ErrorActionPreference = $prevPref
    }
    return $null
}

function Find-InnoSetup {
    $pf64 = Get-NativeProgramFiles64
    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidates += (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe")
    }
    if (-not [string]::IsNullOrWhiteSpace($pf64)) {
        $candidates += (Join-Path $pf64 "Inno Setup 6\ISCC.exe")
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates += (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    }
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $candidates += (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
    }
    foreach ($p in ($candidates | Select-Object -Unique)) {
        if ($p -and (Test-Path $p)) { return $p }
    }
    return $null
}

# 1. Runtime Prerequisites (VC++ 2015-2022 + .NET 8 Desktop Runtime)
if ($EnsureRuntime) {
    $arch = if ([Environment]::Is64BitOperatingSystem) { "x64" } else { "x86" }
    if (-not (Test-VcRedistInstalled)) {
        Write-Host "[RinKey] May moi thieu Visual C++ 2015-2022 Redistributable ($arch) -> Dang tu dong tai & cai ngam..." -ForegroundColor Cyan
        $vcTmp = Join-Path $env:TEMP "rinkey_vc_redist_$arch.exe"
        if (Invoke-FastDownload -Url "https://aka.ms/vs/17/release/vc_redist.$arch.exe" -OutFile $vcTmp) {
            Install-ExeSilently -FilePath $vcTmp -ArgumentList @("/install", "/quiet", "/norestart") -NeedsAdmin | Out-Null
            Remove-Item $vcTmp -Force -ErrorAction SilentlyContinue
        }
    }
    if (-not (Test-DotNet8DesktopInstalled)) {
        Write-Host "[RinKey] May moi chua co .NET 8.0 Desktop Runtime ($arch) -> Dang tu dong tai & cai ngam..." -ForegroundColor Cyan
        $dnTmp = Join-Path $env:TEMP "rinkey_windowsdesktop_runtime_8_$arch.exe"
        if (Invoke-FastDownload -Url "https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-$arch.exe" -OutFile $dnTmp) {
            Install-ExeSilently -FilePath $dnTmp -ArgumentList @("/install", "/quiet", "/norestart") -NeedsAdmin | Out-Null
            Remove-Item $dnTmp -Force -ErrorAction SilentlyContinue
        }
    }
}

# 2. .NET 8.0 SDK Auto-Provisioning (Zero-Admin support + DOTNET_ROOT persistence)
if ($EnsureDotNetSdk) {
    $sdkExe = Find-DotNet8Sdk
    if (-not $sdkExe) {
        Write-Host "[RinKey] May moi chua co .NET 8.0 SDK -> Dang tu dong tai & cai dat vao $env:USERPROFILE\.dotnet..." -ForegroundColor Cyan
        $installScript = Join-Path $env:TEMP "dotnet-install.ps1"
        $userDotnetDir = Join-Path $env:USERPROFILE ".dotnet"
        if (Invoke-FastDownload -Url "https://dot.net/v1/dotnet-install.ps1" -OutFile $installScript) {
            $prevPref = $ErrorActionPreference
            $ErrorActionPreference = "Continue"
            & powershell -NoProfile -ExecutionPolicy Bypass -File $installScript -Channel "8.0" -InstallDir $userDotnetDir
            $ErrorActionPreference = $prevPref
            Remove-Item $installScript -Force -ErrorAction SilentlyContinue
        } elseif (Get-Command winget -ErrorAction SilentlyContinue) {
            $prevPref = $ErrorActionPreference
            $ErrorActionPreference = "Continue"
            & winget install --id Microsoft.DotNet.SDK.8 -e --silent --accept-package-agreements --accept-source-agreements
            $ErrorActionPreference = $prevPref
        }
        $sdkExe = Find-DotNet8Sdk
    }
    if ($sdkExe) {
        $sdkRoot = Split-Path -Parent $sdkExe
        Add-ToUserPath -DirToAdd $sdkRoot
        if ($sdkRoot -ieq (Join-Path $env:USERPROFILE ".dotnet")) {
            $env:DOTNET_ROOT = $sdkRoot
            try { [Environment]::SetEnvironmentVariable("DOTNET_ROOT", $sdkRoot, "User") } catch { }
        }
        Write-Output "DOTNET_EXE=$sdkExe"
    }
}

# 3. Inno Setup 6 (ISCC.exe) Auto-Provisioning
if ($EnsureInnoSetup) {
    $iscc = Find-InnoSetup
    if (-not $iscc) {
        Write-Host "[RinKey] May moi chua co Inno Setup 6 -> Dang tu dong tai & cai dat ngam..." -ForegroundColor Cyan
        $isTmp = Join-Path $env:TEMP "rinkey_innosetup6.exe"
        if (Invoke-FastDownload -Url "https://jrsoftware.org/download.php/is.exe" -OutFile $isTmp) {
            Install-ExeSilently -FilePath $isTmp -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CURRENTUSER") | Out-Null
            Remove-Item $isTmp -Force -ErrorAction SilentlyContinue
        } elseif (Get-Command winget -ErrorAction SilentlyContinue) {
            $prevPref = $ErrorActionPreference
            $ErrorActionPreference = "Continue"
            & winget install --id JRSoftware.InnoSetup -e --silent --accept-package-agreements --accept-source-agreements
            $ErrorActionPreference = $prevPref
        }
        $iscc = Find-InnoSetup
    }
    if ($iscc) {
        Write-Output "ISCC_EXE=$iscc"
    }
}

# 4. C++ / CMake / MinGW-w64 g++ Auto-Provisioning (Fixes '[LOI] Khong tim thay CMake hoac MinGW-w64 g++!')
if ($EnsureCppToolchain) {
    $pf64 = Get-NativeProgramFiles64
    $toolRoot = Join-Path $env:USERPROFILE ".rinkey-toolchain"

    $cmakeBinCandidates = @(
        (if ($pf64) { Join-Path $pf64 "CMake\bin" } else { $null }),
        (Join-Path $toolRoot "cmake\bin")
    ) | Where-Object { $_ -and (Test-Path (Join-Path $_ "cmake.exe")) }
    foreach ($cb in $cmakeBinCandidates) { Add-ToUserPath -DirToAdd $cb }

    $mingwBinCandidates = @(
        (Join-Path $toolRoot "w64devkit\bin"),
        (Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages")
    )
    if (Test-Path (Join-Path $toolRoot "w64devkit\bin\g++.exe")) {
        Add-ToUserPath -DirToAdd (Join-Path $toolRoot "w64devkit\bin")
    }

    $hasCmake = [bool](Get-Command cmake -ErrorAction SilentlyContinue)
    $hasGpp = [bool](Get-Command g++ -ErrorAction SilentlyContinue) -or [bool](Get-Command cl -ErrorAction SilentlyContinue)

    if ((-not $hasCmake -or -not $hasGpp) -and (Get-Command winget -ErrorAction SilentlyContinue)) {
        $prevPref = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        if (-not $hasCmake) {
            Write-Host "[RinKey] May moi chua co CMake -> Dang tu dong cai dat Kitware.CMake qua winget..." -ForegroundColor Cyan
            & winget install --id Kitware.CMake -e --silent --accept-package-agreements --accept-source-agreements
            if ($pf64 -and (Test-Path (Join-Path $pf64 "CMake\bin\cmake.exe"))) {
                Add-ToUserPath -DirToAdd (Join-Path $pf64 "CMake\bin")
                $hasCmake = $true
            }
        }
        if (-not $hasGpp) {
            Write-Host "[RinKey] May moi chua co MinGW-w64 g++ -> Dang tu dong cai dat WinLibs MinGW-w64 qua winget..." -ForegroundColor Cyan
            & winget install --id BrechtSanders.WinLibs.POSIX.UCRT -e --silent --accept-package-agreements --accept-source-agreements
            $wgPkg = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages"
            if (Test-Path $wgPkg) {
                $foundGpp = Get-ChildItem -Path $wgPkg -Recurse -Filter "g++.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
                if ($foundGpp) {
                    Add-ToUserPath -DirToAdd $foundGpp.DirectoryName
                    $hasGpp = $true
                }
            }
        }
        $ErrorActionPreference = $prevPref
    }

    # Zero-Admin / No-WinGet Portable Fallbacks (works on fresh Win10 ISO / LTSC!)
    if (-not $hasCmake) {
        $portableCmakeBin = Join-Path $toolRoot "cmake\bin"
        if (-not (Test-Path (Join-Path $portableCmakeBin "cmake.exe"))) {
            Write-Host "[RinKey] Dang tai CMake Portable cho may moi (khong can winget / Admin)..." -ForegroundColor Cyan
            New-Item -ItemType Directory -Force -Path $toolRoot | Out-Null
            $cmZip = Join-Path $env:TEMP "cmake_portable.zip"
            if (Invoke-FastDownload -Url "https://github.com/Kitware/CMake/releases/download/v3.31.5/cmake-3.31.5-windows-x86_64.zip" -OutFile $cmZip) {
                Expand-Archive -Path $cmZip -DestinationPath $toolRoot -Force
                $extracted = Get-ChildItem -Path $toolRoot -Directory -Filter "cmake-*" | Select-Object -First 1
                if ($extracted) {
                    if (Test-Path (Join-Path $toolRoot "cmake")) { Remove-Item (Join-Path $toolRoot "cmake") -Recurse -Force }
                    Rename-Item -Path $extracted.FullName -NewName "cmake"
                }
                Remove-Item $cmZip -Force -ErrorAction SilentlyContinue
            }
        }
        if (Test-Path (Join-Path $portableCmakeBin "cmake.exe")) {
            Add-ToUserPath -DirToAdd $portableCmakeBin
        }
    }

    if (-not $hasGpp) {
        $portableMingwBin = Join-Path $toolRoot "w64devkit\bin"
        if (-not (Test-Path (Join-Path $portableMingwBin "g++.exe"))) {
            Write-Host "[RinKey] Dang tai MinGW-w64 g++ Portable (w64devkit) cho may moi (khong can winget / Admin)..." -ForegroundColor Cyan
            New-Item -ItemType Directory -Force -Path $toolRoot | Out-Null
            $mwZip = Join-Path $env:TEMP "w64devkit_portable.zip"
            if (Invoke-FastDownload -Url "https://github.com/skeeto/w64devkit/releases/download/v2.0.0/w64devkit-x64-2.0.0.zip" -OutFile $mwZip) {
                Expand-Archive -Path $mwZip -DestinationPath $toolRoot -Force
                Remove-Item $mwZip -Force -ErrorAction SilentlyContinue
            }
        }
        if (Test-Path (Join-Path $portableMingwBin "g++.exe")) {
            Add-ToUserPath -DirToAdd $portableMingwBin
        }
    }
}
