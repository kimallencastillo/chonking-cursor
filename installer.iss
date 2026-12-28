; Builds ChonkingCursorSetup.exe with Inno Setup 6 (https://jrsoftware.org/isinfo.php).
; Build ChonkingCursor.exe first. From WSL, bash tools/build-installer.sh does both.

#define Major
#define Minor
#define Rev
#define Revision
#expr GetVersionComponents("ChonkingCursor.exe", Major, Minor, Rev, Revision)
#define Version Str(Major) + "." + Str(Minor) + "." + Str(Rev)

[Setup]
; Never change the AppId: it is how a new setup finds the copy already installed.
AppId={{6F0B7A52-3C1D-4E8B-9D57-2A4C8E91B6F3}
AppName=Chonking Cursor
AppVersion={#Version}
AppVerName=Chonking Cursor {#Version}
AppPublisher=Allen
AppPublisherURL=https://github.com/kimallencastillo/chonking-cursor
VersionInfoVersion={#Version}
; Installs for this user only, so Windows asks for no administrator password and the app can update itself.
PrivilegesRequired=lowest
DefaultDirName={autopf}\Chonking Cursor
DisableProgramGroupPage=yes
OutputDir=.
OutputBaseFilename=ChonkingCursorSetup
SetupIconFile=icon.ico
UninstallDisplayIcon={app}\ChonkingCursor.exe
UninstallDisplayName=Chonking Cursor
AppMutex=ChonkingCursorSingleInstance
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: desktopicon; Description: "Add a desktop shortcut"; Flags: unchecked
Name: startup; Description: "Start with Windows"; Flags: unchecked

[Files]
Source: "ChonkingCursor.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Chonking Cursor"; Filename: "{app}\ChonkingCursor.exe"
Name: "{autodesktop}\Chonking Cursor"; Filename: "{app}\ChonkingCursor.exe"; Tasks: desktopicon
Name: "{userstartup}\Chonking Cursor"; Filename: "{app}\ChonkingCursor.exe"; Tasks: startup

[Run]
Filename: "{app}\ChonkingCursor.exe"; Description: "Start Chonking Cursor"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Left behind by the app's own updates.
Type: files; Name: "{app}\ChonkingCursor.exe.old"
Type: files; Name: "{app}\ChonkingCursor.exe.new"

[Code]
// A running pet is asked to close, which puts the normal pointer back. Versions up to 1.4.0 do not
// understand the request; for them AppMutex above asks the user to close it.
procedure Quit(Exe: String);
var
  Code: Integer;
begin
  Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function InitializeSetup(): Boolean;
begin
  ExtractTemporaryFile('ChonkingCursor.exe');
  Quit(ExpandConstant('{tmp}\ChonkingCursor.exe'));
  Result := True;
end;

function InitializeUninstall(): Boolean;
begin
  Quit(ExpandConstant('{app}\ChonkingCursor.exe'));
  Result := True;
end;
