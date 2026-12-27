[Setup]
AppId=TGPrism.StepErrrr
AppName=TG Prism
AppVersion=0.1.0
DefaultDirName={localappdata}\Programs\TG Prism
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22621
UninstallDisplayIcon={app}\TGPrism.exe
SetupIconFile=..\App\Prism.ico
OutputDir=..\artifacts
OutputBaseFilename=TGPrism-0.1.0-x64-Setup
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
AppMutex=Local\TGPrism,Local\TGPrismDemo
[Files]
Source: "..\artifacts\portable\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{userprograms}\TG Prism"; Filename: "{app}\TGPrism.exe"
[Run]
Filename: "{app}\TGPrism.exe"; Description: "Open TG Prism"; Flags: nowait postinstall skipifsilent
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "TGPrism"; Flags: dontcreatekey uninsdeletevalue
[Code]
procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
 if Step = usPostUninstall then
  if SuppressibleMsgBox('Remove TG Prism local account data, settings and vault? This does not revoke the Telegram session remotely.', mbConfirmation, MB_YESNO, IDNO) = IDYES then begin
   DelTree(ExpandConstant('{localappdata}\TGPrism'),True,True,True);
   DelTree(ExpandConstant('{localappdata}\TGPrism.Demo'),True,True,True);
  end;
end;
