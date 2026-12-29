#!/usr/bin/env python3
"""
RinKey Automated Regression-Lock & Script Safety Guard
Verifies:
  1. All PowerShell (.ps1) files are pure ASCII + CRLF (100% safe on Windows PS 5.1 without BOM)
     and pass Microsoft PowerShell AST parsing (on ALL available shells: pwsh AND powershell.exe
     on Windows) with 0 ParseErrors AND 0 CommandAst invocations of PS keywords
     (if/for/foreach/while/switch/try/elseif/else).
  2. ensure_prerequisites.ps1 executes cleanly in -VerifyOnly mode with -ExecutionPolicy Bypass.
  3. All .bat scripts are pure ASCII + CRLF, avoid unsafe %~dp0 PowerShell arguments,
     strip whitespace when reading VERSION, and avoid %PATH% inside parenthesized blocks.
  4. installer/RinKey_Setup.iss preserves UTF-8 BOM, CRLF,
     PrivilegesRequiredOverridesAllowed=commandline, DisableWelcomePage=yes, and #ifdef MySignTool.
  5. .github/workflows/build-release.yml preserves Authenticode signing locks and error checks.
  6. Version consistency across all 21 targets matching root VERSION.
"""

from __future__ import annotations

import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent


def fail(msg: str, errors: list[str]) -> None:
    print(f"[FAIL] {msg}")
    errors.append(msg)


def ok(msg: str) -> None:
    print(f"[PASS] {msg}")


def find_powershell_shells() -> list[tuple[str, str]]:
    """Return all available PowerShell executables (testing both pwsh and PS 5.1 on Windows!)."""
    shells: list[tuple[str, str]] = []
    seen: set[str] = set()
    candidates = [
        ("pwsh", shutil.which("pwsh")),
        ("pwsh", str(Path.home() / ".dotnet/tools/pwsh")),
        ("powershell5", shutil.which("powershell.exe") or shutil.which("powershell")),
    ]
    for label, path in candidates:
        if path and Path(path).exists():
            real = str(Path(path).resolve())
            if real not in seen:
                seen.add(real)
                shells.append((label, path))
    return shells


def check_powershell_scripts(errors: list[str]) -> None:
    ps1_files = sorted(REPO_ROOT.rglob("*.ps1"))
    ps1_files = [p for p in ps1_files if ".git" not in p.parts]
    if not ps1_files:
        fail("No .ps1 files found", errors)
        return

    for p in ps1_files:
        raw = p.read_bytes()
        rel = p.relative_to(REPO_ROOT)
        if b"\r\n" not in raw:
            fail(f"{rel}: must use Windows CRLF line endings", errors)
        if re.search(rb"(?<!\r)\n", raw):
            fail(f"{rel}: contains bare LF line endings (expected CRLF)", errors)
        text = raw.decode("utf-8-sig")
        has_bom = raw.startswith(b"\xef\xbb\xbf")
        non_ascii = [(i + 1, ch) for i, ch in enumerate(text) if ord(ch) > 127]
        if non_ascii and not has_bom:
            fail(f"{rel}: contains non-ASCII characters without UTF-8 BOM (breaks Windows PowerShell 5.1): {non_ascii[:3]}", errors)
        bad_matches = re.findall(r"\(\s*(?:if|foreach|for|while|switch|try)\s*\(", text, flags=re.IGNORECASE)
        if bad_matches:
            fail(f"{rel}: forbidden PowerShell 5.1 inline statement in parens: {bad_matches}", errors)

    shells = find_powershell_shells()
    if shells:
        ps_check = r"""
$ErrorActionPreference = 'Stop'
$files = ($env:RINKEY_PS1_FILES -split [System.IO.Path]::PathSeparator) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
if ($files.Count -eq 0) { Write-Error "No PS1 files received"; exit 1 }
$failed = $false
foreach ($f in $files) {
    $tokens = $null; $errs = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($f, [ref]$tokens, [ref]$errs)
    if ($errs.Count -gt 0) {
        foreach ($e in $errs) {
            Write-Error "PARSE_ERROR in ${f}:$($e.Extent.StartLineNumber):$($e.Extent.StartColumnNumber) $($e.Message)"
        }
        $failed = $true
    }
    $badCmds = $ast.FindAll({
        param($n)
        $n -is [System.Management.Automation.Language.CommandAst] -and
        $n.GetCommandName() -in @('if','for','foreach','while','switch','try','elseif','else')
    }, $true)
    foreach ($b in $badCmds) {
        Write-Error "BAD_KEYWORD_COMMAND in ${f}:$($b.Extent.StartLineNumber):$($b.Extent.StartColumnNumber) $($b.Extent.Text)"
        $failed = $true
    }
}
if ($failed) { exit 1 }
Write-Output "AST_OK ($($files.Count) files)"
"""
        env = os.environ.copy()
        env["RINKEY_PS1_FILES"] = os.pathsep.join(str(p) for p in ps1_files)
        ep = REPO_ROOT / "scripts/ensure_prerequisites.ps1"

        for label, sh in shells:
            res = subprocess.run(
                [sh, "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", ps_check],
                capture_output=True,
                text=True,
                env=env,
            )
            if res.returncode != 0 or f"AST_OK ({len(ps1_files)} files)" not in res.stdout:
                fail(f"PowerShell AST check ({label}) failed:\n{res.stdout}\n{res.stderr}", errors)
            else:
                ok(f"PowerShell AST check ({label}) passed: {res.stdout.strip()}")

            res2 = subprocess.run(
                [sh, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(ep), "-VerifyOnly"],
                capture_output=True,
                text=True,
            )
            if res2.returncode != 0 or "VERIFY_OK" not in res2.stdout:
                fail(f"ensure_prerequisites.ps1 -VerifyOnly ({label}) failed: {res2.stdout} {res2.stderr}", errors)
            else:
                ok(f"ensure_prerequisites.ps1 -VerifyOnly ({label}) passed: {res2.stdout.strip()}")
    else:
        ok("PowerShell static checks passed (no pwsh/powershell in PATH)")


def check_batch_scripts(errors: list[str]) -> None:
    bat_files = sorted(REPO_ROOT.rglob("*.bat"))
    bat_files = [p for p in bat_files if ".git" not in p.parts]
    before = len(errors)
    for p in bat_files:
        raw = p.read_bytes()
        rel = p.relative_to(REPO_ROOT)
        if re.search(rb"(?<!\r)\n", raw):
            fail(f"{rel}: contains bare LF line endings (expected CRLF)", errors)
        text = raw.decode("utf-8-sig")
        non_ascii = [(idx + 1, line) for idx, line in enumerate(text.splitlines()) if any(ord(c) > 127 for c in line)]
        if non_ascii:
            fail(f"{rel}: contains non-ASCII characters on line {non_ascii[0][0]}", errors)
        if re.search(r"powershell[^\r\n]*-File\s+\"%~dp0", text, flags=re.IGNORECASE):
            fail(f"{rel}: passes %~dp0 directly to powershell -File (breaks on Unicode/parentheses paths; use relative path after pushd)", errors)
        if re.search(r'set\s+/p\s+(?:APP_VER|CUR_VER)=<"VERSION"', text, flags=re.IGNORECASE):
            fail(f"{rel}: uses set /p for VERSION (trailing spaces break paths; use for /f tokens=1)", errors)
        # Track parenthesized command block depth to detect %PATH% expansion inside any (...) block
        depth = 0
        for idx, line in enumerate(text.splitlines(), start=1):
            stripped = line.strip()
            if stripped.startswith("::") or stripped.lower().startswith("rem "):
                continue
            if depth > 0 and "%PATH%" in stripped.upper():
                fail(f"{rel}:{idx}: expands %PATH% inside a parenthesized block (breaks when PATH contains parentheses)", errors)
            if stripped.endswith("("):
                depth += 1
            elif stripped == ")" or stripped.startswith(") "):
                depth = max(0, depth - 1)
    if len(errors) == before:
        ok(f"Batch script safety checks passed ({len(bat_files)} files)")


def check_installer_locks(errors: list[str]) -> None:
    iss = REPO_ROOT / "installer/RinKey_Setup.iss"
    before = len(errors)
    raw = iss.read_bytes()
    if not raw.startswith(b"\xef\xbb\xbf"):
        fail("installer/RinKey_Setup.iss: missing UTF-8 BOM (required for Inno Setup Vietnamese UI)", errors)
    if re.search(rb"(?<!\r)\n", raw):
        fail("installer/RinKey_Setup.iss: must use CRLF line endings", errors)
    text = raw.decode("utf-8-sig")
    if "PrivilegesRequiredOverridesAllowed=dialog" in text:
        fail("installer/RinKey_Setup.iss: regression! PrivilegesRequiredOverridesAllowed=dialog brings back Select Setup Install Mode dialog", errors)
    if "PrivilegesRequiredOverridesAllowed=commandline" not in text:
        fail("installer/RinKey_Setup.iss: missing PrivilegesRequiredOverridesAllowed=commandline", errors)
    if "DisableWelcomePage=yes" not in text:
        fail("installer/RinKey_Setup.iss: missing DisableWelcomePage=yes", errors)
    if "#ifdef MySignTool" not in text:
        fail("installer/RinKey_Setup.iss: missing #ifdef MySignTool Authenticode hook", errors)
    if 'RinKey_AutoStart_Elevated' not in text:
        fail("installer/RinKey_Setup.iss: missing [UninstallRun] cleanup for RinKey_AutoStart_Elevated task", errors)
    if 'WOW6432Node\\dotnet\\Setup\\InstalledVersions\\x64\\sharedfx\\Microsoft.WindowsDesktop.App' not in text:
        fail("installer/RinKey_Setup.iss: missing WOW6432Node .NET 8 Desktop Runtime registry check", errors)
    if len(errors) == before:
        ok("installer/RinKey_Setup.iss regression locks passed")


def check_ci_locks(errors: list[str]) -> None:
    before = len(errors)
    yml = (REPO_ROOT / ".github/workflows/build-release.yml").read_text(encoding="utf-8")
    for token in ["WINDOWS_CERT_PFX_BASE64", "signtool.exe", "Remove-Item $pfxPath", "/DMySignTool=signtool", "-p:SelfContained=false", "-p:Http3Support=false"]:
        if token not in yml:
            fail(f".github/workflows/build-release.yml: missing CI lock '{token}'", errors)
    if "System.Net.Quic.dll" in yml:
        fail(".github/workflows/build-release.yml: forbidden deletion/reference of System.Net.Quic.dll (breaks HttpClient auto-update)", errors)

    csproj = (REPO_ROOT / "src/RinKey/RinKey.csproj").read_text(encoding="utf-8")
    if "<Http3Support>false</Http3Support>" not in csproj:
        fail("src/RinKey/RinKey.csproj: missing <Http3Support>false</Http3Support> (breaks trimmed HttpClient auto-update)", errors)

    bp_bat = (REPO_ROOT / "build_portable.bat").read_text(encoding="utf-8-sig")
    if "System.Net.Quic.dll" in bp_bat:
        fail("build_portable.bat: forbidden deletion of System.Net.Quic.dll", errors)
    if "-p:Http3Support=false" not in bp_bat:
        fail("build_portable.bat: missing -p:Http3Support=false on dotnet publish", errors)

    sys_cs = (REPO_ROOT / "src/RinKey/Services/SystemService.cs").read_text(encoding="utf-8")
    for token in ["TryCheckLatestViaWebRedirectAsync", "SelfTestHttpPipelineCanExecuteWithoutQuicCrash"]:
        if token not in sys_cs:
            fail(f"src/RinKey/Services/SystemService.cs: missing auto-update resilience lock '{token}'", errors)

    if len(errors) == before:
        ok(".github/workflows/build-release.yml & HTTP/Auto-Update locks passed")


def check_audit_hardening_locks(errors: list[str]) -> None:
    """Locks all comprehensive-audit stability, concurrency, and lifecycle fixes permanently."""
    before = len(errors)
    token_locks = [
        ("src/RinKey/Services/CaretWordReader.cs", ["GetText(64)"]),
        ("src/RinKey/Services/SettingsService.cs", ["_serializeSeq", "_lastWrittenSeq"]),
        ("src/RinKey/Services/SystemService.cs", ["DoesScheduledTaskExist()"]),
        ("src/RinKey/Services/CadDrawingFontScanner.cs", ["Path.GetFileName("]),
        ("src/RinKey/Services/CadFontPackService.cs", ["!mf.IsMissing"]),
        ("src/RinKey/Services/FontManagerService.cs", ["AreFilesIdentical", "IsIdenticalBytesOnDisk"]),
        ("src/RinKey/UI/MainWindow.xaml.cs", ["CancelHotkeyCapture("]),
        ("src/RinKey/UI/CadFontPromptWindow.xaml.cs", ["Action<CadDrawingScanResult>?"]),
        ("src/RinKey/App.xaml.cs", ["WaitHandle.WaitAny", "activeScan =>"]),
        ("src/RinKey/Core/KeyboardHookService.cs", ["Monitor.TryEnter(SettingsService.StateSyncRoot)", "_appStateMirror", "_appRulesSnapshot"]),
        ("src/Bootstrapper/RinKeyPortableBootstrapper.cpp", [".rinkey_version", "hasDotNet8 && ExtractEmbeddedCoreExe"]),
        ("src/RinKey/UI/MainWindow.xaml", [
            'AllowsTransparency="True"', 'CornerRadius="28"', 'WindowRimBorderBrush', 'GlassInnerSheenBrush',
            'GlassClusterDivider', 'IridescentRimBrush', 'Icon3D_Brackets', 'Icon3D_AutoCap', 'Icon3D_BackspaceRestore',
            'Icon3D_TargetCrosshair', 'Icon3D_Diagnostics',
            'Text="v1.0.0"', 'Text="v2.0.0"', 'Text="v2.8.5"', 'Text="v2.8.6"', 'Text="v2.8.7"', 'Text="v2.9.0"', 'Text="v2.10.0"', 'Text="v2.10.1"',
            'FontFamily="{DynamicResource AppFont}"'
        ]),
        ("src/RinKey/UI/Themes/DarkTheme.xaml", [
            'PopoverGlassBrush', 'ActiveGlassPillBrush', 'WindowRimBorderBrush', 'ActivePillRimBrush',
            'GlassInnerSheenBrush', 'GlassDividerBrush', 'GlassAmbientGlowTopLeftBrush', 'AccentPillBrush',
            'IridescentRimBrush', 'NavItemRestBrush'
        ]),
        ("src/RinKey/UI/Themes/LightTheme.xaml", [
            'PopoverGlassBrush', 'ActiveGlassPillBrush', 'WindowRimBorderBrush', 'ActivePillRimBrush',
            'GlassInnerSheenBrush', 'GlassDividerBrush', 'GlassAmbientGlowTopLeftBrush', 'AccentPillBrush',
            'IridescentRimBrush', 'NavItemRestBrush'
        ]),
        ("src/RinKey/UI/Themes/Controls.xaml", [
            'PopoverAmbientShadow', 'GlassClusterDivider', 'KeySpline="0.22,1,0.36,1"', 'Value="0.38"',
            '<x:Static x:Key="AppFont" Member="SystemFonts.MessageFontFamily"/>'
        ]),
        ("src/RinKey/UI/Themes/Icons3D.xaml", [
            'Icon3D_Brackets', 'Icon3D_AutoCap', 'Icon3D_BackspaceRestore',
            'Icon3D_TargetCrosshair', 'Icon3D_SparkleRestore', 'Icon3D_Diagnostics'
        ]),
        ("src/RinKey/UI/WindowZoomAnimator.cs", ["KeySpline(0.22, 1.0, 0.36, 1.0)", "AnimatePanelEntrance"]),
        ("src/RinKey/UI/TrayPopupWindow.xaml", ['PopoverGlassBrush', 'PopoverAmbientShadow', 'GlassInnerSheenBrush', 'CornerRadius="22"']),
        ("src/RinKey/UI/TrayContextMenuWindow.xaml", ['PopoverGlassBrush', 'PopoverAmbientShadow', 'ActiveGlassPillBrush', 'CornerRadius="22"']),
        ("src/RinKey/UI/CadFontPromptWindow.xaml", ['AllowsTransparency="True"', 'PopoverGlassBrush', 'PopoverAmbientShadow', 'CornerRadius="22"']),
        ("macos/Sources/SettingsWindowController.swift", [
            "NSVisualEffectView", "makeClusterDivider", "• v1.0.0", "• v2.0.0", "• v2.8.5", "• v2.8.6", "• v2.8.7", "• v2.9.0", "• v2.10.0", "• v2.10.1", "• v2.11.0"
        ]),
        ("CHANGELOG.md", ["| **v1.0.0** | 25/11/2026 |", "| **v2.8.7** | 15/12/2026 |", "| **v2.9.0** | 16/12/2026 |", "| **v2.10.0** | 18/12/2026 |", "| **v2.10.1** | 25/12/2026 |", "| **v2.11.0** | 29/12/2026 |"]),
        ("macos/Sources/Models.swift", ["func snapshot()", "saveQueue"]),
        ("macos/Sources/CaretWordReader.swift", ["CFGetTypeID("]),
        ("macos/Sources/KeyboardTapService.swift", ["uptimeNanoseconds", "self.eventTap === tap", "RinSettingsStore.shared.snapshot()"]),
    ]
    for rel, tokens in token_locks:
        content = (REPO_ROOT / rel).read_text(encoding="utf-8-sig")
        for tok in tokens:
            if tok not in content:
                fail(f"{rel}: missing regression lock '{tok}'", errors)

    # Permanently forbid reintroduced UI clutter strings in MainWindow.xaml & TrayPopupWindow.xaml
    for ui_rel in ["src/RinKey/UI/MainWindow.xaml", "src/RinKey/UI/TrayPopupWindow.xaml"]:
        ui_text = (REPO_ROOT / ui_rel).read_text(encoding="utf-8-sig")
        for forbidden in ["Open Source", "Mã nguồn mở", "Hook. rawinput 0ms", "Ban Quản lý dự án"]:
            if forbidden in ui_text:
                fail(f"{ui_rel}: forbidden removed UI string '{forbidden}' reintroduced!", errors)

    # v2.10.0: About tab never shows the GitHub source link; update history stays headline-only
    mw_text = (REPO_ROOT / "src/RinKey/UI/MainWindow.xaml").read_text(encoding="utf-8-sig")
    if "Mã nguồn GitHub" in mw_text or 'NavigateUri="https://github.com' in mw_text:
        fail("src/RinKey/UI/MainWindow.xaml: GitHub source link reintroduced in About tab!", errors)
    mac_text = (REPO_ROOT / "macos/Sources/SettingsWindowController.swift").read_text(encoding="utf-8-sig")
    if "onOpenGitHub" in mac_text:
        fail("macos/Sources/SettingsWindowController.swift: GitHub source button reintroduced in About!", errors)
    changelog_text = (REPO_ROOT / "CHANGELOG.md").read_text(encoding="utf-8-sig")
    if "## Chi tiết cập nhật" in changelog_text:
        fail("CHANGELOG.md: detailed per-version sections are forbidden (headline-only history)", errors)

    if len(errors) == before:
        ok(f"v2.10.0 Liquid Glass 2, v2.9.0 & v2.8.7 audit hardening locks passed ({len(token_locks)} modules)")


def check_version_consistency(errors: list[str]) -> None:
    before = len(errors)
    ver = (REPO_ROOT / "VERSION").read_text(encoding="utf-8").strip()
    if not re.match(r"^\d+\.\d+\.\d+$", ver):
        fail(f"VERSION has invalid format: '{ver}'", errors)
        return

    comma_ver = ver.replace(".", ",") + ",0"
    ver_esc = re.escape(ver)
    checks = [
        ("src/RinKey/RinKey.csproj", rf"<Version[^>]*>{ver_esc}</Version>"),
        ("src/RinKey/app.manifest", rf'version="{ver_esc}\.0"'),
        ("src/Bootstrapper/RinKeyVersion.h", rf'L"{ver_esc}"'),
        ("src/Bootstrapper/RinKeyPortableBootstrapper.rc", rf"FILEVERSION\s+{re.escape(comma_ver)}"),
        ("src/Bootstrapper/RinKeyPortableBootstrapper.rc", rf"RinKey_Portable_{ver_esc}\.exe"),
        ("src/Bootstrapper/bootstrapper.manifest", rf'version="{ver_esc}\.0"'),
        ("macos/Info.plist", rf"<string>{ver_esc}</string>"),
        ("macos/build_macos.sh", rf'VERSION="{ver_esc}"'),
        ("macos/Sources/SystemMacService.swift", rf'\?\?\s+"{ver_esc}"'),
        ("src/RinKey/UI/MainWindow.xaml", rf'x:Name="TxtAboutBadge" Text="v{ver_esc}"'),
        ("src/RinKey/UI/MainWindow.xaml", rf'x:Name="TxtLatestStageVersion" Text="v{ver_esc}"'),
        ("src/RinKey/UI/TrayPopupWindow.xaml", rf'x:Name="TxtPopupVersion" Text="v{ver_esc}"'),
        ("src/RinKey/UI/TrayContextMenuWindow.xaml", rf'Text="RinKey v{ver_esc}"'),
        ("README.md", rf"RinKey_Setup_{ver_esc}\.exe"),
        ("build_portable.bat", rf'set "APP_VER={ver_esc}"'),
        ("build_installer.bat", rf'set "APP_VER={ver_esc}"'),
        ("build_all.bat", rf'set "APP_VER={ver_esc}"'),
        ("RUN_TEST_1CLICK.bat", rf'set "APP_VER={ver_esc}"'),
        ("PUSH_TO_GITHUB_1CLICK.bat", rf'set "CUR_VER={ver_esc}"'),
        ("scripts/push_to_github.bat", rf'set "CUR_VER={ver_esc}"'),
        ("installer/RinKey_Setup.iss", rf'#define MyAppVersion "{ver_esc}"'),
    ]
    for rel, pattern in checks:
        content = (REPO_ROOT / rel).read_text(encoding="utf-8-sig")
        if not re.search(pattern, content):
            fail(f"Version mismatch in {rel}: expected pattern '{pattern}'", errors)
    if len(errors) == before:
        ok(f"Version consistency checks passed (v{ver} across {len(checks)} targets)")


def main() -> int:
    errors: list[str] = []
    check_powershell_scripts(errors)
    check_batch_scripts(errors)
    check_installer_locks(errors)
    check_ci_locks(errors)
    check_audit_hardening_locks(errors)
    check_version_consistency(errors)
    if errors:
        print(f"\nREGRESSION LOCK VERIFICATION FAILED ({len(errors)} error(s))!")
        return 1
    print("\nALL REGRESSION LOCKS PASSED (0 errors)!")
    return 0


if __name__ == "__main__":
    sys.exit(main())
