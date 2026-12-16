; Built by .github/workflows/release.yml:
;   ISCC /DAppVersion=1.2.3 /DArch=x64 /DSourceDir=<unpacked portable zip> /DOutputDir=<folder> PenguinTwitchBot.iss

#if Arch == "arm64"
  #define ArchitectureId "arm64"
#else
  #define ArchitectureId "x64compatible"
#endif

[Setup]
AppId={{7D0E1E0B-6F0C-4B5C-9C3B-2B7B1B6A4F52}
AppName=Penguin Twitch Bot
AppVersion={#AppVersion}
AppVerName=Penguin Twitch Bot {#AppVersion}
AppPublisher=Psychoboy
AppPublisherURL=https://github.com/Psychoboy/PenguinTwitchBot
AppSupportURL=https://github.com/Psychoboy/PenguinTwitchBot/issues
DefaultDirName={localappdata}\Programs\PenguinTwitchBot
DefaultGroupName=Penguin Twitch Bot
DisableProgramGroupPage=yes
; The bot updates itself, so it has to live in a folder the user can write to.
PrivilegesRequired=lowest
ArchitecturesAllowed={#ArchitectureId}
ArchitecturesInstallIn64BitMode={#ArchitectureId}
MinVersion=10.0.17763
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\..\PenguinTwitchBot\wwwroot\favicon.ico
UninstallDisplayIcon={app}\PenguinTwitchBot.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename=PenguinTwitchBot-Windows-{#Arch}-Setup

[Tasks]
Name: desktopicon; Description: "Create a &desktop shortcut"; Flags: unchecked
Name: startup; Description: "Start the bot when I &log in to Windows"; Flags: unchecked

[InstallDelete]
Type: filesandordirs; Name: "{app}\wwwroot\app"
Type: files; Name: "{app}\PenguinTwitchBot.Setup.*"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "\appsettings.json,\wwwroot\audio\*,\wwwroot\gifs\*"; Flags: recursesubdirs createallsubdirs ignoreversion
; The user's own settings and media live here too: never replace them, and leave them when uninstalling.
Source: "{#SourceDir}\appsettings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "{#SourceDir}\wwwroot\audio\*"; DestDir: "{app}\wwwroot\audio"; Flags: recursesubdirs onlyifdoesntexist uninsneveruninstall
Source: "{#SourceDir}\wwwroot\gifs\*"; DestDir: "{app}\wwwroot\gifs"; Flags: recursesubdirs onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{group}\Penguin Twitch Bot"; Filename: "{app}\PenguinTwitchBot.exe"; WorkingDir: "{app}"
Name: "{group}\Open Dashboard"; Filename: "http://localhost:5000"
Name: "{group}\Run Setup Again"; Filename: "{app}\PenguinTwitchBot.exe"; Parameters: "--setup"; WorkingDir: "{app}"
Name: "{group}\Documentation"; Filename: "https://github.com/Psychoboy/PenguinTwitchBot#readme"
Name: "{userdesktop}\Penguin Twitch Bot"; Filename: "{app}\PenguinTwitchBot.exe"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{userstartup}\Penguin Twitch Bot"; Filename: "{app}\PenguinTwitchBot.exe"; WorkingDir: "{app}"; Flags: runminimized; Tasks: startup

[Run]
Filename: "{app}\PenguinTwitchBot.exe"; Description: "Start Penguin Twitch Bot"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Files added by the bot's own updater are unknown to the uninstaller.
Type: files; Name: "{app}\PenguinTwitchBot*"
Type: files; Name: "{app}\installed-files.json"
Type: filesandordirs; Name: "{app}\Updater"
Type: filesandordirs; Name: "{app}\voices"
Type: filesandordirs; Name: "{app}\wwwroot\app"
Type: filesandordirs; Name: "{app}\wwwroot\help"
Type: filesandordirs; Name: "{app}\wwwroot\js"
Type: filesandordirs; Name: "{app}\wwwroot\css"
Type: filesandordirs; Name: "{app}\wwwroot\extension"

[Code]
function BotIsRunning: Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(ExpandConstant('{app}\PenguinTwitchBot.exe')) then
    Exit;
  try
    Stream := TFileStream.Create(ExpandConstant('{app}\PenguinTwitchBot.exe'), fmOpenReadWrite or fmShareExclusive);
    Stream.Free;
  except
    Result := True;
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and BotIsRunning do
    Result := SuppressibleMsgBox('Penguin Twitch Bot is still running. Close its window, then click Retry.',
      mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and DirExists(ExpandConstant('{app}')) then
    if SuppressibleMsgBox('Do you also want to delete your settings, database, backups and uploaded media?' + #13#10#13#10 +
      'They are in ' + ExpandConstant('{app}') + '. This cannot be undone.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(ExpandConstant('{app}'), True, True, True);
end;
