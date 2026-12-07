; =====================================================================
; RinKey - Bộ cài đặt chuẩn Windows (Inno Setup 6 — Tự đồng bộ VERSION)
; Copyright © Tiến Phạm - Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai
; Facebook: https://www.facebook.com/rinnpham.81/
; =====================================================================
#ifndef MyAppVersion
  #define RinVersionPath AddBackslash(SourcePath) + "..\VERSION"
  #if FileExists(RinVersionPath)
    #define VersionFile FileOpen(RinVersionPath)
    #define MyAppVersion Trim(FileRead(VersionFile))
    #expr FileClose(VersionFile)
  #else
    #define MyAppVersion "2.8.2"
  #endif
#endif
#define MyAppName "RinKey"
#define MyAppPublisher "Tiến Phạm - Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai"
#define MyAppURL "https://www.facebook.com/rinnpham.81/"
#define MyAppExeName "RinKey.exe"

[Setup]
AppId={{B4F62C90-8E21-4B8F-9C3A-1D5E7F8A2B11}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppCopyright=Copyright © Tiến Phạm - Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\dist
#ifndef MyAppArch
  #define MyAppArch "x64"
#endif
#if MyAppArch == "x86"
OutputBaseFilename=RinKey_Setup_{#MyAppVersion}_x86
ArchitecturesAllowed=x86compatible x64compatible
#else
OutputBaseFilename=RinKey_Setup_{#MyAppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
SetupIconFile=..\src\RinKey\Assets\RinKey.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=force
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Tạo biểu tượng RinKey ngoài màn hình Desktop"; GroupDescription: "Tùy chọn bổ sung:"
Name: "startupicon"; Description: "Tự động khởi động RinKey cùng Windows (khuyên dùng)"; GroupDescription: "Tùy chọn bổ sung:"

[Files]
Source: "..\publish\win-{#MyAppArch}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\Gỡ cài đặt {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "RinKey"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: startupicon
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: binary; ValueName: "RinKey"; ValueData: "02 00 00 00 00 00 00 00 00 00 00 00"; Flags: uninsdeletevalue; Tasks: startupicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--replace"; Description: "Khởi chạy {#MyAppName} {#MyAppVersion} ngay sau khi cài đặt"; Flags: nowait postinstall skipifsilent

[Code]
function RegisterWindowMessageW(lpString: string): Cardinal;
  external 'RegisterWindowMessageW@user32.dll stdcall';

function PostMessageW(hWnd: HWND; Msg: Cardinal; wParam: Longint; lParam: Longint): BOOL;
  external 'PostMessageW@user32.dll stdcall';

function IsRinKeyRunning(): Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if Exec(ExpandConstant('{cmd}'), '/C tasklist /FI "IMAGENAME eq RinKey.exe" 2>nul | find /I "RinKey.exe" >nul', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Result := (ResultCode = 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ExitMsg: Cardinal;
  ResultCode: Integer;
  ErrorCode: Integer;
begin
  // Step 1: Politely ask any running RinKey (even elevated Admin v2.5.0+) to exit cleanly via UIPI-allowed message
  ExitMsg := RegisterWindowMessageW('RINKEY_EXIT_FOR_UPDATE_V2');
  if ExitMsg <> 0 then
  begin
    PostMessageW($FFFF, ExitMsg, 0, 0);
    Sleep(400);
  end;

  // Step 2: Standard taskkill for same-privilege processes
  if IsRinKeyRunning() then
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM RinKey.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(300);
  end;

  // Step 3: If an older elevated Admin RinKey (e.g., v2.2.0) is STILL running, request elevated taskkill so upgrade succeeds!
  if IsRinKeyRunning() then
  begin
    ShellExec('runas', ExpandConstant('{sys}\taskkill.exe'), '/F /IM RinKey.exe', '', SW_HIDE, ewWaitUntilTerminated, ErrorCode);
    Sleep(400);
  end;

  Result := '';
end;
