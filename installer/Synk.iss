[Setup]
#ifdef SynkTest
AppId=Synk.N7.SetupTest
DefaultDirName={localappdata}\Programs\Synk-QA
DefaultGroupName=Synk-QA
OutputDir=..\build
OutputBaseFilename=Synk-QA
#else
AppId=Synk.N7.Desktop
DefaultDirName={localappdata}\Programs\Synk
DefaultGroupName=Synk
OutputDir=..\dist
OutputBaseFilename=Synk-Windows-Setup
AppMutex=Local\AutomationWorkflowHub47831
#endif
AppName=Synk
AppVersion=1.3.0-beta.16
AppPublisher=N7
VersionInfoVersion=1.3.0.16
AppSupportURL=https://github.com/Nawanshu07/Synk-by-N7/issues
AppUpdatesURL=https://github.com/Nawanshu07/Synk-by-N7/releases
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=..\brand\Synk.ico
WizardImageFile=..\build\welcome.bmp
WizardSmallImageFile=..\build\header.bmp
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=no
DisableFinishedPage=no
UninstallDisplayIcon={app}\Synk.exe
Compression=lzma2/normal
SolidCompression=yes
CloseApplications=no
RestartApplications=no

[Messages]
WizardReady=Install Synk
ReadyLabel1=Set up Synk for your Windows account. Your saved workflows and phone pairing will stay in place.
ReadyLabel2a=Choose Install to continue.
FinishedHeadingLabel=Synk is ready
FinishedLabel=To connect a phone, copy Synk-Android.apk to Android and install it. Then open Phone & devices in Synk on your PC to pair.

[Files]
Source: "..\build\MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy
Source: "..\build\portable\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\Synk"; Filename: "{app}\Synk.exe"; WorkingDir: "{app}"
Name: "{group}\Synk Android installer"; Filename: "{app}\Android"
#ifndef SynkTest
Name: "{userdesktop}\Synk"; Filename: "{app}\Synk.exe"; WorkingDir: "{app}"; Check: DesktopShortcutSelected
#endif

[Run]
Filename: "{app}\Synk.exe"; Description: "Launch Synk"; Flags: postinstall nowait skipifsilent
Filename: "{app}\Android"; Description: "Open the Android installer folder"; Flags: shellexec postinstall nowait skipifsilent unchecked

[Code]
var
  DesktopShortcut, EnableSSH: TNewCheckBox;

#include "..\build\openssh.iss"

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
  Problem: String;
begin
#ifndef SynkTest
  if (CurStep <> ssPostInstall) or WizardSilent or not EnableSSH.Checked then exit;
  WizardForm.StatusLabel.Caption := 'Setting up Windows OpenSSH Server...';
  if not ShellExec('runas', ExpandConstant('{sysnative}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoLogo -NoProfile -NonInteractive -EncodedCommand ' + OpenSSHCommand(),
    ExpandConstant('{win}'), SW_SHOW, ewWaitUntilTerminated, Code) then
    Problem := 'Administrator approval was cancelled or PowerShell could not start.'
  else case Code of
    0: exit;
    20: Problem := 'Restart Windows before retrying.';
    10: Problem := 'Check your internet connection and Windows Update access.';
    31: Problem := 'Existing firewall settings were preserved. Check SSH access with your administrator.';
    30: Problem := 'Windows could not configure the private network firewall rule.';
    40: Problem := 'Windows could not start SSH or enable automatic startup.';
    50: Problem := 'OpenSSH is not listening on TCP port 22.';
    else Problem := 'PowerShell returned code ' + IntToStr(Code) + '.';
  end;
  MsgBox('Synk installed, but the phone terminal needs attention.' + #13#10 + Problem +
    '  Exit Synk and run setup again to retry.', mbInformation, MB_OK);
#endif
end;

function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    SuppressibleMsgBox('Synk needs .NET Framework 4.8. Install it from https://dotnet.microsoft.com/download/dotnet-framework/net48 and reopen setup.', mbError, MB_OK, IDOK);
end;

procedure InitializeWizard;
begin
  DesktopShortcut := TNewCheckBox.Create(WizardForm);
  DesktopShortcut.Parent := WizardForm.ReadyPage;
  DesktopShortcut.Caption := 'Create a desktop shortcut';
  DesktopShortcut.Left := WizardForm.ReadyMemo.Left;
  DesktopShortcut.Width := WizardForm.ReadyMemo.Width;
  DesktopShortcut.Top := WizardForm.ReadyMemo.Top + WizardForm.ReadyMemo.Height - DesktopShortcut.Height;
  WizardForm.ReadyMemo.Height := WizardForm.ReadyMemo.Height - DesktopShortcut.Height - ScaleY(10);
  EnableSSH := TNewCheckBox.Create(WizardForm);
  EnableSSH.Parent := WizardForm.ReadyPage;
  EnableSSH.Caption := 'Enable separate SSH password login (optional, admin required)';
  EnableSSH.Left := DesktopShortcut.Left;
  EnableSSH.Width := DesktopShortcut.Width;
  EnableSSH.Top := DesktopShortcut.Top - DesktopShortcut.Height - ScaleY(5);
  EnableSSH.Checked := False;
  WizardForm.ReadyMemo.Height := WizardForm.ReadyMemo.Height - EnableSSH.Height - ScaleY(5);
  DesktopShortcut.Checked := FileExists(ExpandConstant('{userdesktop}\Synk.lnk'));
end;

function DesktopShortcutSelected(): Boolean;
begin
  Result := DesktopShortcut.Checked;
end;

function HasWebView(): Boolean;
var
  Client, Version: String;
begin
  Client := 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := (RegQueryStringValue(HKLM32, Client, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')) or
            (RegQueryStringValue(HKCU, Client, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0'));
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := 'Synk for Windows' + NewLine + Space + ExpandConstant('{app}') +
    NewLine + NewLine + 'Android companion included' + NewLine + Space +
    'Find the APK under Phone & devices.' + NewLine + NewLine +
    'QR pairing supports CMD without OpenSSH.' + NewLine + Space +
    'Optional OpenSSH allows separate Windows logins from the private local subnet and stays installed after Synk is removed.';
  if not HasWebView() then
    Result := Result + NewLine + NewLine + 'Microsoft WebView2 will need an internet connection.';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if HasWebView() then exit;
  if SuppressibleMsgBox('Synk needs Microsoft Edge WebView2. Download and install it now?', mbConfirmation, MB_YESNO, IDNO) = IDYES then begin
    ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
    if Exec(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'), '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      if HasWebView() then exit;
  end;
  Result := 'Install the WebView2 Runtime from https://developer.microsoft.com/microsoft-edge/webview2/ and retry setup.';
end;
