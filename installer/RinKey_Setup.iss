; =====================================================================
; RinKey - Bộ cài đặt chuẩn Windows (Inno Setup 6)
; Copyright © Tiến Phạm - Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai
; Facebook: https://www.facebook.com/rinnpham.81/
; =====================================================================
#ifndef MyAppVersion
  #define MyAppVersion "2.1.1"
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
OutputBaseFilename=RinKey_Setup_{#MyAppVersion}
SetupIconFile=..\src\RinKey\Assets\RinKey.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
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
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\Gỡ cài đặt {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "RinKey"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: startupicon
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: binary; ValueName: "RinKey"; ValueData: "02 00 00 00 00 00 00 00 00 00 00 00"; Flags: uninsdeletevalue; Tasks: startupicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Khởi chạy {#MyAppName} ngay sau khi cài đặt"; Flags: nowait postinstall skipifsilent
