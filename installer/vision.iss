#ifndef AppVersion
  #define AppVersion "3.1.0"
#endif

#define AppName "Vision"
#define AppPublisher "Adam Osmański"
#define AppUrl "https://github.com/adamosmanski/Vision"
#define AppExe "Vision.exe"
#define FramesPort "5000"
#define DiscoveryPort "5001"

[Setup]
AppId={{1558DABA-E54F-4EA2-8396-BDFACDA4CD25}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\Vision.Desktop.Windows\Assets\appicon.ico
LicenseFile=..\LICENSE
OutputDir=..\artifacts
OutputBaseFilename=Vision-Setup-{#AppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
CloseApplications=yes
CloseApplicationsFilter=*.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "dutch"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "slovak"; MessagesFile: "compiler:Languages\Slovak.isl"
Name: "hungarian"; MessagesFile: "compiler:Languages\Hungarian.isl"

[CustomMessages]
RegisterCamera=Registering the virtual camera...
ConfigureFirewall=Configuring the firewall...
polish.RegisterCamera=Rejestruję kamerę wirtualną...
polish.ConfigureFirewall=Konfiguruję zaporę...
french.RegisterCamera=Enregistrement de la caméra virtuelle...
french.ConfigureFirewall=Configuration du pare-feu...
german.RegisterCamera=Virtuelle Kamera wird registriert...
german.ConfigureFirewall=Firewall wird konfiguriert...
spanish.RegisterCamera=Registrando la cámara virtual...
spanish.ConfigureFirewall=Configurando el firewall...
brazilianportuguese.RegisterCamera=Registrando a câmera virtual...
brazilianportuguese.ConfigureFirewall=Configurando o firewall...
italian.RegisterCamera=Registrazione della fotocamera virtuale...
italian.ConfigureFirewall=Configurazione del firewall...
czech.RegisterCamera=Registrace virtuální kamery...
czech.ConfigureFirewall=Nastavování brány firewall...
turkish.RegisterCamera=Sanal kamera kaydediliyor...
turkish.ConfigureFirewall=Güvenlik duvarı yapılandırılıyor...
japanese.RegisterCamera=仮想カメラを登録しています...
japanese.ConfigureFirewall=ファイアウォールを構成しています...
korean.RegisterCamera=가상 카메라를 등록하는 중...
korean.ConfigureFirewall=방화벽을 구성하는 중...
dutch.RegisterCamera=Virtuele camera registreren...
dutch.ConfigureFirewall=Firewall configureren...
slovak.RegisterCamera=Registruje sa virtuálna kamera...
slovak.ConfigureFirewall=Nastavuje sa brána firewall...
hungarian.RegisterCamera=A virtuális kamera regisztrálása...
hungarian.ConfigureFirewall=A tűzfal beállítása...

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\artifacts\pc\*"; DestDir: "{app}"; Excludes: "softcam.dll"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "..\artifacts\pc\softcam.dll"; DestDir: "{app}"; Flags: ignoreversion restartreplace uninsrestartdelete
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\third_party\softcam\LICENSE"; DestDir: "{app}\licenses"; DestName: "softcam-LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{sys}\regsvr32.exe"; Parameters: "/s ""{app}\softcam.dll"""; \
  StatusMsg: "{cm:RegisterCamera}"; Flags: runhidden waituntilterminated

Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (obraz)"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (wykrywanie)"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; \
  Parameters: "advfirewall firewall add rule name=""Vision (obraz)"" dir=in action=allow protocol=TCP localport={#FramesPort} profile=private program=""{app}\{#AppExe}"""; \
  StatusMsg: "{cm:ConfigureFirewall}"; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; \
  Parameters: "advfirewall firewall add rule name=""Vision (wykrywanie)"" dir=in action=allow protocol=UDP localport={#DiscoveryPort} profile=private program=""{app}\{#AppExe}"""; \
  Flags: runhidden waituntilterminated

Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: ShouldRelaunch

[UninstallRun]
Filename: "{app}\adb\adb.exe"; Parameters: "kill-server"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "StopAdb"
Filename: "{sys}\regsvr32.exe"; Parameters: "/u /s ""{app}\softcam.dll"""; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterSoftcam"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (obraz)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallFrames"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (wykrywanie)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallDiscovery"

[Code]
function ShouldRelaunch: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Adb: String;
  ResultCode: Integer;
begin
  Adb := ExpandConstant('{app}\adb\adb.exe');
  if FileExists(Adb) then
    Exec(Adb, 'kill-server', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;
