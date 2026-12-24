; Installer, for Inno Setup 6.7 or later. empaquetar.ps1 calls it with /DVersion and /DOrigen (folder with the files).
; It installs for the current user, without administrator permission: the app updates itself and saves its settings in its own folder.
#define Id "{6D0B5C0E-6C0B-4C55-9C35-0E1B7F5A2C41}"

[Setup]
AppId={{#Id}
AppName=OpenClips
AppVersion={#Version}
AppPublisher=SharkyCodeAndMore
AppPublisherURL=https://github.com/SharkyCodeAndMore/OpenClips
AppSupportURL=https://github.com/SharkyCodeAndMore/OpenClips/issues
VersionInfoVersion={#Version}
DefaultDirName={code:Carpeta}
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableDirPage=no
UsePreviousTasks=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
CloseApplications=no
WizardStyle=modern dark
SetupIconFile={#Origen}\OpenClips.ico
UninstallDisplayIcon={app}\OpenClips.exe
UninstallDisplayName=OpenClips
OutputBaseFilename=OpenClips-Setup
OutputDir={#SourcePath}\dist
Compression=lzma2/max
SolidCompression=yes
ShowLanguageDialog=auto

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[CustomMessages]
en.Arranque=Open OpenClips when the PC starts
es.Arranque=Abrir OpenClips al prender la PC
fr.Arranque=Ouvrir OpenClips au démarrage du PC
en.Borrar=Do you also want to delete your OpenClips settings?%n%nYour clips stay where they are either way.
es.Borrar=¿Quieres borrar también tus ajustes de OpenClips?%n%nTus clips se quedan donde están de cualquier forma.
fr.Borrar=Veux-tu aussi supprimer tes réglages OpenClips ?%n%nTes clips restent où ils sont dans tous les cas.

[Tasks]
Name: "arranque"; Description: "{cm:Arranque}"
Name: "escritorio"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Origen}\OpenClips.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Origen}\ffmpeg.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Origen}\licencias\*"; DestDir: "{app}\licencias"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\OpenClips"; Filename: "{app}\OpenClips.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\OpenClips"; Filename: "{app}\OpenClips.exe"; WorkingDir: "{app}"; Tasks: escritorio

[Run]
Filename: "{app}\OpenClips.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,OpenClips}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\OpenClips.exe"; Parameters: "--cerrar"; RunOnceId: "Cerrar"

[UninstallDelete]
Type: files; Name: "{app}\OpenClips.exe.anterior"
Type: files; Name: "{app}\OpenClips.exe.nueva"
Type: files; Name: "{app}\actualizar.txt"

[Code]
const
  Arranque = 'Software\Microsoft\Windows\CurrentVersion\Run';

// What Windows opens at startup, even if the file is already gone.
function Anotado(): String;
var s: String;
begin
  Result := '';
  if RegQueryStringValue(HKCU, Arranque, 'OpenClips', s) then Result := RemoveQuotes(s);
end;

// The same, only if it exists.
function Actual(): String;
begin
  Result := Anotado();
  if not FileExists(Result) then Result := '';
end;

// Whoever used the ZIP and opens it with Windows keeps their folder, and with it their settings.
function Carpeta(Param: String): String;
begin
  Result := ExpandConstant('{autopf}\OpenClips');
  if Actual() <> '' then Result := ExtractFileDir(Actual());
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  // When updating, respect whether it already opened with Windows.
  if (CurPageID = wpSelectTasks) and FileExists(ExpandConstant('{app}\config.json')) and (Actual() = '') then
    WizardSelectTasks('!arranque');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var r: Integer;
begin
  Result := '';
  ExtractTemporaryFile('OpenClips.exe');
  Exec(ExpandConstant('{tmp}\OpenClips.exe'), '--cerrar "' + ExpandConstant('{app}\OpenClips.exe') + '"', '', SW_HIDE, ewWaitUntilTerminated, r);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    if WizardIsTaskSelected('arranque') then
      RegWriteStringValue(HKCU, Arranque, 'OpenClips', '"' + ExpandConstant('{app}\OpenClips.exe') + '"')
    else
      RegDeleteValue(HKCU, Arranque, 'OpenClips');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var d: String;
begin
  if CurUninstallStep <> usPostUninstall then exit;
  d := ExpandConstant('{app}');
  if CompareText(ExtractFileDir(Anotado()), d) = 0 then RegDeleteValue(HKCU, Arranque, 'OpenClips');
  if FileExists(d + '\config.json') and (SuppressibleMsgBox(CustomMessage('Borrar'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then begin
    DeleteFile(d + '\config.json'); DeleteFile(d + '\config.json.danado');
    DeleteFile(d + '\openclips.log'); DeleteFile(d + '\openclips.log.1'); DeleteFile(d + '\pruebas.txt');
    RemoveDir(d);
  end;
end;
