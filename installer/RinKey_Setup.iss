; =====================================================================
; RinKey - Bộ cài đặt chuẩn Windows 1-Click cho Máy Mới (Inno Setup 6)
; Tự động phát hiện, tải & cài ngầm Visual C++ Redistributable + .NET 8
; Copyright © Tiến Phạm
; Facebook: https://www.facebook.com/rinnpham.81/
; =====================================================================
#ifndef MyAppVersion
  #define RinVersionPath AddBackslash(SourcePath) + "..\VERSION"
  #if FileExists(RinVersionPath)
    #define VersionFile FileOpen(RinVersionPath)
    #define MyAppVersion Trim(FileRead(VersionFile))
    #expr FileClose(VersionFile)
  #else
    #define MyAppVersion "2.10.0"
  #endif
#endif
#define MyAppName "RinKey"
#define MyAppPublisher "Tiến Phạm"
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
AppCopyright=Copyright © Tiến Phạm
DefaultDirName={code:GetDefaultInstallDir}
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
LZMADictionarySize=65536
LZMANumFastBytes=273
LZMAUseSeparateProcess=yes
WizardStyle=modern
DisableWelcomePage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
CloseApplications=force
RestartApplications=no
Uninstallable=not IsPortableMode
CreateUninstallRegKey=not IsPortableMode
UsePreviousAppDir=no
DisableDirPage=no
#ifdef MySignTool
SignTool={#MySignTool}
SignedUninstaller=yes
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
SetupWindowTitle=Cài đặt %1
ButtonBack=< Quay lại
ButtonNext=Tiếp tục >
ButtonInstall=Cài đặt
ButtonFinish=Hoàn tất
ButtonCancel=Hủy
WizardSelectDir=Chọn thư mục cài đặt
SelectDirDesc=Chọn nơi cài đặt [name] trên máy tính của bạn.
WizardSelectTasks=Tùy chọn khởi chạy
SelectTasksDesc=Chọn các tiện ích bổ sung cho [name].
WizardReady=Sẵn sàng cài đặt
ReadyLabel1=Chương trình sẽ tự động tải & cài đủ thư viện nền tảng còn thiếu (nếu có) và cài đặt [name] vào máy tính.
WizardInstalling=Đang cài đặt
FinishedHeadingLabel=Hoàn tất cài đặt [name]
FinishedLabelNoIcons=Đã cài đặt thành công [name] vào máy tính.
FinishedLabel=Đã cài đặt thành công [name]. Bạn có thể sử dụng gõ Tiếng Việt ngay lập tức!

[Tasks]
Name: "desktopicon"; Description: "Tạo biểu tượng RinKey ngoài màn hình Desktop"; GroupDescription: "Tùy chọn bổ sung:"; Check: not IsPortableMode
Name: "startupicon"; Description: "Tự động khởi động RinKey cùng Windows (khuyên dùng)"; GroupDescription: "Tùy chọn bổ sung:"; Check: not IsPortableMode

[Files]
Source: "..\publish\win-{#MyAppArch}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Check: not IsPortableMode
Name: "{group}\Gỡ cài đặt {#MyAppName}"; Filename: "{uninstallexe}"; Check: not IsPortableMode
Name: "{code:GetDefaultDesktopDir}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; Check: not IsPortableMode

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "RinKey"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: startupicon; Check: not IsPortableMode
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: binary; ValueName: "RinKey"; ValueData: "02 00 00 00 00 00 00 00 00 00 00 00"; Flags: uninsdeletevalue; Tasks: startupicon; Check: not IsPortableMode

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--replace"; Description: "Khởi chạy {#MyAppName} {#MyAppVersion} ngay sau khi cài đặt"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""RinKey_AutoStart_Elevated"" /F"; Flags: runhidden; RunOnceId: "DeleteRinKeyElevatedTask"

[Code]
var
  DownloadPage: TDownloadWizardPage;
  PrereqsHandled: Boolean;

function IsPortableMode(): Boolean;
begin
  Result := (ExpandConstant('{param:PORTABLE|0}') = '1');
end;

function SkipPrereqCheck(): Boolean;
begin
  Result := (ExpandConstant('{param:SKIPPREREQS|0}') = '1');
end;

function ForcePrereqInstall(): Boolean;
begin
  Result := (ExpandConstant('{param:INSTALLPREREQS|0}') = '1');
end;

function IsWineEnvironment(): Boolean;
begin
  Result := RegKeyExists(HKEY_CURRENT_USER, 'Software\Wine') or
            RegKeyExists(HKEY_LOCAL_MACHINE, 'Software\Wine');
end;

function GetDefaultInstallDir(Param: string): string;
begin
  if IsPortableMode() then
    Result := ExpandConstant('{src}\{#MyAppName}_Portable')
  else if IsAdminInstallMode then
    Result := ExpandConstant('{commonpf}\{#MyAppName}')
  else
    Result := ExpandConstant('{localappdata}\Programs\{#MyAppName}');
end;

function GetDefaultDesktopDir(Param: string): string;
begin
  if IsAdminInstallMode then
    Result := ExpandConstant('{commondesktop}')
  else
    Result := ExpandConstant('{userdesktop}');
end;

function NeedsVcRedist(): Boolean;
var
  InstalledDword: Cardinal;
begin
  if SkipPrereqCheck() then
  begin
    Result := False;
    Exit;
  end;

  // Check Universal CRT + VC++ 2015-2022 Runtime DLLs required by CoreCLR & WPF native engine
  if not FileExists(ExpandConstant('{sys}\ucrtbase.dll')) then
  begin
    Result := True;
    Exit;
  end;

  if not FileExists(ExpandConstant('{sys}\vcruntime140.dll')) then
  begin
    Result := True;
    Exit;
  end;

  #if MyAppArch != "x86"
  if not FileExists(ExpandConstant('{sys}\vcruntime140_1.dll')) then
  begin
    Result := True;
    Exit;
  end;
  #endif

  // If all core CRT DLLs exist on disk (including Wine or updated Windows 10/11), check VC++ registry only if msvcp140.dll is also absent
  if not FileExists(ExpandConstant('{sys}\msvcp140.dll')) and not IsWineEnvironment() then
  begin
    InstalledDword := 0;
    #if MyAppArch == "x86"
    if not RegQueryDWordValue(HKEY_LOCAL_MACHINE, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x86', 'Installed', InstalledDword) then
      RegQueryDWordValue(HKEY_LOCAL_MACHINE, 'SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\x86', 'Installed', InstalledDword);
    #else
    RegQueryDWordValue(HKEY_LOCAL_MACHINE, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', InstalledDword);
    #endif
    if InstalledDword <> 1 then
    begin
      Result := True;
      Exit;
    end;
  end;

  Result := False;
end;

function HasDotNet8ValueInRegKey(const RootKey: Integer; const SubKey: string): Boolean;
var
  Names: TArrayOfString;
  I: Integer;
  Val: Cardinal;
begin
  Result := False;
  if RegGetValueNames(RootKey, SubKey, Names) then
  begin
    for I := 0 to GetArrayLength(Names) - 1 do
    begin
      if Copy(Names[I], 1, 2) = '8.' then
      begin
        Val := 0;
        if RegQueryDWordValue(RootKey, SubKey, Names[I], Val) and (Val = 1) then
        begin
          Result := True;
          Exit;
        end;
      end;
    end;
  end;
end;

function IsDotNet8DesktopInstalled(): Boolean;
var
  FindRec: TFindRec;
  SearchPattern: string;
begin
  Result := False;
  #if MyAppArch == "x86"
  SearchPattern := ExpandConstant('{commonpf32}\dotnet\shared\Microsoft.WindowsDesktop.App\8.*');
  #else
  SearchPattern := ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\8.*');
  #endif
  if FindFirst(SearchPattern, FindRec) then
  begin
    try
      repeat
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
        begin
          Result := True;
          Break;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;

  if not Result then
  begin
    #if MyAppArch == "x86"
    Result := HasDotNet8ValueInRegKey(HKEY_LOCAL_MACHINE, 'SOFTWARE\dotnet\Setup\InstalledVersions\x86\sharedfx\Microsoft.WindowsDesktop.App') or
              HasDotNet8ValueInRegKey(HKEY_LOCAL_MACHINE, 'SOFTWARE\WOW6432Node\dotnet\Setup\InstalledVersions\x86\sharedfx\Microsoft.WindowsDesktop.App');
    #else
    Result := HasDotNet8ValueInRegKey(HKEY_LOCAL_MACHINE, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App') or
              HasDotNet8ValueInRegKey(HKEY_LOCAL_MACHINE, 'SOFTWARE\WOW6432Node\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App');
    #endif
  end;
end;

function NeedsDotNet8Desktop(): Boolean;
begin
  if SkipPrereqCheck() or IsWineEnvironment() then
    Result := False
  else
    Result := not IsDotNet8DesktopInstalled();
end;

function EscapePsSingleQuote(const S: string): string;
begin
  Result := S;
  StringChangeEx(Result, '''', '''''', True);
end;

function DownloadFileWithFallback(const Url, DestPath: string): Boolean;
var
  ResultCode: Integer;
  CurlExe: string;
  PsCmd: string;
begin
  Result := False;
  DeleteFile(DestPath);

  // Channel 1: Windows built-in System32 curl.exe (fast TLS 1.2/1.3 with bounded timeout so offline PCs never stall)
  CurlExe := ExpandConstant('{sys}\curl.exe');
  if FileExists(CurlExe) then
  begin
    if Exec(CurlExe, '-fSL --connect-timeout 8 --max-time 25 --retry 1 -o "' + DestPath + '" "' + Url + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    begin
      if (ResultCode = 0) and FileExists(DestPath) then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;

  // Channel 2: PowerShell TLS 1.2 Invoke-WebRequest fallback (bounded TimeoutSec + apostrophe-safe escaping)
  PsCmd := '-NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; Invoke-WebRequest -TimeoutSec 15 -UseBasicParsing -Uri ''' + EscapePsSingleQuote(Url) + ''' -OutFile ''' + EscapePsSingleQuote(DestPath) + '''"';
  if Exec('powershell.exe', PsCmd, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    if (ResultCode = 0) and FileExists(DestPath) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

procedure RunSilentPrerequisiteInstaller(const ExePath, Args: string);
var
  ResultCode: Integer;
  ErrorCode: Integer;
begin
  if not FileExists(ExePath) then Exit;

  if IsAdminInstallMode() then
    Exec(ExePath, Args, '', SW_HIDE, ewWaitUntilTerminated, ResultCode)
  else
  begin
    // Prerequisite installers require UAC elevation; do NOT retry if user explicitly clicked No (ERROR_CANCELLED = 1223)
    if not ShellExec('runas', ExePath, Args, '', SW_HIDE, ewWaitUntilTerminated, ErrorCode) then
    begin
      if ErrorCode <> 1223 then
        Exec(ExePath, Args, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    end;
  end;
end;

procedure EnsureSystemPrerequisitesInstalled(const UseWizardUi: Boolean);
var
  WantVc, WantDotNet: Boolean;
  VcUrl, DotNetUrl: string;
  VcPath, DotNetPath: string;
begin
  if PrereqsHandled then
    Exit;
  PrereqsHandled := True;

  if IsPortableMode() or SkipPrereqCheck() or IsWineEnvironment() then
    Exit;

  // RinKey_Setup already bundles 100% self-contained .NET 8 + vcruntime140_cor3.dll!
  // Auto-install VC++ only if OS Universal CRT / VC++ runtime is genuinely missing on a bare fresh PC;
  // install global .NET 8 Desktop Runtime when /INSTALLPREREQS=1 is requested (e.g. 1-Click Fresh-PC script).
  WantVc := NeedsVcRedist();
  WantDotNet := ForcePrereqInstall() and NeedsDotNet8Desktop();

  if (not WantVc) and (not WantDotNet) then
    Exit;

  #if MyAppArch == "x86"
  VcUrl := 'https://aka.ms/vs/17/release/vc_redist.x86.exe';
  DotNetUrl := 'https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x86.exe';
  #else
  VcUrl := 'https://aka.ms/vs/17/release/vc_redist.x64.exe';
  DotNetUrl := 'https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe';
  #endif

  VcPath := ExpandConstant('{tmp}\vc_redist_{#MyAppArch}.exe');
  DotNetPath := ExpandConstant('{tmp}\windowsdesktop_runtime_8_{#MyAppArch}.exe');

  if UseWizardUi and (not WizardSilent()) and (DownloadPage <> nil) then
  begin
    DownloadPage.Clear;
    if WantVc then
      DownloadPage.Add(VcUrl, 'vc_redist_{#MyAppArch}.exe', '');
    if WantDotNet then
      DownloadPage.Add(DotNetUrl, 'windowsdesktop_runtime_8_{#MyAppArch}.exe', '');

    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        if DownloadPage.AbortedByUser then
          Exit;
        // Offline or proxy blocked: gracefully skip without stalling UI — self-contained RinKey still installs & runs!
      end;

      if WantVc and FileExists(VcPath) then
      begin
        DownloadPage.SetText('Đang tự động cài đặt Microsoft Visual C++ 2015-2022 Redistributable...', 'Chuẩn bị thư viện nền tảng cho máy mới');
        DownloadPage.SetProgress(70, 100);
        RunSilentPrerequisiteInstaller(VcPath, '/install /quiet /norestart');
      end;

      if WantDotNet and FileExists(DotNetPath) then
      begin
        DownloadPage.SetText('Đang tự động cài đặt Microsoft .NET 8.0 Windows Desktop Runtime...', 'Chuẩn bị thư viện nền tảng cho máy mới');
        DownloadPage.SetProgress(90, 100);
        RunSilentPrerequisiteInstaller(DotNetPath, '/install /quiet /norestart');
      end;
    finally
      DownloadPage.Hide;
    end;
  end
  else
  begin
    if WantVc and DownloadFileWithFallback(VcUrl, VcPath) then
      RunSilentPrerequisiteInstaller(VcPath, '/install /quiet /norestart');
    if WantDotNet and DownloadFileWithFallback(DotNetUrl, DotNetPath) then
      RunSilentPrerequisiteInstaller(DotNetPath, '/install /quiet /norestart');
  end;
end;

procedure InitializeWizard;
begin
  PrereqsHandled := False;
  DownloadPage := CreateDownloadPage(
    'Tự động tải & cài đặt thư viện còn thiếu trên máy mới',
    'RinKey đang tự động bổ sung các thành phần hệ thống Microsoft còn thiếu để phần mềm chạy ngay không cần tải thủ công...',
    nil);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and (not WizardSilent()) then
    EnsureSystemPrerequisitesInstalled(True);
end;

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
  // Step 0: In /SILENT or /VERYSILENT 1-click installs, auto-download & silently install any missing system prerequisites!
  if not PrereqsHandled then
    EnsureSystemPrerequisitesInstalled(False);

  if IsPortableMode() and not FileExists(ExpandConstant('{app}\{#MyAppExeName}')) then
  begin
    Result := '';
    Exit;
  end;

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
