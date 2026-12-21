# Synk

The native Windows editor runs rules locally. Open Phone & devices for the shared editor.

## Build a workflow

1. Open **Synk.exe** and choose **New workflow** (Ctrl+N). Enter a name and select what starts the workflow.
2. Choose a mobile button, daily schedule, keyboard shortcut, file event, USB device, unlock, app launch or Windows sign-in. Choose **Set up trigger** and review its options. **Choose later** opens a blank draft instead.
3. Click **Add trigger**, then use **+** to append actions. Click a node to edit it. Removing an action reconnects its neighbors.
4. **Test flow** performs the actions immediately, even when paused. **Save flow** (Ctrl+S) persists the workflow. Save before switching workflows or starting a new one (Ctrl+N).
5. Drag nodes to reposition them. Drag empty space to pan, scroll to zoom, click the percentage to fit or choose **Arrange** to straighten the chain. Position does not change execution order.

Use the pencil beside the title, **F2**, or **Rename workflow** in the sidebar’s right-click menu. You can also edit the title and press Enter. A saved workflow’s new name is stored immediately. Use **Save flow** for new drafts and changes to the graph.

Right-click a saved workflow in **My workflows** to duplicate or delete it. **Duplicate workflow** makes an independent, disabled copy of the last saved version beside the original. **Delete workflow** asks for confirmation. Both commands act on the workflow you clicked, even when another one is open.

Templates are unsaved examples. The activity button shows recent results. The sidebar pause button suspends automatic execution for this session. Closing hides the window. Double-click the tray icon to reopen or right-click to exit.

## Connect nodes and branch

Open **Templates → ••• → Try If / Else example** for a disabled draft. The schedule and unlock triggers feed a single decision. The schedule follows True and the unlock event follows False. **Test flow** lets you choose which trigger to simulate. This runs real actions, even on a disabled draft.

- Start with **Add trigger**. Use **+ Trigger** for additional independent entry points. Drag each right-hand output dot to the input dot on the left of an action or decision. Several outputs can share an input. Each event starts its own run.
- Click the **+** on the right edge of a trigger, action or decision to add a new branch. Drag from that same output to another card to add a parallel path. Existing connections stay in place. To run steps in sequence, connect the output of the first action to the next.
- Drag a wire to a new destination or onto blank canvas to detach it. Click a wire to disconnect it from a menu. Drag a free input back to an output to connect in reverse. For an input with one wire, drag it to another output to change its source. Press **Esc** to cancel a drag.
- **If / Else** checks file or folder existence, trigger type, file name or extension, running apps, USB connection state, local time, and weekday or weekend. Event-specific comparisons are false for unrelated event types. Add checks with **+ AND** or **+ OR**. AND runs first, so A OR B AND C means A OR (B AND C).
- Green is True and coral is False. Each output can start several parallel branches or remain empty to end that path. Duplicate wires and loops are blocked.
- Open **Templates → ••• → Try parallel example** for a disabled draft. The schedule starts a decision and a three-second timer together. A step with several incoming wires runs once after all active paths to it finish. A failed action blocks its dependent steps, including shared steps. Other branches continue.
- Use **Arrange** to lay out the graph. Connect or remove unused nodes before enabling. Existing linear workflows load with their steps connected in their original order.

## Actions

Use **+** after any node. **Run command** is also available from the toolbar and the canvas menu. **Run now** starts the selected command or script once, even if automations are paused. **Add action** adds it to the current workflow without running it. Save the workflow to enable automatic execution.

| Action | What it does |
| --- | --- |
| Launch app | Search the Windows Apps folder. The list is loaded on demand and includes desktop and Store apps. Refresh after installing an app. Use Browse .exe for portable programs. |
| Run command | Run one Windows Command Prompt line. Start in defaults to your user profile. |
| Run Python script | Choose a .py file. Optionally select a specific python.exe, including one in a virtual environment. The default uses the Windows py launcher or a local Python installation on PATH. Start in defaults to the script folder. |
| Open file or Open folder | Use the default file association or File Explorer. |
| Create folder | Create a directory including missing parents. Use {date} for a dated name. |
| Copy incoming file | For a file event, copy the matching file to an existing destination. Duplicates receive numbered names. Avoid copy loops between watched folders. Test flow asks for a sample file. |
| Notification or Copy text | Display a message or replace clipboard text. Available substitutions include {date}, {time}, {file} and {name}. |
| Wait | Delay this branch by 1 to 86,400 seconds. |
| Play sound | Play a local WAV file and wait for playback to end. |

Use **Show console** for scripts that ask for input. **Wait for success** skips subsequent actions if the command or script returns a nonzero exit code. **Continue immediately** only checks that the process started. Pausing stops pending steps, not external programs already launched. Only run trusted commands, scripts and files. Commands are saved locally as plain text. Avoid putting secrets in them.

### A working Python example

Choose **Run Python script** and select `examples\log_event.py`, or enter this in **Run command** when installed at the original location.

```cmd
py "A:\Synk\Source\examples\log_event.py"
```

The example appends a timestamp and event description to `examples\activity.txt`. It does not send anything online. Scripts can read the incoming file path from `os.getenv("TRIGGERN7_FILE")`, and USB details from `TRIGGERN7_USB` and `TRIGGERN7_EDGE`. Read these as data in your script. Synk does not insert event text into shell commands.

### Automation ideas

- Back up lecture notes. Watch Downloads for `*.pdf`, copy each incoming file to a separate College folder, then show `Copied {name}`.
- Start a coding session. Use a shortcut to launch VS Code, open a project folder and start a server command with **Continue immediately**.
- Run a daily report. Schedule a Python script, wait for success, then open its output file.

## Startup and local storage

Automatic startup is off by default. New startup triggers offer **Windows sign-in** first.

- **Windows sign-in** runs after you log into your account, including after a restart. Enable and save the workflow to launch Synk in the tray. Unlocking an existing session uses the separate **Windows unlocked** event.
- **Synk app launches** runs every time the process starts, including manual launches and automatic sign-in launches. Reopening the tray window does not trigger a run. This choice alone does not start the app with Windows.
- **Priority** starts matching workflows ahead of ordinary startup workflows. It respects day and time filters. Actions can overlap, so completion order can differ.
- If any enabled sign-in trigger has Priority on, Synk uses one current-user Task Scheduler task with no added delay. It runs at normal user permissions, including on battery. Otherwise enabled sign-in workflows use the current user's Windows Run key. Both launch the current executable with the --sign-in argument. Windows controls the actual launch time.
- Disable or delete the last enabled sign-in workflow to remove its registration before moving the executable.

Only choose trusted executables. Apps started by a workflow can use the network independently.

## Build and test

See the build instructions in README.md.

Rules live in %LOCALAPPDATA%\AutomationHub\rules.json with the previous version in rules.json.bak. Treat this file as trusted configuration. Activity is session-only.

## First version limits

Watches are nonrecursive. A creation event can occur before copying finishes. File workflows group events within three seconds unless a step uses the incoming file, a command or Python. Those workflows run per matching event. Avoid rules that launch programs that write into the watched folder. Re-enable a rule if its drive disconnects. Daily timers require the app to be running and may drift after sleep, clock changes or daylight saving transitions. Apps and documents launch without waiting for them to close. Commands and scripts wait for success by default. A failure stops dependent actions. Events missed while the app is closed are not replayed.

## Typography

Inter is bundled in the executable for offline use. See [Inter license](../windows/editor/assets/fonts/LICENSE.txt). No system font installation is needed.

## Templates and combining workflows

- Right-click the canvas or use the toolbar's **•••** menu to save the current graph as a named template. You can also right-click a saved workflow to copy its saved version. Templates live in `templates.json` next to the rules file and never run on their own.
- Right-click a template to use or delete it. **Templates → ••• → Restore starter templates** adds missing starters without overwriting existing names.
- Choose **Combine workflows** and click at least two saved workflows in execution order. Click a selection again to remove it. For simple chains you can keep the first trigger and append the actions, or keep each graph and all its triggers. Branching workflows retain their graphs. The combined result is a disabled draft. Save current edits before creating the draft. Enable and save it when ready. Existing workflows keep their current state, so disable any originals you no longer want running.
- Right-click a node to edit it or duplicate or remove an action. Escape dismisses the options menu.

## Custom events

Choose **Add trigger → Event trigger**. The builder supports folder changes, session unlock, USB devices and global keyboard shortcuts. You can limit triggers to weekdays or weekends. For non-daily triggers you can also set a local time window. The start is inclusive and the end exclusive. An overnight window checks the weekday at the actual event time.

- **USB device** listens for connect, disconnect or either. Match any USB interface, a specific Windows device interface path or a model (vendor/product). Choose an attached device or record a change. Windows may give a device without a unique serial a new identity on another port. Device IDs are filters, not proof of identity. Avoid attaching sensitive actions to a USB event.
- **Keyboard shortcut** uses Windows RegisterHotKey with repeat suppression. Press Record event, then use Ctrl, Alt or Win plus a letter, digit or function key, optionally with Shift. Windows and other applications can reserve combinations. An enabled shortcut is global while the engine is running. Multiple workflows can share it. Pause all to release registered shortcuts.
- **Record event** listens for one USB change or a shortcut in the focused editor. It stops after capture, Esc, loss of focus or 30 seconds. It does not record text, run a keyboard hook, or save an event history. While listening, USB and shortcut events go to the recorder instead of firing workflows. Review the result, choose Done, add actions and save the workflow. Selected device IDs and key combinations are stored locally with the workflow or template.
- The event engine shares Windows USB notifications and hotkey registrations. There is no background device scan. Scheduled rules use timers, file rules use FileSystemWatcher and unlock rules use session notifications. This version has built-in event sources, not a third-party plugin interface.
