param(
    [ValidateSet("keep", "patch", "minor", "major", "set")]
    [string]$Mode = "keep",
    [string]$CustomVersion = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$VersionFile = Join-Path $RepoRoot "VERSION"
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$Utf8WithBom = New-Object System.Text.UTF8Encoding($true)
$MiddleDot = [char]0x00B7

if (-not (Test-Path $VersionFile)) {
    [System.IO.File]::WriteAllText($VersionFile, "2.8.6`n", $Utf8NoBom)
}

$current = (Get-Content $VersionFile -Raw).Trim()
if ($current -notmatch '^(\d+)\.(\d+)\.(\d+)$') {
    throw "Invalid VERSION format '$current'. Expected X.Y.Z"
}

[int]$maj = $Matches[1]
[int]$min = $Matches[2]
[int]$pat = $Matches[3]

switch ($Mode) {
    "patch" { $pat += 1; $newVer = "$maj.$min.$pat" }
    "minor" { $min += 1; $pat = 0; $newVer = "$maj.$min.$pat" }
    "major" { $maj += 1; $min = 0; $pat = 0; $newVer = "$maj.$min.$pat" }
    "set"   {
        if ($CustomVersion -notmatch '^(\d+)\.(\d+)\.(\d+)$') { throw "CustomVersion must be X.Y.Z" }
        [int]$maj = $Matches[1]
        [int]$min = $Matches[2]
        [int]$pat = $Matches[3]
        $newVer = $CustomVersion
    }
    default { $newVer = $current }
}

$commaVer = "$maj,$min,$pat,0"
$todayDisplay = [System.DateTime]::UtcNow.AddHours(7).ToString("MMM dd yyyy", [System.Globalization.CultureInfo]::InvariantCulture)
$todayVN = [System.DateTime]::UtcNow.AddHours(7).ToString("dd/MM/yyyy")

function Save-TextWithEncoding {
    param([string]$Path, [string]$Text, [System.Text.Encoding]$Encoding, [switch]$ForceCrLf)
    if ($ForceCrLf) {
        $Text = $Text.Replace("`r`n", "`n").Replace("`r", "`n").Replace("`n", "`r`n")
    }
    [System.IO.File]::WriteAllText($Path, $Text, $Encoding)
}

# 1. Update root VERSION (Single Source of Truth)
Save-TextWithEncoding -Path $VersionFile -Text "$newVer`n" -Encoding $Utf8NoBom

# 2. Sync macos/Info.plist, macos/build_macos.sh, macos/Sources/SystemMacService.swift
$plistPath = Join-Path $RepoRoot "macos/Info.plist"
if (Test-Path $plistPath) {
    $plist = [System.IO.File]::ReadAllText($plistPath, [System.Text.Encoding]::UTF8)
    $plist = [regex]::Replace($plist, '(<key>CFBundleShortVersionString</key>\s*<string>)[^<]+(</string>)', "`${1}$newVer`${2}")
    $plist = [regex]::Replace($plist, '(<key>CFBundleVersion</key>\s*<string>)[^<]+(</string>)', "`${1}$newVer`${2}")
    $plist = [regex]::Replace($plist, '(<key>RinBuildDate</key>\s*<string>)[^<]+(</string>)', "`${1}$todayDisplay`${2}")
    Save-TextWithEncoding -Path $plistPath -Text $plist -Encoding $Utf8NoBom
}

$macBuildPath = Join-Path $RepoRoot "macos/build_macos.sh"
if (Test-Path $macBuildPath) {
    $mb = [System.IO.File]::ReadAllText($macBuildPath, [System.Text.Encoding]::UTF8)
    $mb = [regex]::Replace($mb, '(?m)^(\s*VERSION=")\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    Save-TextWithEncoding -Path $macBuildPath -Text $mb -Encoding $Utf8NoBom
}

$macSvcPath = Join-Path $RepoRoot "macos/Sources/SystemMacService.swift"
if (Test-Path $macSvcPath) {
    $ms = [System.IO.File]::ReadAllText($macSvcPath, [System.Text.Encoding]::UTF8)
    $ms = [regex]::Replace($ms, '(\?\?\s+")\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    Save-TextWithEncoding -Path $macSvcPath -Text $ms -Encoding $Utf8NoBom
}

# 3. Sync README.md release filenames and headers
$readmePath = Join-Path $RepoRoot "README.md"
if (Test-Path $readmePath) {
    $rm = [System.IO.File]::ReadAllText($readmePath, [System.Text.Encoding]::UTF8)
    $rm = [regex]::Replace($rm, 'RinKey_Setup_\d+\.\d+\.\d+\.exe', "RinKey_Setup_$newVer.exe")
    $rm = [regex]::Replace($rm, 'RinKey_Setup_\d+\.\d+\.\d+_x86\.exe', "RinKey_Setup_${newVer}_x86.exe")
    $rm = [regex]::Replace($rm, 'RinKey_Portable_\d+\.\d+\.\d+_win-x64\.zip', "RinKey_Portable_${newVer}_win-x64.zip")
    $rm = [regex]::Replace($rm, 'RinKey_Portable_\d+\.\d+\.\d+_win-x86\.zip', "RinKey_Portable_${newVer}_win-x86.zip")
    $rm = [regex]::Replace($rm, 'RinKey_macOS_Universal_\d+\.\d+\.\d+\.dmg', "RinKey_macOS_Universal_$newVer.dmg")
    $rm = [regex]::Replace($rm, 'RinKey_macOS_Universal_\d+\.\d+\.\d+\.zip', "RinKey_macOS_Universal_$newVer.zip")
    $rm = [regex]::Replace($rm, 'build_macos\.sh \d+\.\d+\.\d+', "build_macos.sh $newVer")
    Save-TextWithEncoding -Path $readmePath -Text $rm -Encoding $Utf8NoBom
}

# 4. Sync src/RinKey/RinKey.csproj and src/RinKey/app.manifest
$csprojPath = Join-Path $RepoRoot "src/RinKey/RinKey.csproj"
if (Test-Path $csprojPath) {
    $cs = [System.IO.File]::ReadAllText($csprojPath, [System.Text.Encoding]::UTF8)
    $cs = [regex]::Replace($cs, '(<Version Condition="\x27\$\(Version\)\x27 == \x27\x27">)\d+\.\d+\.\d+(</Version>)', "`${1}$newVer`${2}")
    Save-TextWithEncoding -Path $csprojPath -Text $cs -Encoding $Utf8NoBom
}

$appManPath = Join-Path $RepoRoot "src/RinKey/app.manifest"
if (Test-Path $appManPath) {
    $am = [System.IO.File]::ReadAllText($appManPath, [System.Text.Encoding]::UTF8)
    $am = [regex]::Replace($am, '(<assemblyIdentity version=")\d+\.\d+\.\d+\.0(" name="RinKey\.app"/>)', "`${1}$newVer.0`${2}")
    Save-TextWithEncoding -Path $appManPath -Text $am -Encoding $Utf8NoBom
}

# 5. Sync ONLY active header/latest stage controls in WPF XAML (NEVER touch historical v1.0.0..v2.7.0 rows)
$mwPath = Join-Path $RepoRoot "src/RinKey/UI/MainWindow.xaml"
if (Test-Path $mwPath) {
    $mw = [System.IO.File]::ReadAllText($mwPath, [System.Text.Encoding]::UTF8)
    $dotEsc = [regex]::Escape($MiddleDot)
    $mw = [regex]::Replace($mw, "(x64 $dotEsc )\d+\.\d+\.\d+( $dotEsc [A-Za-z]{3} \d{2} \d{4})", "`${1}$newVer $MiddleDot $todayDisplay")
    $mw = [regex]::Replace($mw, "(x:Name=""TxtTitleSubtitle"" Text=""\s*x64 $dotEsc )\d+\.\d+\.\d+("")", "`${1}$newVer`${2}")
    $mw = [regex]::Replace($mw, "(x:Name=""TxtUpdateStatus"" Text=""[^""]*x64 $dotEsc )\d+\.\d+\.\d+("")", "`${1}$newVer`${2}")
    $mw = [regex]::Replace($mw, "(x:Name=""TxtAboutSubtitle"" Text=""x64 $dotEsc )\d+\.\d+\.\d+( $dotEsc )", "`${1}$newVer`${2}")
    $mw = [regex]::Replace($mw, '(x:Name="TxtAboutBadge" Text="v)\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    $mw = [regex]::Replace($mw, '(x:Name="TxtLatestStageVersion" Text="v)\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    $mw = [regex]::Replace($mw, '(x:Name="TxtLatestStageDate"[^>]*Text=")\d{2}/\d{2}/\d{4}(")', "`${1}$todayVN`${2}")
    Save-TextWithEncoding -Path $mwPath -Text $mw -Encoding $Utf8NoBom
}

$tpPath = Join-Path $RepoRoot "src/RinKey/UI/TrayPopupWindow.xaml"
if (Test-Path $tpPath) {
    $tp = [System.IO.File]::ReadAllText($tpPath, [System.Text.Encoding]::UTF8)
    $tp = [regex]::Replace($tp, '(x:Name="TxtPopupVersion" Text="v)\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    Save-TextWithEncoding -Path $tpPath -Text $tp -Encoding $Utf8NoBom
}

$tcPath = Join-Path $RepoRoot "src/RinKey/UI/TrayContextMenuWindow.xaml"
if (Test-Path $tcPath) {
    $tc = [System.IO.File]::ReadAllText($tcPath, [System.Text.Encoding]::UTF8)
    $tc = [regex]::Replace($tc, '(x:Name="TxtCtxHeader" Text="RinKey v)\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    Save-TextWithEncoding -Path $tcPath -Text $tc -Encoding $Utf8NoBom
}

# 6. Sync Native Win32 Bootstrapper version metadata
$verHdrPath = Join-Path $RepoRoot "src/Bootstrapper/RinKeyVersion.h"
if (Test-Path $verHdrPath) {
    $vh = [System.IO.File]::ReadAllText($verHdrPath, [System.Text.Encoding]::UTF8)
    $vh = [regex]::Replace($vh, '(RINKEY_VERSION_WSTR\s+L")\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    Save-TextWithEncoding -Path $verHdrPath -Text $vh -Encoding $Utf8NoBom
}

$rcPath = Join-Path $RepoRoot "src/Bootstrapper/RinKeyPortableBootstrapper.rc"
if (Test-Path $rcPath) {
    $rc = [System.IO.File]::ReadAllText($rcPath, [System.Text.Encoding]::UTF8)
    $rc = [regex]::Replace($rc, '(FILEVERSION\s+)\d+,\d+,\d+,\d+', "`${1}$commaVer")
    $rc = [regex]::Replace($rc, '(PRODUCTVERSION\s+)\d+,\d+,\d+,\d+', "`${1}$commaVer")
    $rc = [regex]::Replace($rc, '(VALUE "FileVersion",\s+")\d+\.\d+\.\d+\.0(\\0")', "`${1}$newVer.0`${2}")
    $rc = [regex]::Replace($rc, '(VALUE "ProductVersion",\s+")\d+\.\d+\.\d+(\\0")', "`${1}$newVer`${2}")
    $rc = [regex]::Replace($rc, 'RinKey_Portable_\d+\.\d+\.\d+\.exe', "RinKey_Portable_$newVer.exe")
    Save-TextWithEncoding -Path $rcPath -Text $rc -Encoding $Utf8NoBom
}

$bmPath = Join-Path $RepoRoot "src/Bootstrapper/bootstrapper.manifest"
if (Test-Path $bmPath) {
    $bm = [System.IO.File]::ReadAllText($bmPath, [System.Text.Encoding]::UTF8)
    $bm = [regex]::Replace($bm, '(assemblyIdentity version=")\d+\.\d+\.\d+\.0(")', "`${1}$newVer.0`${2}")
    Save-TextWithEncoding -Path $bmPath -Text $bm -Encoding $Utf8NoBom
}

# 7. Sync installer/RinKey_Setup.iss fallback version (MUST preserve UTF-8 BOM + CRLF)
$issPath = Join-Path $RepoRoot "installer/RinKey_Setup.iss"
if (Test-Path $issPath) {
    $iss = [System.IO.File]::ReadAllText($issPath, [System.Text.Encoding]::UTF8)
    $iss = [regex]::Replace($iss, '(#define MyAppVersion ")\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    Save-TextWithEncoding -Path $issPath -Text $iss -Encoding $Utf8WithBom -ForceCrLf
}

# 8. Sync Windows .bat fallback version constants (MUST preserve pure ASCII + CRLF)
$batTargets = @(
    "build_portable.bat",
    "build_installer.bat",
    "build_all.bat",
    "RUN_TEST_1CLICK.bat",
    "PUSH_TO_GITHUB_1CLICK.bat",
    "scripts/push_to_github.bat"
)
foreach ($relBat in $batTargets) {
    $bp = Join-Path $RepoRoot $relBat
    if (Test-Path $bp) {
        $bt = [System.IO.File]::ReadAllText($bp, [System.Text.Encoding]::UTF8)
        $bt = [regex]::Replace($bt, '(set "(?:APP_VER|CUR_VER)=)\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
        Save-TextWithEncoding -Path $bp -Text $bt -Encoding $Utf8NoBom -ForceCrLf
    }
}

Write-Output $newVer
