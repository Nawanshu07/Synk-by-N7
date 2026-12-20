# Synk by N7

Build and run workflows between a Windows PC and an Android phone. Your PC hosts the workspace.

![Synk workflow editor](docs/desktop.png)

## One Windows app, two workflow libraries

The main editor runs [Windows automations](docs/Automations.md) with time, file, startup, unlock, USB and shortcut triggers. It imports existing TriggerN7 rules once, disabled. Review the copies before enabling them and stop any corresponding originals. The original profile stays intact.

Open **Phone & devices** for pairing, shared workflows and remote controls. Windows-only rules stay local. To send an alert from one, choose **Notification → Also send to paired phone**. Closing the window hides it in the tray. Use **Exit** on the tray icon to stop the app or upgrade.

## Install the preview

Download [Windows setup](https://github.com/Nawanshu07/Synk-by-N7/releases/download/v1.3.0-beta.1/Synk-Windows-Setup.exe) or the [Android APK](https://github.com/Nawanshu07/Synk-by-N7/releases/download/v1.3.0-beta.1/Synk-Android.apk) from the [1.3 beta release](https://github.com/Nawanshu07/Synk-by-N7/releases/tag/v1.3.0-beta.1).

1. Exit Synk if it is running. Open **Synk-Windows-Setup.exe** and choose **Install**, then **Finish**. You can add a desktop shortcut on the install screen.
2. Open **Synk** from Start. To install the companion, open **Phone & devices → Devices → Show Android installer** or search Start for **Synk Android installer**. The Windows package includes the APK.
3. Copy **Synk-Android.apk** to your phone and install it. Follow the pairing instructions below.

Use Windows 10 or 11 x64 with .NET Framework 4.8. If Microsoft Edge WebView2 is missing, setup offers to download it. Windows builds are unsigned and the Android preview is debug-signed.

For a portable copy, extract **Extras/Synk-Windows-Portable.zip** and run **Synk.exe** inside the extracted folder. Keep its files together. Both Windows versions use the same local data. Uninstalling leaves workflows and pairing in your Windows profile. Disconnect the phone in Devices first if you want to revoke access.

## Try a shared workflow in Phone & devices

Press **Run workflow** on **PC check-in**. The starter reads the Windows version and logs it. If no phone is paired, it skips the message and says so in Run output.

- Select the workflow name to create, rename, switch or delete workflows.
- Drag a library item onto the canvas or use **+** on a node to append an action. Click a node to change its settings. Pick **Run after** to move a branch, or drag between ports. Click a wire to disconnect it.
- Start each workflow with one manual trigger. Each action has one parent. Branches run sequentially in connection order. A failure stops the run. Up to 40 nodes per workflow, 30 workflows and one active run are supported.
- Put `{{output}}` in a message or log entry to include the previous result. Use the history button to see the last 30 runs.
- Both devices edit the same saved workspace. The phone displays the steps in execution order and shows each parent under its card. If both devices save at once, the first save wins. Reopen the latest version before retrying.

## Connect the Android app

1. Copy **Synk-Android.apk** to your Android phone and install it. This local debug build requires Android 8 or newer.
2. Keep Synk.exe running on the PC. Put both devices on the same trusted Wi-Fi. For private internet access, connect both to Tailscale and select its adapter in the next step.
3. Open **Phone & devices → Devices** on Windows, select the correct adapter, then choose **Show Android QR**. The PC opens TCP 47832 on that address for pairing. If Windows asks, allow access only on your trusted network.
4. Open Synk on Android, tap **Scan QR code**, and scan the PC screen within two minutes. Alternatively, use Copy link and paste it in the Android app. Keep this link private. It authorizes workflows, approved scripts, messages and run history.
5. The app saves the connection and verifies the PC certificate on later connections. If the network address changes or the certificate expires, disconnect the phone in Devices on Windows and create a new QR. Exiting the PC app stops the connection. Keep the phone app open for live actions.
6. Use **Commands** on PC or **CMD** on Android. Search for an action or tap a quick command. Successful uses from both devices count toward the four Most used shortcuts.

## Browser alternative over the internet

The PC hosts the workspace. Keep it awake and leave Synk open. Browser pairing requires a private [Tailscale](https://tailscale.com/download) network and one phone browser.

1. Install Tailscale and sign in to the same private network on your PC and phone.
2. On your PC, open PowerShell and run the following command. Keep the terminal open. If Tailscale prompts for HTTPS setup, follow its setup link.

   ```powershell
   tailscale serve --https=8443 http://127.0.0.1:47831
   ```

3. On the PC, open **Phone & devices → Devices** in Synk. Expand **Browser pairing over Tailscale**. Paste the printed HTTPS address including port 8443. Select **Create QR code** and scan it on your own phone within two minutes. The single-use link grants full access to your workflows, approved actions and run history. Keep it private.
4. Bookmark the page after pairing. The same browser keeps its access token. Reopen that page while the PC and Serve are running. When restarting the PC, reopen Synk and rerun the Serve command.
5. Use **Phone & devices → Devices → Disconnect phone** to revoke access. To stop serving, press Ctrl+C in the PowerShell window. Use private [Tailscale Serve](https://tailscale.com/docs/reference/tailscale-cli/serve). Keep port 47831 off the public internet.

## What can run

**Shared workflows** support 13 command presets and trusted local batch files. Use **Commands → Approve script** on the PC to register an absolute .cmd or .bat path. The app runs approved files under the current Windows account from the System32 directory, with no input parameters. Use `%~dp0` inside a batch file for paths relative to the script. Limit execution to 30 seconds and 64 KB of command output. The app displays up to 1,800 characters per result. Changes to a registered file require revocation and reapproval. Only approve files whose contents, dependencies and directory you control. Never put passwords or keys in scripts or their output.

**Shutdown** from the phone is off by default. Enable it under **Phone & devices → Devices** on the PC. Starting a shutdown needs confirmation and begins a 60-second countdown with a cancel button. Save your work before trying it. Exiting the app cancels an outstanding countdown.

**Phone** supports inbox messages, vibration on compatible browsers and a small phone script with one command per line. Try adding **Phone script** followed by **Notify PC**. Leave the phone app or browser open. The default script returns the phone time, screen size and browser language. Supported commands are `time`, `screen`, `language` and `vibrate`. Vibration may require tapping the page first. Mobile browsers can suspend background tabs. Only inbox messages queue while the phone is away. The Android companion uses the same editor. It has no background service or unrestricted remote shell.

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
