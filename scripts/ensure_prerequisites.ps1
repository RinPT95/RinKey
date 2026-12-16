# ============================================================================
# RinKey - Auto-check, download, and install missing prerequisites on fresh PCs
# Supported flags:
#   -EnsureRuntime      : Microsoft Visual C++ 2015-2022 Redistributable (x64/x86) + .NET 8 Desktop Runtime
#   -EnsureDotNetSdk    : .NET 8.0 SDK (dotnet-install.ps1 zero-Admin + DOTNET_ROOT & User PATH)
#   -EnsureInnoSetup    : Inno Setup 6 (ISCC.exe - silent CurrentUser install, no Admin needed)
#   -EnsureCppToolchain : CMake + MinGW-w64 g++ (with portable w64devkit fallback when winget is absent)
#   -VerifyOnly         : Parse/load functions and verify environment without downloading anything
# Copyright (C) Tien Pham
# ============================================================================
param(
    [switch]$EnsureRuntime,
    [switch]$EnsureDotNetSdk,
    [switch]$EnsureInnoSetup,
    [switch]$EnsureCppToolchain,
    [switch]$VerifyOnly
)

$ErrorActionPreference = "Stop"
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
} catch {
    try { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 } catch { }
}

function Get-SafeTempDir {
    if (-not [string]::IsNullOrWhiteSpace($env:TEMP)) { return $env:TEMP }
    if (-not [string]::IsNullOrWhiteSpace($env:TMP)) { return $env:TMP }
    return [System.IO.Path]::GetTempPath()
}

function Get-SafeUserProfileDir {
    if (-not [string]::IsNullOrWhiteSpace($env:USERPROFILE)) { return $env:USERPROFILE }
    $p = [Environment]::GetFolderPath([Environment+SpecialFolder]::UserProfile)
    if (-not [string]::IsNullOrWhiteSpace($p)) { return $p }
    return (Get-SafeTempDir)
}

function Get-SafeLocalAppDataDir {
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) { return $env:LOCALAPPDATA }
    $p = [Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)
    if (-not [string]::IsNullOrWhiteSpace($p)) { return $p }
    return ""
}

function Get-NativeSystem32Dir {
    if ([string]::IsNullOrWhiteSpace($env:SystemRoot)) { return "" }
    if ([Environment]::Is64BitOperatingSystem -and -not [Environment]::Is64BitProcess) {
        $sysnative = Join-Path $env:SystemRoot "Sysnative"
        if (Test-Path $sysnative) { return $sysnative }
    }
    return (Join-Path $env:SystemRoot "System32")
}

function Get-NativePowerShellExe {
    $sys = Get-NativeSystem32Dir
    if (-not [string]::IsNullOrWhiteSpace($sys)) {
        $psExe = Join-Path $sys "WindowsPowerShell\v1.0\powershell.exe"
        if (Test-Path $psExe) { return $psExe }
    }
    return "powershell.exe"
}

function Get-NativeProgramFiles64 {
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramW6432)) { return $env:ProgramW6432 }
    return $env:ProgramFiles
}

function Add-ToUserPath {
    param([string]$DirToAdd)
    if ([string]::IsNullOrWhiteSpace($DirToAdd) -or -not (Test-Path $DirToAdd)) { return }
    $norm = $DirToAdd.TrimEnd('\', '/')
    $curPath = if ($null -ne $env:PATH) { $env:PATH } else { "" }
    if (($curPath -split ';') -notcontains $norm) {
        $env:PATH = "$norm;$curPath"
    }
    try {
        $userPath = [Environment]::GetEnvironmentVariable("Path", "User")
        if ([string]::IsNullOrWhiteSpace($userPath)) {
            [Environment]::SetEnvironmentVariable("Path", $norm, "User")
        } else {
            $parts = @()
            foreach ($item in ($userPath -split ';')) {
                if (-not [string]::IsNullOrWhiteSpace($item)) {
                    $parts += $item.TrimEnd('\', '/')
                }
            }
            if ($parts -notcontains $norm) {
                [Environment]::SetEnvironmentVariable("Path", "$userPath;$norm", "User")
            }
        }
    } catch { }
}

function Test-NonEmptyFile {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path $Path)) { return $false }
    try {
        $fi = Get-Item -Path $Path -ErrorAction Stop
        return ($fi.Length -gt 0)
    } catch {
        return $false
    }
}

function Invoke-FastDownload {
    param([string]$Url, [string]$OutFile)
    if (Test-Path $OutFile) { Remove-Item $OutFile -Force -ErrorAction SilentlyContinue }
    $sys = Get-NativeSystem32Dir
    if (-not [string]::IsNullOrWhiteSpace($sys)) {
        $curl = Join-Path $sys "curl.exe"
        if (Test-Path $curl) {
            $prevPref = $ErrorActionPreference
            $ErrorActionPreference = "Continue"
            $code = 1
            try {
                & $curl -fSL --connect-timeout 15 --max-time 300 --retry 2 -o $OutFile $Url 2>$null
                $code = $LASTEXITCODE
            } catch {
                $code = 1
            } finally {
                $ErrorActionPreference = $prevPref
            }
            if ($code -eq 0 -and (Test-NonEmptyFile -Path $OutFile)) { return $true }
            if (Test-Path $OutFile) { Remove-Item $OutFile -Force -ErrorAction SilentlyContinue }
        }
    }
    $prevProg = $ProgressPreference
    try {
        $ProgressPreference = "SilentlyContinue"
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 120 -Uri $Url -OutFile $OutFile
        return (Test-NonEmptyFile -Path $OutFile)
    } catch {
        if (Test-Path $OutFile) { Remove-Item $OutFile -Force -ErrorAction SilentlyContinue }
        return $false
    } finally {
        $ProgressPreference = $prevProg
    }
}

function Invoke-WinGetSilent {
    param([string]$PackageId)
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) { return $false }
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $ok = $false
    try {
        & winget install --id $PackageId -e --silent --accept-package-agreements --accept-source-agreements
        $ok = ($LASTEXITCODE -eq 0)
    } catch {
        $ok = $false
    } finally {
        $ErrorActionPreference = $prevPref
    }
    return $ok
}

function Install-ExeSilently {
    param([string]$FilePath, [string[]]$ArgumentList, [switch]$NeedsAdmin)
    if (-not (Test-NonEmptyFile -Path $FilePath)) { return $false }
    $isAdmin = $false
    try {
        $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
        $isAdmin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    } catch {
        $isAdmin = $false
    }
    try {
        if ($NeedsAdmin -and -not $isAdmin) {
            $p = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -Verb RunAs -Wait -PassThru
        } else {
            $p = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -WindowStyle Hidden -Wait -PassThru
        }
        if ($null -eq $p) { return $false }
        return ($p.ExitCode -eq 0 -or $p.ExitCode -eq 3010 -or $p.ExitCode -eq 1638)
    } catch {
        return $false
    }
}

function Test-VcRedistInstalled {
    $sys = Get-NativeSystem32Dir
    if ([string]::IsNullOrWhiteSpace($sys)) { return $false }
    if (-not (Test-Path (Join-Path $sys "ucrtbase.dll"))) { return $false }
    if (-not (Test-Path (Join-Path $sys "vcruntime140.dll"))) { return $false }
    if ([Environment]::Is64BitOperatingSystem -and -not (Test-Path (Join-Path $sys "vcruntime140_1.dll"))) { return $false }
    return $true
}

function Test-DotNet8DesktopInstalled {
    $pf64 = Get-NativeProgramFiles64
    $userDir = Get-SafeUserProfileDir
    $roots = @()
    if (-not [string]::IsNullOrWhiteSpace($env:DOTNET_ROOT)) {
        $roots += $env:DOTNET_ROOT
    }
    if (-not [string]::IsNullOrWhiteSpace($pf64)) {
        $roots += (Join-Path $pf64 "dotnet")
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $roots += (Join-Path $env:ProgramFiles "dotnet")
    }
    if (-not [string]::IsNullOrWhiteSpace($userDir)) {
        $roots += (Join-Path $userDir ".dotnet")
    }
    $uniqueRoots = $roots | Select-Object -Unique
    foreach ($r in $uniqueRoots) {
        if ([string]::IsNullOrWhiteSpace($r)) { continue }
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
    $userDir = Get-SafeUserProfileDir
    $rawCandidates = @()
    $cmdInfo = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($null -ne $cmdInfo -and -not [string]::IsNullOrWhiteSpace($cmdInfo.Source)) {
        $rawCandidates += $cmdInfo.Source
    }
    if (-not [string]::IsNullOrWhiteSpace($env:DOTNET_ROOT)) {
        $rawCandidates += (Join-Path $env:DOTNET_ROOT "dotnet.exe")
    }
    if (-not [string]::IsNullOrWhiteSpace($pf64)) {
        $rawCandidates += (Join-Path $pf64 "dotnet\dotnet.exe")
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $rawCandidates += (Join-Path $env:ProgramFiles "dotnet\dotnet.exe")
    }
    if (-not [string]::IsNullOrWhiteSpace($userDir)) {
        $rawCandidates += (Join-Path $userDir ".dotnet\dotnet.exe")
    }

    $candidates = @()
    foreach ($c in ($rawCandidates | Select-Object -Unique)) {
        if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) {
            $candidates += $c
        }
    }

    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        foreach ($exe in $candidates) {
            try {
                $sdks = & $exe --list-sdks 2>$null
                if ($LASTEXITCODE -eq 0 -and ($sdks -match '^(8|9|[1-9][0-9])\.')) {
                    return $exe
                }
            } catch {
                continue
            }
        }
    } finally {
        $ErrorActionPreference = $prevPref
    }
    return $null
}

function Find-InnoSetup {
    $pf64 = Get-NativeProgramFiles64
    $localApp = Get-SafeLocalAppDataDir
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
    if (-not [string]::IsNullOrWhiteSpace($localApp)) {
        $candidates += (Join-Path $localApp "Programs\Inno Setup 6\ISCC.exe")
    }
    foreach ($p in ($candidates | Select-Object -Unique)) {
        if (-not [string]::IsNullOrWhiteSpace($p) -and (Test-Path $p)) { return $p }
    }
    return $null
}

if ($VerifyOnly) {
    $vcOk = Test-VcRedistInstalled
    $dnOk = Test-DotNet8DesktopInstalled
    $sdkFound = Find-DotNet8Sdk
    $isccFound = Find-InnoSetup
    Write-Output "VERIFY_OK vc=$vcOk dotnet8_desktop=$dnOk sdk=$($null -ne $sdkFound) iscc=$($null -ne $isccFound)"
    exit 0
}

$tempDir = Get-SafeTempDir
$userProfileDir = Get-SafeUserProfileDir
$localAppDataDir = Get-SafeLocalAppDataDir
$allSucceeded = $true

# 1. Runtime Prerequisites (VC++ 2015-2022 + .NET 8 Desktop Runtime)
if ($EnsureRuntime) {
    $arch = "x86"
    if ([Environment]::Is64BitOperatingSystem) { $arch = "x64" }

    if (-not (Test-VcRedistInstalled)) {
        Write-Host "[RinKey] May moi thieu Visual C++ 2015-2022 Redistributable ($arch) -> Dang tu dong tai & cai ngam..." -ForegroundColor Cyan
        $vcTmp = Join-Path $tempDir "rinkey_vc_redist_$arch.exe"
        if (Invoke-FastDownload -Url "https://aka.ms/vs/17/release/vc_redist.$arch.exe" -OutFile $vcTmp) {
            Install-ExeSilently -FilePath $vcTmp -ArgumentList @("/install", "/quiet", "/norestart") -NeedsAdmin | Out-Null
            Remove-Item $vcTmp -Force -ErrorAction SilentlyContinue
        }
        if (-not (Test-VcRedistInstalled)) { $allSucceeded = $false }
    }
    if (-not (Test-DotNet8DesktopInstalled)) {
        Write-Host "[RinKey] May moi chua co .NET 8.0 Desktop Runtime ($arch) -> Dang tu dong tai & cai ngam..." -ForegroundColor Cyan
        $dnTmp = Join-Path $tempDir "rinkey_windowsdesktop_runtime_8_$arch.exe"
        if (Invoke-FastDownload -Url "https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-$arch.exe" -OutFile $dnTmp) {
            Install-ExeSilently -FilePath $dnTmp -ArgumentList @("/install", "/quiet", "/norestart") -NeedsAdmin | Out-Null
            Remove-Item $dnTmp -Force -ErrorAction SilentlyContinue
        }
        if (-not (Test-DotNet8DesktopInstalled)) { $allSucceeded = $false }
    }
}

# 2. .NET 8.0 SDK Auto-Provisioning (Zero-Admin support + DOTNET_ROOT persistence)
if ($EnsureDotNetSdk) {
    $sdkExe = Find-DotNet8Sdk
    if (-not $sdkExe) {
        $userDotnetDir = Join-Path $userProfileDir ".dotnet"
        Write-Host "[RinKey] May moi chua co .NET 8.0 SDK -> Dang tu dong tai & cai dat vao $userDotnetDir..." -ForegroundColor Cyan
        $installScript = Join-Path $tempDir "dotnet-install.ps1"
        if (Invoke-FastDownload -Url "https://dot.net/v1/dotnet-install.ps1" -OutFile $installScript) {
            $prevPref = $ErrorActionPreference
            $ErrorActionPreference = "Continue"
            try {
                $psExe = Get-NativePowerShellExe
                & $psExe -NoProfile -ExecutionPolicy Bypass -File $installScript -Channel "8.0" -InstallDir $userDotnetDir
            } catch {
                # Fall through to winget fallback
            } finally {
                $ErrorActionPreference = $prevPref
                Remove-Item $installScript -Force -ErrorAction SilentlyContinue
            }
        }
        $sdkExe = Find-DotNet8Sdk
        if (-not $sdkExe) {
            Invoke-WinGetSilent -PackageId "Microsoft.DotNet.SDK.8" | Out-Null
            $sdkExe = Find-DotNet8Sdk
        }
    }
    if ($sdkExe) {
        $sdkRoot = Split-Path -Parent $sdkExe
        Add-ToUserPath -DirToAdd $sdkRoot
        if ($sdkRoot -ieq (Join-Path $userProfileDir ".dotnet")) {
            $env:DOTNET_ROOT = $sdkRoot
            try { [Environment]::SetEnvironmentVariable("DOTNET_ROOT", $sdkRoot, "User") } catch { }
        }
        Write-Output "DOTNET_EXE=$sdkExe"
    } else {
        $allSucceeded = $false
    }
}

# 3. Inno Setup 6 (ISCC.exe) Auto-Provisioning
if ($EnsureInnoSetup) {
    $iscc = Find-InnoSetup
    if (-not $iscc) {
        Write-Host "[RinKey] May moi chua co Inno Setup 6 -> Dang tu dong tai & cai dat ngam..." -ForegroundColor Cyan
        $isTmp = Join-Path $tempDir "rinkey_innosetup6.exe"
        if (Invoke-FastDownload -Url "https://jrsoftware.org/download.php/is.exe" -OutFile $isTmp) {
            Install-ExeSilently -FilePath $isTmp -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CURRENTUSER") | Out-Null
            Remove-Item $isTmp -Force -ErrorAction SilentlyContinue
        }
        $iscc = Find-InnoSetup
        if (-not $iscc) {
            Invoke-WinGetSilent -PackageId "JRSoftware.InnoSetup" | Out-Null
            $iscc = Find-InnoSetup
        }
    }
    if ($iscc) {
        Write-Output "ISCC_EXE=$iscc"
    } else {
        $allSucceeded = $false
    }
}

# 4. C++ / CMake / MinGW-w64 g++ Auto-Provisioning
if ($EnsureCppToolchain) {
    $pf64 = Get-NativeProgramFiles64
    $toolRoot = Join-Path $userProfileDir ".rinkey-toolchain"

    $cmakeDirs = @()
    if (-not [string]::IsNullOrWhiteSpace($pf64)) {
        $cmakeDirs += (Join-Path $pf64 "CMake\bin")
    }
    $cmakeDirs += (Join-Path $toolRoot "cmake\bin")
    foreach ($cb in ($cmakeDirs | Select-Object -Unique)) {
        if (-not [string]::IsNullOrWhiteSpace($cb) -and (Test-Path (Join-Path $cb "cmake.exe"))) {
            Add-ToUserPath -DirToAdd $cb
        }
    }

    $portableMingwDir = Join-Path $toolRoot "w64devkit\bin"
    if (Test-Path (Join-Path $portableMingwDir "g++.exe")) {
        Add-ToUserPath -DirToAdd $portableMingwDir
    }
    if (-not [string]::IsNullOrWhiteSpace($localAppDataDir)) {
        $wgPkgExisting = Join-Path $localAppDataDir "Microsoft\WinGet\Packages"
        if (Test-Path $wgPkgExisting) {
            $existingGpp = Get-ChildItem -Path $wgPkgExisting -Recurse -Filter "g++.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($existingGpp) {
                Add-ToUserPath -DirToAdd $existingGpp.DirectoryName
            }
        }
    }

    $hasCmake = [bool](Get-Command cmake -ErrorAction SilentlyContinue)
    $hasGpp = [bool](Get-Command g++ -ErrorAction SilentlyContinue) -or [bool](Get-Command cl -ErrorAction SilentlyContinue)

    if (-not $hasCmake) {
        Write-Host "[RinKey] May moi chua co CMake -> Dang tu dong cai dat Kitware.CMake qua winget..." -ForegroundColor Cyan
        if (Invoke-WinGetSilent -PackageId "Kitware.CMake") {
            if (-not [string]::IsNullOrWhiteSpace($pf64) -and (Test-Path (Join-Path $pf64 "CMake\bin\cmake.exe"))) {
                Add-ToUserPath -DirToAdd (Join-Path $pf64 "CMake\bin")
                $hasCmake = $true
            }
        }
    }
    if (-not $hasGpp) {
        Write-Host "[RinKey] May moi chua co MinGW-w64 g++ -> Dang tu dong cai dat WinLibs MinGW-w64 qua winget..." -ForegroundColor Cyan
        if (Invoke-WinGetSilent -PackageId "BrechtSanders.WinLibs.POSIX.UCRT") {
            if (-not [string]::IsNullOrWhiteSpace($localAppDataDir)) {
                $wgPkg = Join-Path $localAppDataDir "Microsoft\WinGet\Packages"
                if (Test-Path $wgPkg) {
                    $foundGpp = Get-ChildItem -Path $wgPkg -Recurse -Filter "g++.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
                    if ($foundGpp) {
                        Add-ToUserPath -DirToAdd $foundGpp.DirectoryName
                        $hasGpp = $true
                    }
                }
            }
        }
    }

    # Zero-Admin / No-WinGet Portable Fallbacks (works on fresh Win10 ISO / LTSC)
    $is64 = [Environment]::Is64BitOperatingSystem
    if (-not $hasCmake) {
        $portableCmakeBin = Join-Path $toolRoot "cmake\bin"
        if (-not (Test-Path (Join-Path $portableCmakeBin "cmake.exe"))) {
            Write-Host "[RinKey] Dang tai CMake Portable cho may moi (khong can winget / Admin)..." -ForegroundColor Cyan
            New-Item -ItemType Directory -Force -Path $toolRoot | Out-Null
            $cmZip = Join-Path $tempDir "cmake_portable.zip"
            $cmArch = if ($is64) { "windows-x86_64" } else { "windows-i386" }
            if (Invoke-FastDownload -Url "https://github.com/Kitware/CMake/releases/download/v3.31.5/cmake-3.31.5-$cmArch.zip" -OutFile $cmZip) {
                try {
                    Expand-Archive -Path $cmZip -DestinationPath $toolRoot -Force
                    $extracted = Get-ChildItem -Path $toolRoot -Directory -Filter "cmake-*" | Select-Object -First 1
                    if ($extracted) {
                        $cmakeDest = Join-Path $toolRoot "cmake"
                        if (Test-Path $cmakeDest) { Remove-Item $cmakeDest -Recurse -Force }
                        Rename-Item -Path $extracted.FullName -NewName "cmake"
                    }
                } catch {
                    # Corrupt archive; handled below by final status check
                } finally {
                    Remove-Item $cmZip -Force -ErrorAction SilentlyContinue
                }
            }
        }
        if (Test-Path (Join-Path $portableCmakeBin "cmake.exe")) {
            Add-ToUserPath -DirToAdd $portableCmakeBin
            $hasCmake = $true
        }
    }

    if (-not $hasGpp) {
        if (-not (Test-Path (Join-Path $portableMingwDir "g++.exe"))) {
            Write-Host "[RinKey] Dang tai MinGW-w64 g++ Portable (w64devkit) cho may moi (khong can winget / Admin)..." -ForegroundColor Cyan
            New-Item -ItemType Directory -Force -Path $toolRoot | Out-Null
            $mwZip = Join-Path $tempDir "w64devkit_portable.zip"
            $mwArch = if ($is64) { "x64" } else { "i686" }
            if (Invoke-FastDownload -Url "https://github.com/skeeto/w64devkit/releases/download/v2.0.0/w64devkit-$mwArch-2.0.0.zip" -OutFile $mwZip) {
                try {
                    Expand-Archive -Path $mwZip -DestinationPath $toolRoot -Force
                } catch {
                    # Corrupt archive; handled below by final status check
                } finally {
                    Remove-Item $mwZip -Force -ErrorAction SilentlyContinue
                }
            }
        }
        if (Test-Path (Join-Path $portableMingwDir "g++.exe")) {
            Add-ToUserPath -DirToAdd $portableMingwDir
            $hasGpp = $true
        }
    }

    if (-not $hasCmake -or -not $hasGpp) {
        $allSucceeded = $false
    }
}

if (-not $allSucceeded) {
    exit 1
}
exit 0
