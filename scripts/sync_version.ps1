param(
    [ValidateSet("keep", "patch", "minor", "major", "set")]
    [string]$Mode = "keep",
    [string]$CustomVersion = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$VersionFile = Join-Path $RepoRoot "VERSION"

if (-not (Test-Path $VersionFile)) {
    [System.IO.File]::WriteAllText($VersionFile, "2.8.4`n", [System.Text.UTF8Encoding]::new($false))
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
        if ($CustomVersion -notmatch '^\d+\.\d+\.\d+$') { throw "CustomVersion must be X.Y.Z" }
        $newVer = $CustomVersion
    }
    default { $newVer = $current }
}

$todayDisplay = [System.DateTime]::UtcNow.AddHours(7).ToString("MMM dd yyyy", [System.Globalization.CultureInfo]::InvariantCulture)
$todayVN = [System.DateTime]::UtcNow.AddHours(7).ToString("dd/MM/yyyy")

# 1. Update root VERSION (Single Source of Truth!)
[System.IO.File]::WriteAllText($VersionFile, "$newVer`n", [System.Text.UTF8Encoding]::new($false))

# 2. Sync macos/Info.plist
$plistPath = Join-Path $RepoRoot "macos/Info.plist"
if (Test-Path $plistPath) {
    $plist = [System.IO.File]::ReadAllText($plistPath, [System.Text.Encoding]::UTF8)
    $plist = [regex]::Replace($plist, '(<key>CFBundleShortVersionString</key>\s*<string>)[^<]+(</string>)', "`${1}$newVer`${2}")
    $plist = [regex]::Replace($plist, '(<key>CFBundleVersion</key>\s*<string>)[^<]+(</string>)', "`${1}$newVer`${2}")
    $plist = [regex]::Replace($plist, '(<key>RinBuildDate</key>\s*<string>)[^<]+(</string>)', "`${1}$todayDisplay`${2}")
    [System.IO.File]::WriteAllText($plistPath, $plist, [System.Text.UTF8Encoding]::new($false))
}

# 3. Sync README.md release filenames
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
    [System.IO.File]::WriteAllText($readmePath, $rm, [System.Text.UTF8Encoding]::new($false))
}

# 4. Sync ONLY active header/latest stage controls in MainWindow.xaml (NEVER touch historical v1.0.0..v2.7.0 rows!)
$mwPath = Join-Path $RepoRoot "src/RinKey/UI/MainWindow.xaml"
if (Test-Path $mwPath) {
    $mw = [System.IO.File]::ReadAllText($mwPath, [System.Text.Encoding]::UTF8)
    $mw = [regex]::Replace($mw, 'x64 · \d+\.\d+\.\d+ · [A-Za-z]{3} \d{2} \d{4}', "x64 · $newVer · $todayDisplay")
    $mw = [regex]::Replace($mw, '(x:Name="TxtAboutBadge" Text="v)\d+\.\d+\.\d+', "`${1}$newVer")
    $mw = [regex]::Replace($mw, '(x:Name="TxtLatestStageVersion" Text="v)\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    $mw = [regex]::Replace($mw, '(x:Name="TxtLatestStageDate"[^>]*Text=")\d{2}/\d{2}/\d{4}(")', "`${1}$todayVN`${2}")
    [System.IO.File]::WriteAllText($mwPath, $mw, [System.Text.UTF8Encoding]::new($false))
}

$tpPath = Join-Path $RepoRoot "src/RinKey/UI/TrayPopupWindow.xaml"
if (Test-Path $tpPath) {
    $tp = [System.IO.File]::ReadAllText($tpPath, [System.Text.Encoding]::UTF8)
    $tp = [regex]::Replace($tp, '(x:Name="TxtPopupVersion" Text="v)\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    [System.IO.File]::WriteAllText($tpPath, $tp, [System.Text.UTF8Encoding]::new($false))
}

# 5. Sync Native Win32 Bootstrapper version metadata
$verHdrPath = Join-Path $RepoRoot "src/Bootstrapper/RinKeyVersion.h"
if (Test-Path $verHdrPath) {
    $vh = [System.IO.File]::ReadAllText($verHdrPath, [System.Text.Encoding]::UTF8)
    $vh = [regex]::Replace($vh, '(RINKEY_VERSION_WSTR\s+L")\d+\.\d+\.\d+(")', "`${1}$newVer`${2}")
    [System.IO.File]::WriteAllText($verHdrPath, $vh, [System.Text.UTF8Encoding]::new($false))
}

$rcPath = Join-Path $RepoRoot "src/Bootstrapper/RinKeyPortableBootstrapper.rc"
if (Test-Path $rcPath) {
    $commaVer = "$maj,$min,$pat,0"
    $rc = [System.IO.File]::ReadAllText($rcPath, [System.Text.Encoding]::UTF8)
    $rc = [regex]::Replace($rc, '(FILEVERSION\s+)\d+,\d+,\d+,\d+', "`${1}$commaVer")
    $rc = [regex]::Replace($rc, '(PRODUCTVERSION\s+)\d+,\d+,\d+,\d+', "`${1}$commaVer")
    $rc = [regex]::Replace($rc, '(VALUE "FileVersion",\s+")\d+\.\d+\.\d+\.0(\\0")', "`${1}$newVer.0`${2}")
    $rc = [regex]::Replace($rc, '(VALUE "ProductVersion",\s+")\d+\.\d+\.\d+(\\0")', "`${1}$newVer`${2}")
    $rc = [regex]::Replace($rc, 'RinKey_Portable_\d+\.\d+\.\d+\.exe', "RinKey_Portable_$newVer.exe")
    [System.IO.File]::WriteAllText($rcPath, $rc, [System.Text.UTF8Encoding]::new($false))
}

$bmPath = Join-Path $RepoRoot "src/Bootstrapper/bootstrapper.manifest"
if (Test-Path $bmPath) {
    $bm = [System.IO.File]::ReadAllText($bmPath, [System.Text.Encoding]::UTF8)
    $bm = [regex]::Replace($bm, '(assemblyIdentity version=")\d+\.\d+\.\d+\.0(")', "`${1}$newVer.0`${2}")
    [System.IO.File]::WriteAllText($bmPath, $bm, [System.Text.UTF8Encoding]::new($false))
}

Write-Output $newVer
