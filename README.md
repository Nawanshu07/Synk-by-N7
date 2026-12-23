# <img width="1024" height="1024" alt="image" src="https://github.com/user-attachments/assets/55adbc1f-da67-40fd-b3ab-de23306a5715" />
Synk by N7

Build workflows on Windows and run them from Android. Tap **Run** on your phone, or let a charger or Wi-Fi event start a workflow while your PC is awake.

**[Download Windows setup](https://github.com/Nawanshu07/Synk-by-N7/releases/download/v1.2/Synk-Windows-Setup.exe)** · **[Download Android APK](https://github.com/Nawanshu07/Synk-by-N7/releases/download/v1.2/Synk-Android.apk)** · [Release 1.2](https://github.com/Nawanshu07/Synk-by-N7/releases/tag/v1.2)

![Windows workflow editor with a daily schedule and two notifications](docs/screens/windows.png)

## Install and pair

1. **Windows** — Exit any running copy from the tray. Run **Synk-Windows-Setup.exe**, choose **Install**, then **Finish**.
2. **Android** — Install **Synk-Android.apk** from the release above. A copy also comes with Windows setup under **Devices → Show Android installer**.
3. **Pair** — On Windows, open **Devices → Internet → Show Android QR**. On your phone, tap **Scan QR code** and scan within two minutes. Keep the code private.
4. **Try it** — Open **Flows** on Android. Tap a workflow name to review its steps, then tap **Run**. Keep Synk running on the PC. Closing its window sends it to the tray.

Prefer a local connection? Choose **Same Wi-Fi** before showing the QR. [See connection options](#connect-the-android-app).

If your PC is offline, tap **Retry now** to keep the saved pairing. To connect to another computer, tap **Switch PC** at the bottom and confirm. This removes the old pairing and phone triggers.

## On your phone

| Flows | Phone triggers | Saved commands |
| :--- | :--- | :--- |
| ![Run a shared or Windows workflow](docs/screens/flows.png) | ![Choose a charger or Wi-Fi event](docs/screens/trigger.png) | ![Run a saved command and view its output](docs/screens/commands.png) |
| Tap a name to see the steps. | Choose an event and the PC action it starts. | Run inline after PC approval. Use **⋮** to edit or delete. |

## One Windows app, two workflow libraries

The main editor runs [Windows automations](docs/Automations.md) with time, file, startup, unlock, USB and shortcut triggers. It imports existing TriggerN7 rules once, disabled. Review the copies before enabling them and stop any corresponding originals. The original profile stays intact.

Open **Devices** to manage pairing. Open **Shared workflows** for the shared editor and remote controls. Windows-only rules stay local. To send an alert from one, choose **Notification → Also send to paired phone**. Closing the window hides it in the tray. Use **Exit** on the tray icon to stop the app or upgrade.

## Start a Windows automation from Android

Android opens **Flows**. Use **Run** to start a workflow or tap its name to see the graph. You can edit shared graphs here. Windows workflows have a read-only step view. For a custom automation, choose **Add trigger → Custom command**. Review and approve the workflow under **Devices** on Windows. Changing its steps requires fresh approval.

### Run automatically from a phone event

1. On Android, tap **Flows → Add trigger** and choose charger connected, charger disconnected, join Wi-Fi or leave Wi-Fi.
2. Wi-Fi detection needs precise location permission and Location enabled. Enter the exact network name or choose the current network. The name stays on your phone. Different routers can use the same name.
3. Choose a connected shared workflow or an enabled Windows workflow with a Mobile trigger. Shared workflows needing shutdown confirmation or interactive phone steps cannot run from a phone event.
4. Tap **Enable trigger**. Synk watches for the next transition, including while the app is in the background. The PC must be awake and reachable. Use Internet mode for leaving the local network. Unsent events expire after 30 seconds.
5. Tap the trigger title for its graph or the settings icon to edit, pause or remove it. Use **Pause all** in the Android notification to pause monitoring. Reopen Synk after reboot or if Android stops the service. A changed workflow may require review before it can run automatically again.

### Make a Windows workflow available to Android

On the PC choose **New workflow → Mobile trigger → Set up trigger → Add trigger**. Add a **Run command** action, for example `notepad.exe`. Review every connected action, turn on **Enabled**, choose **Save flow** and confirm **Allow and save**. Any phone paired to this PC can run the enabled workflow under your Windows account. Pause automations to suspend access or disable and save a workflow to remove it.

On Android open **CMD → Run from phone**, choose the workflow and confirm. CMD reports completion or failure. Check Activity on Windows for details. The phone selects a saved workflow and cannot supply command text. For command output on the phone, use quick commands and approved scripts.

## Interactive terminal on Android

1. Install both updates. For an older pairing, disconnect the phone on the
   PC, reset the phone connection and scan a new Android QR.
2. Compare the code on the phone with the one in Devices on the PC.
   If both match, click Approve CMD. This grants full command access as the
   Windows user running Synk, including file changes and shutdown.
3. On Android choose CMD > Open terminal > Connect to PC.
   No Windows username, password or OpenSSH installation is needed.
4. Keep Synk running. Devices > Revoke CMD closes the session and blocks new
   ones. Disconnect phone removes the pairing. Programs started may continue.
   Anyone using your unlocked phone can use approved access.

Synk binds approval to this pairing. Android Keystore signs a fresh challenge over the existing pinned HTTPS connection. A matching phone gets a Windows CMD session through node-pty. The session runs independently of workflow limits. Test on Windows with **node tests/paired-cmd.cjs**.

### Older pairings using SSH

OpenSSH setup is optional and off by default. It allows independent Windows logins and remains installed after uninstall. Running servers are left unchanged. Silent and portable installs skip this step. See [Microsoft OpenSSH Server](https://learn.microsoft.com/windows-server/administration/openssh/openssh_install_firstuse) for manual setup.

Synk reads the PC's public ECDSA or RSA host key through the existing pinned connection. The Android SSH client checks the server against those keys and asks for Windows credentials in a native dialog. A Windows Hello PIN cannot substitute for a password. This version requires password authentication and standard host key locations. If your PC requires keys, keep using approved actions. The mobile browser supports quick commands and workflows only.

On Android 9+ with a screen lock, select **Remember on this phone** during the first successful Windows sign-in. Synk encrypts the username and password locally with Android Keystore and binds them to the pairing and host keys. Anyone using the unlocked phone can tap **Connect to PC**. Use **Forget sign-in** while disconnected to remove saved credentials. The app clears them on local unpair, detected revocation or a rejected saved login.

Commands run with the Windows account's permissions. SSH is separate from workflow approvals, shutdown permission and pairing. Closing the terminal, changing tabs or backgrounding the Android app disconnects the client. Revoking Synk pairing does not disable the Windows SSH service or revoke Windows credentials. Remote programs may continue after disconnect. The terminal uses JSch and xterm.js.

## Personalize the Windows editor

Drag the sidebar edge or focus the divider and use the arrow keys. Double-click the divider or press Home while it is focused to restore its width. Choose **Aa** beside the logo to preview six fonts and three text sizes. **Reset** restores Inter and the default text size. Preferences are saved locally.

## Try a workflow in Shared workflows

Press **Run workflow** on **PC check-in**. New installations check Windows Update restart flags and log the result. Previously saved workflows keep their existing actions. If no phone is paired, Synk skips the message and says so in Run output.

- Select the workflow name to create, rename, switch or delete workflows.
- Drag a library item onto the canvas or use **+** on a node to append an action. Click a node to change its settings. Drag between ports to connect them. Drag an input onto blank canvas to disconnect it. In **Run script**, browse for a local .cmd or .bat file. Saving lets the paired phone run it.
- Start each workflow with one manual trigger. Each action has one parent. Branches run sequentially in connection order. A failure stops the run. Up to 40 nodes per workflow, 30 workflows and one active run are supported.
- Put `{{output}}` in a message or log entry to include the previous result. Open **Run output** for the current result.
- Both devices edit the same saved workspace. The phone displays the steps in execution order and shows each parent under its card. If both devices save at once, the first save wins. Reopen the latest version before retrying.

## Connect the Android app

1. Copy **Synk-Android.apk** to your Android phone and install it. This local debug build requires Android 8 or newer.
2. Update both apps. Keep the PC awake and Synk running. Disconnect any previous pairing on both devices.
3. On Windows open **Devices → Internet → Show Android QR**. Wait for the relay to connect. For local use select **Same Wi-Fi** and a trusted adapter instead. Only local mode opens port 47832 on that adapter.
4. Open Synk on Android, tap **Scan QR code**, and scan the PC screen within two minutes. Alternatively, use Copy link and paste it in the Android app. Keep this link private. It authorizes workflows, approved scripts, messages and run history.
5. Internet mode connects through a Cloudflare Worker over HTTPS and WSS. The QR supplies the AES-GCM key. The relay sees routing and traffic metadata. Keep both clocks accurate. Use **Pause internet access** to retain the pairing or **Disconnect phone** to revoke it. The relay hibernates when idle. Cloudflare Free limits can temporarily interrupt service. Local mode pins the PC certificate and needs a new pairing if the local address changes.
6. Use **Commands** on PC or **CMD** on Android. Search for an action or tap a quick command. Successful uses from both devices count toward the four Most used shortcuts.

## Browser alternative over the internet

The PC hosts the workspace. Keep it awake and leave Synk open. Browser pairing requires a private [Tailscale](https://tailscale.com/download) network and one phone browser.

1. Install Tailscale and sign in to the same private network on your PC and phone.
2. On your PC, open PowerShell and run the following command. Keep the terminal open. If Tailscale prompts for HTTPS setup, follow its setup link.

   ```powershell
   tailscale serve --https=8443 http://127.0.0.1:47831
   ```

3. On the PC, open **Devices** in Synk. Expand **Browser pairing over Tailscale**. Paste the printed HTTPS address including port 8443. Select **Create QR code** and scan it on your own phone within two minutes. The single-use link grants full access to your workflows, approved actions and run history. Keep it private.
4. Bookmark the page after pairing. The same browser keeps its access token. Reopen that page while the PC and Serve are running. When restarting the PC, reopen Synk and rerun the Serve command.
5. Use **Devices → Disconnect phone** to revoke access. To stop serving, press Ctrl+C in the PowerShell window. Use private [Tailscale Serve](https://tailscale.com/docs/reference/tailscale-cli/serve). Keep port 47831 off the public internet.

## What can run

**Shared workflows** support 12 command presets and trusted local batch files. Use **Commands → Approve script** on the PC to register an absolute .cmd or .bat path. The app runs approved files under the current Windows account from the System32 directory, with no input parameters. Use `%~dp0` inside a batch file for paths relative to the script. Limit execution to 30 seconds and 64 KB of command output. The app displays up to 1,800 characters per result. Changes to a registered file require revocation and reapproval. Only approve files whose contents, dependencies and directory you control. Never put passwords or keys in scripts or their output.

**Shutdown** from the phone is off by default. Enable it under **Devices** on the PC. Starting a shutdown needs confirmation and begins a 60-second countdown with a cancel button. Save your work before trying it. Exiting the app cancels an outstanding countdown.

**Phone** supports live notifications, vibration on compatible browsers and a small phone script with one command per line. Try adding **Phone script** followed by **Notify PC**. Leave the phone app or browser open. The default script returns the phone time, screen size and browser language. Supported commands are `time`, `screen`, `language` and `vibrate`. Vibration may require tapping the page first. Mobile browsers can suspend background tabs. Keep the phone app open for live notifications. The Android companion has a separate, interactive SSH client.

Keep the local phone-tls.json certificate and private key private. The PC stores workflows, approvals and recent output as local JSON in `%LOCALAPPDATA%\AutomationHub\workspace.json`. Treat this file and its backups as private. Exiting the app stops the local hub and interrupts active workflows. Any external programs a script started may continue.

## Development

- **src/** holds the shared editor and local server.
- **windows/** and **android/** contain the desktop host and Android companion.
- **brand/** contains the artwork. Open **brand/Synk Logo.html** to preview or save it.
- **scripts/** builds the artwork, editor and platform executables.
- **installer/** contains the Windows setup and packaging scripts.
- **docs/** and **tests/** hold the installation guide, previews and checks.

Use Node.js 24 x64, npm, Windows PowerShell, .NET Framework 4.8 and Inno Setup 6. The Android build uses Android Studio JBR, SDK platform 37.0, Build Tools 36.0.0 and ZXing Core 3.5.3. Run `npm ci` once, then `npm run package` for both platforms. Find the installers and guide in **dist/** and the portable ZIP and checksums in **dist/Extras/**. Keep the local Android signing key in **build/debug.keystore** private and backed up to allow updates.

For a single platform run `npm run build:windows` or `npm run build:android`. Intermediate files go to **build/**. The Windows app keeps its existing profile location and Android retains its package ID for upgrades.

Run `powershell -File scripts/windows.ps1 -Tests` to check the native editor with Python 3 installed. Run `npm test` for desktop and phone browser tests using Chromium or Edge. The tests use a temporary workspace and simulate shutdown. After packaging, run `.\tests\installer.ps1` for an isolated install, upgrade, launch and uninstall check.

## Internet relay source

The [Cloudflare Worker](worker/README.md) has its own directory and npm lockfile. Normal app builds use the existing deployment.
