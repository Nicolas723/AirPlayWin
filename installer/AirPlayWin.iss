; AirPlayWin installer (Inno Setup 6). Built by tools/package.py --installer:
;   ISCC /DAppVersion=x.y.z /DSourceDir=<dist\AirPlayWin> /DOutputDir=<dist> installer\AirPlayWin.iss

#ifndef AppVersion
  #define AppVersion "1.4.2"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\AirPlayWin"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
AppId={{A2171AAE-9B6F-4FEF-B9F4-5A7561BE8604}
AppName=AirPlayWin
AppVersion={#AppVersion}
AppVerName=AirPlayWin {#AppVersion}
AppPublisher=Nicolas Baron Ortiz
AppPublisherURL=https://github.com/Nicolas723/AirPlayWin
AppSupportURL=https://github.com/Nicolas723/AirPlayWin/issues
AppUpdatesURL=https://github.com/Nicolas723/AirPlayWin/releases
AppComments=Receptor AirPlay para Windows: duplicar pantalla, música y archivos desde el iPhone
DefaultDirName={autopf}\AirPlayWin
DefaultGroupName=AirPlayWin
DisableProgramGroupPage=yes
DisableDirPage=no
LicenseFile={#SourceDir}\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=AirPlayWin-{#AppVersion}-setup
SetupIconFile=..\src\AirPlayWin\Assets\app.ico
UninstallDisplayIcon={app}\AirPlayWin.exe
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
; admin: needed to add the Windows Firewall rule for the receiver
PrivilegesRequired=admin
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "Iniciar AirPlayWin con Windows (en la bandeja)"; GroupDescription: "Opciones:"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\AirPlayWin"; Filename: "{app}\AirPlayWin.exe"
Name: "{group}\Desinstalar AirPlayWin"; Filename: "{uninstallexe}"
Name: "{autodesktop}\AirPlayWin"; Filename: "{app}\AirPlayWin.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "AirPlayWin"; \
  ValueData: """{app}\AirPlayWin.exe"" --autostart"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
; firewall: allow the receiver (AirPlay ports are dynamic) and the file-sharing web server
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""AirPlayWin"""; Flags: runhidden; StatusMsg: "Configurando el firewall..."
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""AirPlayWin"" dir=in action=allow program=""{app}\AirPlayWin.exe"" enable=yes profile=any"; Flags: runhidden
Filename: "{app}\AirPlayWin.exe"; Description: "{cm:LaunchProgram,AirPlayWin}"; Flags: nowait postinstall skipifsilent
; silent auto-update launched by the app (/autoupdate=1): reopen the new version
Filename: "{app}\AirPlayWin.exe"; Flags: nowait runasoriginaluser; Check: IsAutoUpdate

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""AirPlayWin"""; Flags: runhidden; RunOnceId: "RemoveFirewallRule"

[UninstallDelete]
Type: files; Name: "{localappdata}\AirPlayWin\gst-registry.bin"

[Code]
function IsAutoUpdate: Boolean;
begin
  Result := ExpandConstant('{param:autoupdate|0}') = '1';
end;
