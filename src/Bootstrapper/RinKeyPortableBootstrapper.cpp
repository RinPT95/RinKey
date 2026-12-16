// ============================================================================
// RinKey — Pure Win32 Zero-Dependency Smart Portable Bootstrapper
// Links ONLY core Windows OS DLLs (kernel32, user32, gdi32, shell32, advapi32, urlmon).
// Runs on ANY bare freshly installed Windows PC without .NET or VC++ pre-installed,
// automatically extracting companion self-contained runtime OR downloading &
// silently installing missing VC++ 2015-2022 Redistributable + .NET 8 Desktop Runtime!
// Copyright (C) Tien Pham
// ============================================================================
#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <urlmon.h>
#include <string>
#include "RinKeyVersion.h"

static const UINT IDR_RINKEY_CORE = 202;
static HWND g_hStatusWnd = nullptr;
static HWND g_hStatusLabel = nullptr;
static HFONT g_hTitleFont = nullptr;
static HFONT g_hBodyFont = nullptr;
static HBRUSH g_hBgBrush = nullptr;

static bool FileExistsW(const std::wstring& path) {
    DWORD attr = GetFileAttributesW(path.c_str());
    return (attr != INVALID_FILE_ATTRIBUTES) && ((attr & FILE_ATTRIBUTE_DIRECTORY) == 0);
}

static bool DirExistsW(const std::wstring& path) {
    DWORD attr = GetFileAttributesW(path.c_str());
    return (attr != INVALID_FILE_ATTRIBUTES) && ((attr & FILE_ATTRIBUTE_DIRECTORY) != 0);
}

static void EnsureDirTreeW(const std::wstring& dir) {
    if (dir.empty() || DirExistsW(dir)) return;
    size_t pos = 0;
    while ((pos = dir.find_first_of(L"\\/", pos + 1)) != std::wstring::npos) {
        std::wstring sub = dir.substr(0, pos);
        if (sub.length() > 2 && !DirExistsW(sub)) {
            CreateDirectoryW(sub.c_str(), nullptr);
        }
    }
    CreateDirectoryW(dir.c_str(), nullptr);
}

static bool IsDirWritableW(const std::wstring& dir) {
    std::wstring probe = dir + L"\\.rk_write_" + std::to_wstring(GetCurrentProcessId()) + L".tmp";
    HANDLE h = CreateFileW(probe.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_TEMPORARY | FILE_FLAG_DELETE_ON_CLOSE, nullptr);
    if (h == INVALID_HANDLE_VALUE) return false;
    CloseHandle(h);
    return true;
}

static std::wstring GetExePathW() {
    std::wstring buf(MAX_PATH, L'\0');
    for (;;) {
        DWORD len = GetModuleFileNameW(nullptr, &buf[0], static_cast<DWORD>(buf.size()));
        if (len == 0) return L"";
        if (len < buf.size() - 1) {
            buf.resize(len);
            return buf;
        }
        buf.resize(buf.size() * 2);
    }
}

static std::wstring GetParentDirW(const std::wstring& path) {
    size_t pos = path.find_last_of(L"\\/");
    return (pos == std::wstring::npos) ? L"." : path.substr(0, pos);
}

static std::wstring GetEnvVarW(const wchar_t* name) {
    DWORD needed = GetEnvironmentVariableW(name, nullptr, 0);
    if (needed == 0) return L"";
    std::wstring val(needed, L'\0');
    DWORD written = GetEnvironmentVariableW(name, &val[0], needed);
    if (written == 0) return L"";
    val.resize(written);
    return val;
}

static std::wstring GetSystem32DirW() {
    wchar_t buf[MAX_PATH] = {0};
    UINT len = GetSystemDirectoryW(buf, MAX_PATH);
    return (len > 0 && len < MAX_PATH) ? std::wstring(buf, len) : L"C:\\Windows\\System32";
}

static std::wstring GetTempDirPathW() {
    wchar_t buf[MAX_PATH] = {0};
    DWORD len = GetTempPathW(MAX_PATH, buf);
    std::wstring res = (len > 0 && len < MAX_PATH) ? std::wstring(buf, len) : L"C:\\Windows\\Temp\\";
    if (!res.empty() && res.back() != L'\\' && res.back() != L'/') res.push_back(L'\\');
    return res;
}

static std::wstring EscapePsSingleQuotes(const std::wstring& s) {
    std::wstring out;
    out.reserve(s.size() + 4);
    for (wchar_t ch : s) {
        if (ch == L'\'') out += L"''";
        else out.push_back(ch);
    }
    return out;
}

static bool IsWineEnvironment() {
    HKEY hKey = nullptr;
    if (RegOpenKeyExW(HKEY_CURRENT_USER, L"Software\\Wine", 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
        RegCloseKey(hKey);
        return true;
    }
    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, L"Software\\Wine", 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
        RegCloseKey(hKey);
        return true;
    }
    return false;
}

// Self-contained .NET 8 bundles vcruntime140_cor3.dll and only requires Universal CRT (ucrtbase.dll, built into all Win10/11).
static bool HasUniversalCrt() {
    return FileExistsW(GetSystem32DirW() + L"\\ucrtbase.dll");
}

static bool HasFullVcRedist() {
    std::wstring sys = GetSystem32DirW();
    if (!FileExistsW(sys + L"\\ucrtbase.dll")) return false;
    if (!FileExistsW(sys + L"\\vcruntime140.dll")) return false;
#if defined(_M_X64) || defined(__x86_64__)
    if (!FileExistsW(sys + L"\\vcruntime140_1.dll")) return false;
#endif
    return true;
}

static bool HasDotNet8DesktopInRoot(const std::wstring& dotnetRoot) {
    if (dotnetRoot.empty()) return false;
    std::wstring pattern = dotnetRoot;
    if (pattern.back() != L'\\' && pattern.back() != L'/') pattern.push_back(L'\\');
    pattern += L"shared\\Microsoft.WindowsDesktop.App\\8.*";
    WIN32_FIND_DATAW fd = {};
    HANDLE hFind = FindFirstFileW(pattern.c_str(), &fd);
    if (hFind == INVALID_HANDLE_VALUE) return false;
    bool found = false;
    do {
        if ((fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0 &&
            wcscmp(fd.cFileName, L".") != 0 && wcscmp(fd.cFileName, L"..") != 0) {
            found = true;
            break;
        }
    } while (FindNextFileW(hFind, &fd));
    FindClose(hFind);
    return found;
}

static std::wstring QueryRegDotNetInstallLocation() {
    const wchar_t* subKeys[] = {
        L"SOFTWARE\\dotnet\\Setup\\InstalledVersions\\x64",
        L"SOFTWARE\\WOW6432Node\\dotnet\\Setup\\InstalledVersions\\x64"
    };
    for (const wchar_t* sk : subKeys) {
        HKEY hKey = nullptr;
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, sk, 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
            wchar_t buf[MAX_PATH * 2] = {0};
            DWORD cb = sizeof(buf) - sizeof(wchar_t);
            DWORD type = 0;
            LONG rc = RegQueryValueExW(hKey, L"InstallLocation", nullptr, &type, reinterpret_cast<LPBYTE>(buf), &cb);
            RegCloseKey(hKey);
            if (rc == ERROR_SUCCESS && (type == REG_SZ || type == REG_EXPAND_SZ) && buf[0] != L'\0') {
                std::wstring loc(buf);
                while (!loc.empty() && (loc.back() == L'\\' || loc.back() == L'/')) loc.pop_back();
                return loc;
            }
        }
    }
    return L"";
}

// Resolves .NET 8 Desktop Runtime and populates outDotNetRootEnv if DOTNET_ROOT must be set for apphost
static bool ResolveDotNet8DesktopRuntime(std::wstring& outDotNetRootEnv) {
    outDotNetRootEnv.clear();
    std::wstring envRoot = GetEnvVarW(L"DOTNET_ROOT");
    if (HasDotNet8DesktopInRoot(envRoot)) {
        return true;
    }

    std::wstring pf = GetEnvVarW(L"ProgramW6432");
    if (pf.empty()) pf = GetEnvVarW(L"ProgramFiles");
    if (pf.empty()) pf = L"C:\\Program Files";
    std::wstring defaultRoot = pf + L"\\dotnet";
    if (HasDotNet8DesktopInRoot(defaultRoot)) {
        return true;
    }

    std::wstring regRoot = QueryRegDotNetInstallLocation();
    if (!regRoot.empty() && HasDotNet8DesktopInRoot(regRoot)) {
        outDotNetRootEnv = regRoot;
        return true;
    }

    std::wstring userProfile = GetEnvVarW(L"USERPROFILE");
    if (!userProfile.empty()) {
        std::wstring userRoot = userProfile + L"\\.dotnet";
        if (HasDotNet8DesktopInRoot(userRoot)) {
            outDotNetRootEnv = userRoot;
            return true;
        }
    }
    return false;
}

static void PumpMessages() {
    MSG msg;
    while (PeekMessageW(&msg, nullptr, 0, 0, PM_REMOVE)) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
}

static LRESULT CALLBACK StatusWndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
        case WM_CTLCOLORSTATIC: {
            HDC hdc = reinterpret_cast<HDC>(wParam);
            SetBkMode(hdc, TRANSPARENT);
            HWND hCtrl = reinterpret_cast<HWND>(lParam);
            SetTextColor(hdc, (hCtrl == g_hStatusLabel) ? RGB(148, 163, 184) : RGB(241, 245, 249));
            return reinterpret_cast<LRESULT>(g_hBgBrush);
        }
        case WM_ERASEBKGND: {
            HDC hdc = reinterpret_cast<HDC>(wParam);
            RECT rc;
            GetClientRect(hwnd, &rc);
            FillRect(hdc, &rc, g_hBgBrush);
            HPEN pen = CreatePen(PS_SOLID, 2, RGB(22, 163, 74));
            HGDIOBJ oldPen = SelectObject(hdc, pen);
            HGDIOBJ oldBr = SelectObject(hdc, GetStockObject(NULL_BRUSH));
            Rectangle(hdc, 1, 1, rc.right - 1, rc.bottom - 1);
            SelectObject(hdc, oldBr);
            SelectObject(hdc, oldPen);
            DeleteObject(pen);
            return 1;
        }
    }
    return DefWindowProcW(hwnd, msg, wParam, lParam);
}

static void ShowStatusWindow(const wchar_t* detailText) {
    if (!g_hStatusWnd) {
        HDC hScreenDc = GetDC(nullptr);
        int dpi = hScreenDc ? GetDeviceCaps(hScreenDc, LOGPIXELSX) : 96;
        if (hScreenDc) ReleaseDC(nullptr, hScreenDc);
        if (dpi <= 0) dpi = 96;
        auto S = [dpi](int px) { return MulDiv(px, dpi, 96); };

        g_hBgBrush = CreateSolidBrush(RGB(15, 23, 42));
        WNDCLASSEXW wc = {};
        wc.cbSize = sizeof(WNDCLASSEXW);
        wc.lpfnWndProc = StatusWndProc;
        wc.hInstance = GetModuleHandleW(nullptr);
        wc.hIcon = LoadIconW(wc.hInstance, MAKEINTRESOURCEW(101));
        wc.hCursor = LoadCursorW(nullptr, IDC_WAIT);
        wc.hbrBackground = g_hBgBrush;
        wc.lpszClassName = L"RinKeyBootstrapWnd";
        RegisterClassExW(&wc);

        int w = S(510), h = S(142);
        int sx = GetSystemMetrics(SM_CXSCREEN);
        int sy = GetSystemMetrics(SM_CYSCREEN);
        std::wstring winTitle = std::wstring(L"RinKey v") + RINKEY_VERSION_WSTR + L" — Chuẩn bị môi trường máy mới";
        g_hStatusWnd = CreateWindowExW(
            WS_EX_TOPMOST | WS_EX_TOOLWINDOW,
            wc.lpszClassName,
            winTitle.c_str(),
            WS_POPUP | WS_VISIBLE,
            (sx - w) / 2, (sy - h) / 2, w, h,
            nullptr, nullptr, wc.hInstance, nullptr);

        g_hTitleFont = CreateFontW(-S(18), 0, 0, 0, FW_BOLD, FALSE, FALSE, FALSE,
            DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY,
            DEFAULT_PITCH | FF_SWISS, L"Segoe UI");
        g_hBodyFont = CreateFontW(-S(14), 0, 0, 0, FW_NORMAL, FALSE, FALSE, FALSE,
            DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY,
            DEFAULT_PITCH | FF_SWISS, L"Segoe UI");

        std::wstring hdrText = std::wstring(L"RinKey v") + RINKEY_VERSION_WSTR + L" — Tự động thiết lập cho máy mới";
        HWND hTitle = CreateWindowExW(0, L"STATIC",
            hdrText.c_str(),
            WS_CHILD | WS_VISIBLE | SS_LEFT,
            S(24), S(22), w - S(48), S(28), g_hStatusWnd, nullptr, wc.hInstance, nullptr);
        SendMessageW(hTitle, WM_SETFONT, reinterpret_cast<WPARAM>(g_hTitleFont), TRUE);

        g_hStatusLabel = CreateWindowExW(0, L"STATIC",
            detailText,
            WS_CHILD | WS_VISIBLE | SS_LEFT,
            S(24), S(58), w - S(48), S(60), g_hStatusWnd, nullptr, wc.hInstance, nullptr);
        SendMessageW(g_hStatusLabel, WM_SETFONT, reinterpret_cast<WPARAM>(g_hBodyFont), TRUE);
    } else if (g_hStatusLabel) {
        SetWindowTextW(g_hStatusLabel, detailText);
        InvalidateRect(g_hStatusWnd, nullptr, TRUE);
    }
    UpdateWindow(g_hStatusWnd);
    PumpMessages();
}

static void CloseStatusWindow() {
    if (g_hStatusWnd) {
        DestroyWindow(g_hStatusWnd);
        g_hStatusWnd = nullptr;
        g_hStatusLabel = nullptr;
    }
    if (g_hTitleFont) { DeleteObject(g_hTitleFont); g_hTitleFont = nullptr; }
    if (g_hBodyFont) { DeleteObject(g_hBodyFont); g_hBodyFont = nullptr; }
    if (g_hBgBrush) { DeleteObject(g_hBgBrush); g_hBgBrush = nullptr; }
}

static bool RunProcessWait(const std::wstring& exePath, const std::wstring& args, bool elevateIfNeeded, DWORD* outExitCode = nullptr) {
    SHELLEXECUTEINFOW sei = {};
    sei.cbSize = sizeof(SHELLEXECUTEINFOW);
    sei.fMask = SEE_MASK_NOCLOSEPROCESS;
    sei.lpVerb = elevateIfNeeded ? L"runas" : L"open";
    sei.lpFile = exePath.c_str();
    sei.lpParameters = args.c_str();
    sei.nShow = SW_HIDE;

    if (!ShellExecuteExW(&sei)) {
        DWORD err = GetLastError();
        // Do NOT prompt UAC a second time if the user explicitly clicked No on UAC (ERROR_CANCELLED = 1223)
        if (elevateIfNeeded && err != ERROR_CANCELLED) {
            sei.lpVerb = L"open";
            if (!ShellExecuteExW(&sei)) return false;
        } else {
            return false;
        }
    }
    if (sei.hProcess) {
        while (WaitForSingleObject(sei.hProcess, 60) == WAIT_TIMEOUT) {
            PumpMessages();
        }
        DWORD code = 0;
        GetExitCodeProcess(sei.hProcess, &code);
        CloseHandle(sei.hProcess);
        if (outExitCode) *outExitCode = code;
        return (code == 0 || code == 3010 || code == 1638);
    }
    return true;
}

struct UrlDownloadTask {
    const wchar_t* url;
    const wchar_t* dest;
    HRESULT hr;
};

static DWORD WINAPI UrlDownloadThreadProc(LPVOID param) {
    auto* task = static_cast<UrlDownloadTask*>(param);
    task->hr = URLDownloadToFileW(nullptr, task->url, task->dest, 0, nullptr);
    return 0;
}

static bool DownloadFileAuto(const std::wstring& url, const std::wstring& destPath) {
    DeleteFileW(destPath.c_str());

    // Channel 1: System32\curl.exe (fast modern TLS 1.2/1.3 on Windows 10/11)
    std::wstring curlExe = GetSystem32DirW() + L"\\curl.exe";
    if (FileExistsW(curlExe)) {
        std::wstring args = L"-fSL --connect-timeout 15 --retry 2 -o \"" + destPath + L"\" \"" + url + L"\"";
        if (RunProcessWait(curlExe, args, false) && FileExistsW(destPath)) {
            return true;
        }
    }

    // Channel 2: Win32 URLDownloadToFileW on background worker thread so UI stays responsive
    UrlDownloadTask task = { url.c_str(), destPath.c_str(), E_FAIL };
    HANDLE hThread = CreateThread(nullptr, 0, UrlDownloadThreadProc, &task, 0, nullptr);
    if (hThread) {
        while (WaitForSingleObject(hThread, 60) == WAIT_TIMEOUT) {
            PumpMessages();
        }
        CloseHandle(hThread);
        if (SUCCEEDED(task.hr) && FileExistsW(destPath)) {
            return true;
        }
    }

    // Channel 3: PowerShell TLS 1.2 fallback with apostrophe-safe path escaping
    std::wstring psExe = GetSystem32DirW() + L"\\WindowsPowerShell\\v1.0\\powershell.exe";
    if (FileExistsW(psExe)) {
        std::wstring safeUrl = EscapePsSingleQuotes(url);
        std::wstring safeDest = EscapePsSingleQuotes(destPath);
        std::wstring psArgs = L"-NoProfile -ExecutionPolicy Bypass -Command \"[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; Invoke-WebRequest -UseBasicParsing -Uri '" + safeUrl + L"' -OutFile '" + safeDest + L"'\"";
        if (RunProcessWait(psExe, psArgs, false) && FileExistsW(destPath)) {
            return true;
        }
    }
    return false;
}

static bool ExtractEmbeddedCoreExe(std::wstring& outExtractedPath) {
    HRSRC hRes = FindResourceW(nullptr, MAKEINTRESOURCEW(IDR_RINKEY_CORE), RT_RCDATA);
    if (!hRes) return false;
    DWORD resSize = SizeofResource(nullptr, hRes);
    if (resSize == 0) return false;
    HGLOBAL hData = LoadResource(nullptr, hRes);
    if (!hData) return false;
    const void* pBytes = LockResource(hData);
    if (!pBytes) return false;

    std::wstring baseDir = GetEnvVarW(L"LOCALAPPDATA");
    if (baseDir.empty()) baseDir = GetTempDirPathW();
    if (!baseDir.empty() && baseDir.back() != L'\\' && baseDir.back() != L'/') baseDir.push_back(L'\\');
    std::wstring targetDir = baseDir + L"RinKey\\Portable_" + RINKEY_VERSION_WSTR;
    EnsureDirTreeW(targetDir);
    std::wstring targetExe = targetDir + L"\\RinKey.exe";

    WIN32_FILE_ATTRIBUTE_DATA fad = {};
    if (GetFileAttributesExW(targetExe.c_str(), GetFileExInfoStandard, &fad)) {
        ULONGLONG existingSize = (static_cast<ULONGLONG>(fad.nFileSizeHigh) << 32) | fad.nFileSizeLow;
        if (existingSize == resSize) {
            outExtractedPath = targetExe;
            return true;
        }
    }

    // PID-isolated temporary file prevents concurrent double-click race conditions
    std::wstring tmpExe = targetExe + L"." + std::to_wstring(GetCurrentProcessId()) + L".tmp";
    HANDLE hFile = CreateFileW(tmpExe.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (hFile == INVALID_HANDLE_VALUE) {
        if (FileExistsW(targetExe)) {
            outExtractedPath = targetExe;
            return true;
        }
        return false;
    }

    DWORD written = 0;
    BOOL ok = WriteFile(hFile, pBytes, resSize, &written, nullptr);
    CloseHandle(hFile);
    if (!ok || written != resSize) {
        DeleteFileW(tmpExe.c_str());
        return false;
    }

    if (!MoveFileExW(tmpExe.c_str(), targetExe.c_str(), MOVEFILE_REPLACE_EXISTING)) {
        DeleteFileW(tmpExe.c_str());
        if (FileExistsW(targetExe)) {
            outExtractedPath = targetExe;
            return true;
        }
        return false;
    }

    outExtractedPath = targetExe;
    return true;
}

// Standard Win32 CommandLineToArgvW-compatible argument quoting
static std::wstring QuoteWin32Arg(const std::wstring& arg) {
    if (!arg.empty() && arg.find_first_of(L" \t\n\v\"") == std::wstring::npos) {
        return arg;
    }
    std::wstring out = L"\"";
    for (auto it = arg.begin(); ; ++it) {
        size_t numBackslashes = 0;
        while (it != arg.end() && *it == L'\\') {
            ++it;
            ++numBackslashes;
        }
        if (it == arg.end()) {
            out.append(numBackslashes * 2, L'\\');
            break;
        } else if (*it == L'"') {
            out.append(numBackslashes * 2 + 1, L'\\');
            out.push_back(L'"');
        } else {
            out.append(numBackslashes, L'\\');
            out.push_back(*it);
        }
    }
    out.push_back(L'"');
    return out;
}

static std::wstring GetForwardedArgs(bool& outWaitForExit, bool& outSilent) {
    outWaitForExit = false;
    outSilent = false;
    int argc = 0;
    LPWSTR* argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    if (!argv) return L"";
    std::wstring joined;
    for (int i = 1; i < argc; ++i) {
        std::wstring a = argv[i];
        if (_wcsicmp(a.c_str(), L"--selftest") == 0 || _wcsicmp(a.c_str(), L"--ui-snapshot") == 0) {
            outWaitForExit = true;
        }
        if (_wcsicmp(a.c_str(), L"--silent") == 0) {
            outSilent = true;
        }
        if (!joined.empty()) joined.push_back(L' ');
        joined += QuoteWin32Arg(a);
    }
    LocalFree(argv);
    return joined;
}

static int LaunchTargetRinKey(const std::wstring& targetExe, const std::wstring& args, bool waitForExit, const std::wstring& copyReportToDir, const std::wstring& customDotNetRoot = L"") {
    CloseStatusWindow();
    if (!customDotNetRoot.empty()) {
        SetEnvironmentVariableW(L"DOTNET_ROOT", customDotNetRoot.c_str());
    }
    std::wstring workDir = GetParentDirW(targetExe);

    STARTUPINFOW si = {};
    si.cb = sizeof(STARTUPINFOW);
    PROCESS_INFORMATION pi = {};
    std::wstring cmdLine = QuoteWin32Arg(targetExe);
    if (!args.empty()) cmdLine += L" " + args;

    if (!CreateProcessW(targetExe.c_str(), &cmdLine[0], nullptr, nullptr, FALSE, 0, nullptr, workDir.c_str(), &si, &pi)) {
        return 1;
    }

    int exitCode = 0;
    if (waitForExit) {
        WaitForSingleObject(pi.hProcess, INFINITE);
        DWORD code = 0;
        GetExitCodeProcess(pi.hProcess, &code);
        exitCode = static_cast<int>(code);
        std::wstring srcReport = workDir + L"\\selftest_report.txt";
        if (!copyReportToDir.empty() && _wcsicmp(workDir.c_str(), copyReportToDir.c_str()) != 0 && FileExistsW(srcReport)) {
            CopyFileW(srcReport.c_str(), (copyReportToDir + L"\\selftest_report.txt").c_str(), FALSE);
        }
    }
    CloseHandle(pi.hThread);
    CloseHandle(pi.hProcess);
    return exitCode;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    std::wstring selfExe = GetExePathW();
    std::wstring selfDir = GetParentDirW(selfExe);
    bool waitForExit = false;
    bool silentFlag = false;
    std::wstring forwardArgs = GetForwardedArgs(waitForExit, silentFlag);

    // Only if Universal CRT itself (ucrtbase.dll) is absent (unpatched Win7/8.1), auto-install VC++ Redist before Path 1/3
    if (!HasUniversalCrt() && !IsWineEnvironment()) {
        if (!silentFlag) {
            ShowStatusWindow(L"Phát hiện máy thiếu Universal CRT (Visual C++ Runtime).\nĐang tự động tải và cài đặt ngầm...");
        }
        std::wstring vcTmp = GetTempDirPathW() + L"rinkey_vc_redist_x64.exe";
        if (DownloadFileAuto(L"https://aka.ms/vs/17/release/vc_redist.x64.exe", vcTmp)) {
            RunProcessWait(vcTmp, L"/install /quiet /norestart", true);
            DeleteFileW(vcTmp.c_str());
        }
    }

    // Path 1: Self-Contained Portable folder already extracted for THIS exact version -> 0ms launch!
    std::wstring localFullDir = selfDir + L"\\RinKey_Portable_Full";
    std::wstring localFullExe = localFullDir + L"\\RinKey.exe";
    std::wstring localVerMarker = localFullDir + L"\\.rinkey_version";
    auto HasMatchingVersionMarker = [&](const std::wstring& markerPath) -> bool {
        HANDLE hf = CreateFileW(markerPath.c_str(), GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (hf == INVALID_HANDLE_VALUE) return false;
        char buf[64] = {};
        DWORD readBytes = 0;
        BOOL ok = ReadFile(hf, buf, sizeof(buf) - 1, &readBytes, nullptr);
        CloseHandle(hf);
        if (!ok || readBytes == 0) return false;
        std::string cur(buf, readBytes);
        while (!cur.empty() && (cur.back() == '\r' || cur.back() == '\n' || cur.back() == ' ')) cur.pop_back();
        std::string expected;
        for (const wchar_t* p = RINKEY_VERSION_WSTR; *p; ++p) expected.push_back(static_cast<char>(*p));
        return cur == expected;
    };
    auto WriteVersionMarker = [&](const std::wstring& markerPath) {
        HANDLE hf = CreateFileW(markerPath.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (hf == INVALID_HANDLE_VALUE) return;
        std::string ver;
        for (const wchar_t* p = RINKEY_VERSION_WSTR; *p; ++p) ver.push_back(static_cast<char>(*p));
        DWORD written = 0;
        WriteFile(hf, ver.data(), static_cast<DWORD>(ver.size()), &written, nullptr);
        CloseHandle(hf);
    };
    if (FileExistsW(localFullExe) && HasMatchingVersionMarker(localVerMarker)) {
        return LaunchTargetRinKey(localFullExe, forwardArgs, waitForExit, selfDir);
    }

    std::wstring appDataBase = GetEnvVarW(L"LOCALAPPDATA");
    if (!appDataBase.empty() && appDataBase.back() != L'\\' && appDataBase.back() != L'/') appDataBase.push_back(L'\\');
    std::wstring fallbackFullDir = appDataBase.empty() ? L"" : (appDataBase + L"RinKey\\Portable_Full_" + RINKEY_VERSION_WSTR);
    if (!fallbackFullDir.empty() && FileExistsW(fallbackFullDir + L"\\RinKey.exe")) {
        return LaunchTargetRinKey(fallbackFullDir + L"\\RinKey.exe", forwardArgs, waitForExit, selfDir);
    }

    // Path 2: System already has .NET 8.0 Windows Desktop Runtime installed -> extract cached core & 0ms launch!
    std::wstring customDotNetRoot;
    std::wstring extractedCore;
    if (ResolveDotNet8DesktopRuntime(customDotNetRoot) && ExtractEmbeddedCoreExe(extractedCore)) {
        return LaunchTargetRinKey(extractedCore, forwardArgs, waitForExit, selfDir, customDotNetRoot);
    }

    // Path 3: Companion RinKey_Setup_<ver>.exe is in the same folder -> extract 100% self-contained .NET 8 portable folder (works OFFLINE!)
    std::wstring companionSetup = selfDir + L"\\RinKey_Setup_" + RINKEY_VERSION_WSTR + L".exe";
    if (FileExistsW(companionSetup)) {
        if (!silentFlag) {
            ShowStatusWindow(L"Máy chưa cài sẵn .NET 8 — đang trích xuất bộ chạy độc lập tự chứa .NET 8 (2 giây, không ghi Registry)...");
        }
        std::wstring outDir = IsDirWritableW(selfDir) || fallbackFullDir.empty() ? localFullDir : fallbackFullDir;
        std::wstring targetFullExe = outDir + L"\\RinKey.exe";
        std::wstring setupArgs = L"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /SKIPPREREQS=1 /PORTABLE=1 /DIR=" + QuoteWin32Arg(outDir);
        bool extractedOk = RunProcessWait(companionSetup, setupArgs, false);
        if (!extractedOk || !FileExistsW(targetFullExe)) {
            std::wstring fallbackArgs = L"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SKIPPREREQS=1 /PORTABLE=1 /DIR=" + QuoteWin32Arg(outDir);
            extractedOk = RunProcessWait(companionSetup, fallbackArgs, false);
        }
        if (extractedOk && FileExistsW(targetFullExe)) {
            WriteVersionMarker(outDir + L"\\.rinkey_version");
            return LaunchTargetRinKey(targetFullExe, forwardArgs, waitForExit, selfDir);
        }
    }

    // Path 4: Standalone RinKey_Portable_<ver>.exe on a brand-new Windows PC without .NET 8 and without companion Setup exe!
    // Automatically download & silently install missing VC++ Redist + Microsoft .NET 8.0 Windows Desktop Runtime!
    if (!HasFullVcRedist() && !IsWineEnvironment()) {
        if (!silentFlag) {
            ShowStatusWindow(L"Phát hiện máy mới thiếu Microsoft Visual C++ 2015-2022 Runtime.\nĐang tự động tải và cài đặt ngầm...");
        }
        std::wstring vcTmp = GetTempDirPathW() + L"rinkey_vc_redist_x64.exe";
        if (DownloadFileAuto(L"https://aka.ms/vs/17/release/vc_redist.x64.exe", vcTmp)) {
            RunProcessWait(vcTmp, L"/install /quiet /norestart", true);
            DeleteFileW(vcTmp.c_str());
        }
    }

    bool hasDotNet8 = ResolveDotNet8DesktopRuntime(customDotNetRoot);
    if (!hasDotNet8) {
        if (!silentFlag) {
            ShowStatusWindow(L"Phát hiện máy mới chưa có .NET 8.0 Desktop Runtime.\nĐang tự động tải từ Microsoft và cài đặt ngầm cho máy...");
        }
        std::wstring dnTmp = GetTempDirPathW() + L"rinkey_windowsdesktop_runtime_8_x64.exe";
        if (DownloadFileAuto(L"https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe", dnTmp)) {
            if (!silentFlag) {
                ShowStatusWindow(L"Đang cài đặt ngầm Microsoft .NET 8.0 Desktop Runtime (vui lòng chờ giây lát)...");
            }
            RunProcessWait(dnTmp, L"/install /quiet /norestart", true);
            DeleteFileW(dnTmp.c_str());
        }
        hasDotNet8 = ResolveDotNet8DesktopRuntime(customDotNetRoot);
    }

    if (hasDotNet8 && ExtractEmbeddedCoreExe(extractedCore)) {
        return LaunchTargetRinKey(extractedCore, forwardArgs, waitForExit, selfDir, customDotNetRoot);
    }

    CloseStatusWindow();
    std::wstring errTitle = std::wstring(L"RinKey v") + RINKEY_VERSION_WSTR + L" — Hỗ trợ máy mới";
    std::wstring errBody = std::wstring(L"Không thể tự động tải .NET 8.0 Desktop Runtime (vui lòng kiểm tra kết nối mạng hoặc để file RinKey_Setup_") + RINKEY_VERSION_WSTR + L".exe cùng thư mục để chạy Offline không cần mạng!).";
    if (!silentFlag) {
        MessageBoxW(nullptr, errBody.c_str(), errTitle.c_str(), MB_OK | MB_ICONWARNING);
    }
    return 1;
}
