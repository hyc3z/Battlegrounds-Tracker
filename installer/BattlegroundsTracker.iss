#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

#ifndef NumericVersion
  #define NumericVersion "0.1.0.0"
#endif

#ifndef BuildDir
  #define BuildDir "..\BattlegroundsTracker\bin\x64\Release"
#endif

#ifndef OutputDirPath
  #define OutputDirPath "..\release-artifacts"
#endif

#ifndef OutputBaseName
  #define OutputBaseName "BattlegroundsTracker-v" + AppVersion + "-win-x64-setup"
#endif

#define MyAppName "Battlegrounds Tracker"
#define MyAppExeName "BattlegroundsTracker.exe"
#define MyAppPublisher "hyc3z"
#define MyAppURL "https://github.com/hyc3z/Battlegrounds-Tracker"
#define MyAppUserModelId "com.battlegroundstracker.BattlegroundsTracker"

[Setup]
AppId={{8F6C4B3E-7D2A-4E91-B5C8-3A19F0E24D71}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppVerName={#MyAppName} {#AppVersion}
VersionInfoVersion={#NumericVersion}
VersionInfoProductName={#MyAppName}
VersionInfoProductTextVersion={#AppVersion}
VersionInfoDescription={#MyAppName} Installer
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\BattlegroundsTracker
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#OutputDirPath}
OutputBaseFilename={#OutputBaseName}
SetupIconFile=..\BattlegroundsTracker\Images\HearthstoneDeckTracker.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=no
CloseApplications=yes
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=no

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
chinesesimplified.AutoStartTask=开机自动启动（最小化到系统托盘）
english.AutoStartTask=Start automatically with Windows (minimized to tray)
chinesesimplified.RemoveUserDataPrompt=是否同时删除您的个人配置与对局统计数据（%APPDATA%\BattlegroundsTracker）？%n%n选择“否”可在重装或升级时保留历史战绩和设置。
english.RemoveUserDataPrompt=Do you also want to remove your personal settings and match history (%APPDATA%\BattlegroundsTracker)?%n%nClick "No" to keep your settings and stats for future installations.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "{cm:AutoStartTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#BuildDir}\*"; DestDir: "{app}"; Excludes: "*.pdb,*.xml.bak,config.xml,Logs\*,Crash Reports\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; AppUserModelID: "{#MyAppUserModelId}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; AppUserModelID: "{#MyAppUserModelId}"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "BattlegroundsTracker"; ValueData: """{app}\{#MyAppExeName}"" --autostart"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\HDTTools"
Type: filesandordirs; Name: "{app}\Logs"
Type: filesandordirs; Name: "{app}\Crash Reports"
Type: files; Name: "{app}\Crash report*.txt"
Type: dirifempty; Name: "{app}"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and (not WizardIsTaskSelected('autostart')) then
  begin
    RegDeleteValue(HKA, 'Software\Microsoft\Windows\CurrentVersion\Run', 'BattlegroundsTracker');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  UserDataDir: String;
begin
  if (CurUninstallStep = usPostUninstall) and (not UninstallSilent) then
  begin
    UserDataDir := ExpandConstant('{userappdata}\BattlegroundsTracker');
    if DirExists(UserDataDir) then
    begin
      if MsgBox(CustomMessage('RemoveUserDataPrompt'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(UserDataDir, True, True, True);
    end;
  end;
end;
