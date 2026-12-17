#ifndef PayloadDir
  #error PayloadDir must point to the verified portable payload
#endif
#ifndef ReleaseDir
  #error ReleaseDir must point to the releases directory
#endif
#ifndef AppVersion
#define AppVersion "0.3.4"
#endif

[Setup]
AppId=Phonxic.Floatube
AppName=Floatube
AppVersion={#AppVersion}
AppVerName=Floatube {#AppVersion}
AppPublisher=Phonxic
AppPublisherURL=https://github.com/Phonxic/Floatube
AppSupportURL=https://github.com/Phonxic/Floatube/issues
DefaultDirName={code:DefaultInstallDir}
DefaultGroupName=Floatube
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#ReleaseDir}
OutputBaseFilename=Floatube-v{#AppVersion}-win-x64-Setup
SetupIconFile={#PayloadDir}\程式檔案\Assets\floatube.ico
UninstallDisplayIcon={app}\程式檔案\Assets\floatube.ico
UninstallDisplayName=Floatube {#AppVersion}
UninstallFilesDir={app}\程式檔案\Uninstall
VersionInfoVersion={#AppVersion}.0
VersionInfoDescription=Floatube 安裝程式
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
DisableReadyPage=no

[Languages]
Name: "chinesetraditional"; MessagesFile: "ChineseTraditional.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "建立桌面捷徑"; GroupDescription: "捷徑："; Flags: checkedonce
Name: "nativebridge"; Description: "設定 Chrome 與 Floatube 的連接（擴充功能仍需在 Chrome 載入一次）"; GroupDescription: "Chrome 擴充功能："; Flags: checkedonce

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Excludes: "程式檔案\Data\*,*.log,com.floatube.player.json,previous-registration-*.json"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Floatube\Floatube"; Filename: "{app}\Floatube.exe"; WorkingDir: "{app}"; IconFilename: "{app}\程式檔案\Assets\floatube.ico"
Name: "{autoprograms}\Floatube\解除安裝 Floatube"; Filename: "{uninstallexe}"
Name: "{autoprograms}\Floatube\Chrome 擴充功能資料夾"; Filename: "{app}\Chrome擴充功能\extension"
Name: "{autoprograms}\Floatube\Chrome 擴充功能安裝說明"; Filename: "{app}\Chrome擴充功能\安裝說明.txt"
Name: "{autodesktop}\Floatube"; Filename: "{app}\Floatube.exe"; WorkingDir: "{app}"; IconFilename: "{app}\程式檔案\Assets\floatube.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\Floatube.exe"; Description: "啟動 Floatube"; Flags: nowait postinstall skipifsilent
Filename: "{app}\Chrome擴充功能\安裝說明.txt"; Description: "查看 Chrome 擴充功能安裝說明"; Flags: shellexec postinstall skipifsilent unchecked

[UninstallDelete]
Type: files; Name: "{app}\Chrome擴充功能\connection\com.floatube.player.json"
Type: files; Name: "{app}\程式檔案\Uninstall\previous-native-connection.ini"

[Code]
const
  NativeKey = 'Software\Google\Chrome\NativeMessagingHosts\com.floatube.player';

function DefaultInstallDir(Param: String): String;
begin
  if DirExists('D:\') then
    Result := 'D:\Apps\Floatube'
  else
    Result := ExpandConstant('{localappdata}\Programs\Floatube');
end;

function NativeManifestPath: String;
begin
  Result := ExpandConstant('{app}\Chrome擴充功能\connection\com.floatube.player.json');
end;

function ConnectionBackupPath: String;
begin
  Result := ExpandConstant('{app}\程式檔案\Uninstall\previous-native-connection.ini');
end;

function JsonEscape(Value: String): String;
begin
  StringChangeEx(Value, '\', '\\', True);
  StringChangeEx(Value, '"', '\"', True);
  Result := Value;
end;

procedure RegisterNativeConnection;
var
  Previous, Manifest, Executable: String;
  HadPrevious: Boolean;
begin
  HadPrevious := RegQueryStringValue(HKCU, NativeKey, '', Previous);
  if (not HadPrevious) or (CompareText(Previous, NativeManifestPath) <> 0) then begin
    if HadPrevious then
      SetIniString('Connection', 'HadPrevious', '1', ConnectionBackupPath)
    else
      SetIniString('Connection', 'HadPrevious', '0', ConnectionBackupPath);
    SetIniString('Connection', 'PreviousPath', Previous, ConnectionBackupPath);
  end;
  Executable := ExpandConstant('{app}\程式檔案\Floatube.exe');
  Manifest := '{"name":"com.floatube.player","description":"Floatube YouTube desktop player",' +
    '"path":"' + JsonEscape(Executable) + '","type":"stdio",' +
    '"allowed_origins":["chrome-extension://dklehebgcmjkpfckijndndmoahdokddc/"]}';
  if not SaveStringToFile(NativeManifestPath, Utf8Encode(Manifest), False) then
    RaiseException('無法寫入 Chrome 連接設定。');
  if not RegWriteStringValue(HKCU, NativeKey, '', NativeManifestPath) then
    RaiseException('無法設定目前使用者的 Chrome 連接。');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('nativebridge') then
    RegisterNativeConnection;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Current, Previous: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  if RegQueryStringValue(HKCU, NativeKey, '', Current) and
     (CompareText(Current, NativeManifestPath) = 0) then begin
    Previous := GetIniString('Connection', 'PreviousPath', '', ConnectionBackupPath);
    if (GetIniString('Connection', 'HadPrevious', '0', ConnectionBackupPath) = '1') and
       (Previous <> '') and FileExists(Previous) then
      RegWriteStringValue(HKCU, NativeKey, '', Previous)
    else begin
      RegDeleteValue(HKCU, NativeKey, '');
      RegDeleteKeyIfEmpty(HKCU, NativeKey);
    end;
  end;
end;
