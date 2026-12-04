; NOVA Control setup (Inno Setup 6). Build with Kaynak\Paketle.ps1.
; Installs NovaControl.exe to Program Files and, only when missing, the ViGEmBus and HidHide drivers.
; Uninstall removes the app's scheduled task, its HidHide entries and its startup entry; drivers stay (other apps use them).

#define AppName "NOVA Control"
#define AppExe "NovaControl.exe"
#define AppVersion GetVersionNumbersString(AddBackslash(SourcePath) + "..\..\" + AppExe)
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr ParseVersion(AddBackslash(SourcePath) + "..\..\" + AppExe, VerMajor, VerMinor, VerRev, VerBuild)
#define AppShortVersion Str(VerMajor) + "." + Str(VerMinor) + (VerRev > 0 ? "." + Str(VerRev) : "")
#define ViGEmFile "ViGEmBus_1.22.0_x64_x86_arm64.exe"
#define HidHideFile "HidHide_1.5.230_x64.exe"

[Setup]
AppId={{6F3C2A8E-4B1D-4E7A-9C55-2D8B7E1F0A93}
AppName={#AppName}
AppVersion={#AppShortVersion}
AppVerName={#AppName} {#AppShortVersion}
AppPublisher=NOVA Control (bağımsız proje, Fantech ile ilişkisi yoktur)
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} kurulumu
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\..\Yayin
OutputBaseFilename=NovaControl-Setup-{#AppShortVersion}
SetupIconFile=..\NovaControl.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=force
RestartApplications=no

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
turkish.InstallViGEm=Sanal Xbox kolu sürücüsü (ViGEmBus) kuruluyor...
english.InstallViGEm=Installing the virtual Xbox controller driver (ViGEmBus)...
turkish.InstallHidHide=Kol gizleme sürücüsü (HidHide) kuruluyor...
english.InstallHidHide=Installing the controller hiding driver (HidHide)...
turkish.DriverFailed=%1 kurulamadı (kod %2). NOVA Control yine de kuruldu; bu sürücüyü daha sonra elle kurabilirsin.
english.DriverFailed=%1 could not be installed (code %2). NOVA Control is installed anyway; you can install this driver manually later.
turkish.DeleteSettings=Ayarlar ve profiller de silinsin mi?%n%nHayır dersen yeniden kurduğunda kaldığın yerden devam eder.
english.DeleteSettings=Also delete settings and profiles?%n%nChoose No to keep them for a later reinstall.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\..\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\Kullanim.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\Usage.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\vendor\SDL3-LICENSE.txt"; DestDir: "{app}\Lisanslar"; Flags: ignoreversion
Source: "..\vendor\ViGEmClient-LICENSE.txt"; DestDir: "{app}\Lisanslar"; Flags: ignoreversion
Source: "ViGEmBus-LICENSE.txt"; DestDir: "{app}\Lisanslar"; Flags: ignoreversion
Source: "HidHide-LICENSE.txt"; DestDir: "{app}\Lisanslar"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}\Lisanslar"; DestName: "NovaControl-LICENSE.txt"; Flags: ignoreversion
Source: "surucu\{#ViGEmFile}"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedViGEm
Source: "surucu\{#HidHideFile}"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedHidHide

[Registry]
; The app starts in the language picked here until the user chooses another one in the app.
Root: HKLM; Subkey: "SOFTWARE\NOVA Control"; ValueType: string; ValueName: "Language"; ValueData: "{language}"; Flags: uninsdeletekey

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{app}\{#AppExe}"; Parameters: "--kaldir"; Flags: runhidden waituntilterminated; RunOnceId: "NovaControlCleanup"

[Code]
var
  RestartNeeded: Boolean;
  ViGEmMissing, HidHideMissing: Boolean;

function ServiceExists(const Name: String): Boolean;
begin
  Result := RegKeyExists(HKLM64, 'SYSTEM\CurrentControlSet\Services\' + Name);
end;

function InitializeSetup(): Boolean;
begin
  ViGEmMissing := not ServiceExists('ViGEmBus');
  HidHideMissing := not ServiceExists('HidHide');
  Result := True;
end;

function NeedViGEm(): Boolean;
begin
  Result := ViGEmMissing;
end;

function NeedHidHide(): Boolean;
begin
  Result := HidHideMissing;
end;

procedure StopApp();
var
  Code: Integer;
begin
  // The app hides to the tray on a normal close request, so stop it outright.
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopApp();
  Result := '';
end;

// Both installers are Advanced Installer bootstrappers: /exenoui hides their UI, /qn /norestart go to msiexec.
procedure InstallDriver(const FileName, Status, DisplayName: String);
var
  Code: Integer;
begin
  WizardForm.StatusLabel.Caption := Status;
  if not Exec(ExpandConstant('{tmp}\') + FileName, '/exenoui /qn /norestart', '', SW_HIDE, ewWaitUntilTerminated, Code) then
    Code := -1;
  if (Code = 3010) or (Code = 1641) then
    RestartNeeded := True
  else if Code <> 0 then
    SuppressibleMsgBox(FmtMessage(CustomMessage('DriverFailed'), [DisplayName, IntToStr(Code)]), mbError, MB_OK, IDOK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if ViGEmMissing then InstallDriver('{#ViGEmFile}', CustomMessage('InstallViGEm'), 'ViGEmBus');
    if HidHideMissing then
    begin
      InstallDriver('{#HidHideFile}', CustomMessage('InstallHidHide'), 'HidHide');
      // A fresh HidHide filter only reaches already-connected devices after a restart.
      if ServiceExists('HidHide') then RestartNeeded := True;
    end;
  end;
end;

function NeedRestart(): Boolean;
begin
  Result := RestartNeeded;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RunValue: String;
begin
  if CurUninstallStep = usUninstall then
    StopApp();
  if CurUninstallStep = usPostUninstall then
  begin
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'FantechNovaII_Light_V2', RunValue) then
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(RunValue)) > 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'FantechNovaII_Light_V2');
    if not UninstallSilent then
      if MsgBox(CustomMessage('DeleteSettings'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(ExpandConstant('{localappdata}\NovaII_Isik_V2'), True, True, True);
  end;
end;
