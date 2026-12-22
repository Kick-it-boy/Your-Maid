#define ReleaseDir "..\obj\Package"
#define MaidVersion GetStringFileInfo(ReleaseDir + "\Your-Maid.exe", "ProductVersion")
[Setup]
AppId={{4D3FA320-F002-42F1-A27D-4B69F118B280}
AppName=Your-Maid
AppVersion={#MaidVersion}
VersionInfoVersion={#MaidVersion}.0
DefaultDirName={localappdata}\Programs\Your-Maid
DefaultGroupName=Your-Maid
PrivilegesRequired=lowest
SetupArchitecture=x64
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.18362
WizardStyle=modern dynamic
SetupIconFile=..\Assets\Your-Maid.ico
UninstallDisplayIcon={app}\Your-Maid.exe
OutputDir=..\dist
OutputBaseFilename=Your-Maid-{#MaidVersion}-win-x64-offline
Compression=lzma2/fast
SolidCompression=no
DisableProgramGroupPage=yes
DisableDirPage=auto
ShowLanguageDialog=no
CloseApplications=yes
RestartApplications=no
ChangesAssociations=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "zhtw"; MessagesFile: "compiler:Languages\ChineseTraditional.isl"

Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "{#ReleaseDir}\update-manifest.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Skills\BuiltIn\*"; DestDir: "{app}\Skills\BuiltIn"; Flags: ignoreversion recursesubdirs
Source: "{#ReleaseDir}\Your-Maid.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Your-Maid.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "ReaderLicenses\*.txt"; DestDir: "{app}\Licenses\Readers"; Flags: ignoreversion
Source: "..\Runtime\llama\*"; DestDir: "{app}\Runtime\llama"; Flags: ignoreversion
Source: "{#CrtDir}\*.dll"; DestDir: "{app}\Runtime\llama"; Flags: ignoreversion
Source: "Apache-2.0.txt"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "Notices.txt"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\Models\Qwen3.5-4B-Q4_K_M.gguf"; DestDir: "{app}\Models"; Flags: ignoreversion nocompression

[Icons]
Name: "{userprograms}\Your-Maid"; Filename: "{app}\Your-Maid.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Your-Maid"; Filename: "{app}\Your-Maid.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[UninstallDelete]
Type: files; Name: "{app}\Your-Maid.Updater.exe"

[Run]
Filename: "{app}\Your-Maid.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,Your-Maid}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  ReleaseKey: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseKey) and (ReleaseKey >= 528040);
  if not Result then
    SuppressibleMsgBox('.NET Framework 4.8+ (Windows 10 1903+ / Windows 11)', mbError, MB_OK, IDOK);
end;
