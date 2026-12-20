[Setup]
AppId=Synk.N7.Desktop
AppName=Synk
AppVersion=1.2.0-beta.1
AppPublisher=N7
VersionInfoVersion=1.2.0.0
AppSupportURL=https://github.com/Nawanshu07/Synk-by-N7/issues
AppUpdatesURL=https://github.com/Nawanshu07/Synk-by-N7/releases
DefaultDirName={localappdata}\Programs\Synk
DefaultGroupName=Synk
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=..\brand\Synk.ico
WizardImageFile=..\build\welcome.bmp
WizardSmallImageFile=..\build\header.bmp
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Synk.exe
OutputDir=..\dist
OutputBaseFilename=Synk-Setup-x64
Compression=lzma2/normal
SolidCompression=yes
AppMutex=Local\AutomationWorkflowHub47831
CloseApplications=no
RestartApplications=no
UsePreviousTasks=yes

[Messages]
WelcomeLabel1=Welcome to Synk
WelcomeLabel2=Install Synk for your Windows account to build workflows and connect your Android phone.%n%nClose any running copy of Synk before continuing. Your workflows and phone pairing will be preserved.

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "..\build\portable\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\Synk"; Filename: "{app}\Synk.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Synk"; Filename: "{app}\Synk.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Synk.exe"; Description: "Launch Synk"; Flags: postinstall nowait skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  Client: String;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then begin
    SuppressibleMsgBox('Install .NET Framework 4.8 or later before installing Synk.', mbError, MB_OK, IDOK);
    exit;
  end;
  Client := 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := RegValueExists(HKLM32, Client, 'pv') or RegValueExists(HKCU, Client, 'pv');
  if not Result then
    SuppressibleMsgBox('Install Microsoft Edge WebView2 Runtime from https://developer.microsoft.com/microsoft-edge/webview2/ and run setup again.', mbError, MB_OK, IDOK);
end;
