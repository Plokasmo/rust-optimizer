# RUST OPTIMIZER user guide

[Project overview](https://github.com/Plokasmo/rust-optimizer) · [Binds and F1](#binds-and-f1) · [Troubleshooting](#errors-and-crashes)

This guide covers v3.8.2. The [v3.5.2 guide](https://github.com/Plokasmo/rust-optimizer/blob/v3.5.2/GUIDE.md) is available for older installations.

Graphics profiles, benchmarks, a crosshair editor, Steam settings and a wipe calendar for the Steam version of Rust on Windows x64. Requires .NET Framework 4.8.

[Download the latest release](https://github.com/Plokasmo/rust-optimizer/releases/latest) · [MIT license](LICENSE) · [Privacy policy](PRIVACY.md) · [Report a security issue](https://github.com/Plokasmo/rust-optimizer/security/advisories/new)

## Code signing policy

The current GitHub downloads are unsigned. The Microsoft Store edition is in preparation. Check the [code signing policy](https://github.com/Plokasmo/rust-optimizer/blob/main/SIGNING.md) for release controls and how to verify downloads.

## New engine beta

The [new engine](https://rust.facepunch.com/news/skin-deep/) uses the same Steam app as ordinary Rust. Run the new branch once and close it. The optimizer checks the installation that contains the selected `cfg/client.cfg`. Its native runtime and graphics defaults select a compact layout with **Play**, **Crosshair** and **Binds**. Use **Change file** if you have multiple installations.

- **Competitive** starts uncapped. It requests minimum detail, very low textures, zero debris, a 90° field of view and 1,500 m draw distance.
- **Balanced** starts with a paced FPS cap. It keeps your field of view and uses half-resolution textures and a little more object, terrain and foliage detail.

Both presets follow [STELIC’s Ferrite walkthrough](https://www.youtube.com/watch?v=UlskXKlYVbs&t=373s) for **Screen → VSync → Frame Pacing**, low global illumination, clouds and shadows, zero water detail and reflections, and no anti-aliasing or post-processing. They leave the screen resolution and legacy Unity sync interval alone. Where available, the app uses the low shadow distance, single shadow cascade and simpler distant object groups from Rust’s own `data/streaming/safemode_client.cfg`. Menu and background FPS limits are 60 and 20 respectively.

**Screen tips** explains the [optional upscaling tests](https://www.youtube.com/watch?v=UlskXKlYVbs&t=407s). Both presets default to 100% render scale with upscaling off. To experiment in Rust at 1080p, keep Dynamic Upscaling and Anti-Aliasing off and try Ultra Performance under Upscaling. At 1440p or 4K, try Dynamic Upscaling separately. Check distant detail and frame times in the same scene. Turn both upscaling options off to return to full resolution.

Use **Review changes** before saving. Only existing keys are changed. If Frame Pacing is unavailable in the file, check **Screen → VSync** in Rust. Beta builds may clamp or ignore settings. Performance depends on hardware and scene.

### Steam startup on Ferrite

1. Pick a profile on **Play** and open **Steam startup**. Choose **Uncapped**, **Paced**, or enter 30–240 and click **Set FPS**. Each profile remembers its choice.
2. Try **Optimize & play**. This saves the graphics settings with a backup and passes any missing startup commands for this launch. **Launch only** uses your existing Steam and game settings.
3. If you like the result, choose **Save to Steam** to use the commands from your library. Check the Steam account and both launch lines before confirming. Steam may close and reopen. Finish downloads and cloud sync first. This review only changes Rust launch options.

[Rust Labs suggests testing a cap](https://www.youtube.com/watch?v=MxiCp5F8ouw&t=59s) just below your refresh rate. **Paced** subtracts 3 FPS from the Windows primary display rate, with a ceiling of 240 FPS. That gives 141 at 144 Hz and 237 at 240 Hz. If the refresh rate is unavailable, the app defaults to uncapped. Compare frame times in the same busy area. Lower the cap if your PC can’t sustain the target. A cap cannot raise your minimum FPS.

The [Ferrite launch tests reported by RustHub](https://rust-hub.com/news/rusts-new-engine-client-settings-launch-options-and-what-changed) describe the `+` syntax. For a 144 Hz display, a complete Balanced line looks like `+graphics.vsyncmode 2 +effects.maxgibs 0 +fps.limit 141`. Only keys found in your file go into the preview. **Copy** puts just the generated commands on the clipboard.

Steam shares one Rust launch line across branches. When saving, the optimizer keeps unrelated options such as a monitor selection or a server address. It replaces its previous profile and removes recognized legacy switches (`-force-d3d11`, `-force-d3d12`, `-high`, `-maxMem`, `-cpuCount`, `-gc.buffer`, `-window-mode`). **Steam startup → Restore Steam** recovers the original line for that account. Use **Backups** separately for game settings.

If you change profiles or displays and your saved options conflict, save the new line or restore the original before using **Optimize & play**. If you switch back to Unity, the original interface returns. Restore your launch options first if you want to stop using the Ferrite line.

## Get started

**Simple** opens on Play. Pick a suggested profile and choose Native or 4:3 stretched. **Review changes** lets you see what will change. **Save settings** keeps Rust closed. **Optimize & play** saves changes and launches through Steam. The app also shows Wipe day, Crosshair and Binds.

**Advanced** adds Auto commands, System health, Benchmarks, PC & Steam, manual screen sizes, upscaling and the F1 terminal. Switching modes remembers the layout without applying changes. In Simple, crosshair shortcuts are under **Hotkeys**.

**Store edition** — Install through Microsoft Store once the listing is available. The Store handles updates. Server latency tests measure replies without changing the adapter. Game Mode, capture and graphics preferences open Windows Settings, where you control the change. Restore any saved changes and export wanted profiles before uninstalling. Removing the Store package also deletes its local backups.

**Desktop installer and portable ZIP**

1. Close the optimizer. Open **RustOptimizer.msi**, choose **Install** and wait for **Installation complete**. Check the version, choose **Finish**, then search for **RUST OPTIMIZER** in Start. For a portable copy, extract all of **RustOptimizer.zip** and open **Rust Optimizer.exe**. Keep the included Ethernet.ps1 file beside it.
2. Launch Rust once and close it. Open **Quick start** with F1 to select the suggested profile and review settings. **Native** keeps the display's usual size. **Optimize & play** backs up changed settings, saves the profile and opens Rust. With Rust running, use **Queue after exit** and leave this app open.
3. Use **Backups** to undo game settings. **PC & Steam → Restore all** handles the separate system and Steam changes. Restore any changes you want to undo before uninstalling.

### Check your installation

Select the status in the header or open **Updates**. The installation check runs locally and works offline.

- **Installed** means this copy runs from the Windows installation folder and its version matches the file and Windows Installer record.
- **Portable** means you opened a separate copy. If another version is installed, the details show its version. Open the installed copy from Start.
- **Check install** means Windows registration or app files could not be verified. Close the optimizer and reopen the same installer. Choose **Repair** if offered.

Opening the same MSI again after installation shows **Already installed**. Choose **Close** if everything works. **Repair** restores the app files and Start menu shortcut. If setup is canceled or fails, check **Settings → Apps → Installed apps** before trying again.

Releases share `%LOCALAPPDATA%\RustOptimizerV2` to preserve preferences and backups. To uninstall, close the optimizer and use **Windows Settings → Apps → Installed apps → RUST OPTIMIZER → Uninstall**. For a portable copy, delete the extracted folder. Personal data stays on this PC. See [the privacy policy](PRIVACY.md) for storage and removal instructions.

## My profiles

1. Pick a built-in preset or a saved profile. Open **My profiles** beside Graphics profile or press **Ctrl+P**. Choose **New from current** to start with the choices on the main screen. **Duplicate** copies the draft you are editing.
2. Name your profile and add optional notes, such as the maps, hardware or play style it suits. Search **Graphics** for a setting or tick **Changes only** to review overrides. **Preset** follows the starting preset, **Keep in-game** skips that setting, and an explicit value overrides the preset. **Reset graphics** clears the overrides. Render scale stays at 100%.
3. Use **Display & FPS** for resolution, upscaling and frame limit. **Commands** lets you select the built-in options. Hardware-dependent values use the receiving PC's capabilities. Use **Save** or **Ctrl+S** to keep your profile on this Windows account. Select a saved profile to rename, edit or delete it.
4. Choose **Save & select** or **Select profile** to preview it on the main screen. Review the changes before saving to Rust or queuing them for exit. Steam launch options still require a separate confirmation in **PC & Steam**. Selecting a built-in preset brings back your previous display and command choices. The automatic benchmark compares the four built-in presets.

To share a draft, check your name and notes for private information and choose **Export…**. Send just the resulting JSON file. Your friend can choose **Import JSON…**, review and edit it, then save an independent copy. Duplicate names receive a number. The importer accepts RUST OPTIMIZER profiles up to 32 KB with recognized settings and built-in switches. Importing alone leaves Rust, Steam and Windows unchanged.

## Binds and F1

Choose **Hover Loot** for Mouse 4, usually the front side button. Check what it replaces, then save. Hold the button while moving over items. If the side buttons are reversed, select Mouse 3. Other keys bound to the same action stay in place. [Rust keybind reference](https://wiki.facepunch.com/rust/Keybinds)

To craft two bandages with a single press, open **Binds**, select **Craft bandages**, choose **2** under **Items per press** and pick a key. Check the action it would replace. **Find free key** checks the saved file. **Saved keys** lets you search keys and actions. Unsaved changes in Rust may differ.

- **Rust closed** — Select **Save bind** and confirm. Rust loads the new key at startup. **Undo bind** restores the previous file while both the edited file and its backup are unchanged. If you have no readable `keys.cfg`, run Rust once, close it, choose the correct `client.cfg` and select **Reload keys**.
- **Rust running** — Check the server rules for automated input. Close menus, chat and F1 before confirming **Send to F1**. The app focuses Rust, checks the pasted line and submits one command. Escape or leaving the game before submission stops input. Read the result in Rust’s console. The app cannot verify whether the game accepted the action. Close F1 before sending another command.
- **Manual entry** — Select **Copy command**, open Rust’s F1 console, paste and press Enter. To keep live bindings, run `writecfg` in Rust. This saves other pending game settings too. Live and manual changes have no optimizer backup. To reverse a change, rebind the previous action or use **Remove a bind** to clear the key.

### Terminal examples

These are shortcuts for the optimizer’s terminal. Press **Enter** to preview the full Rust command, then choose how to apply it. Use the up and down arrows for recent commands. Type `help` for examples or `clear` to clear the display.

| Type in Binds | Result after applying |
| --- | --- |
| `bind h bandage 2` | H queues two bandages per press. |
| `bind mouse4 +hoverloot` | Hold the side button to loot items under the cursor. |
| `bind p tc` | P queues one tool cupboard. |
| `bind mouse3 bag` | The first side button queues a sleeping bag. |
| `bind x run` | X starts auto-run. Tap your regular forward key to stop. |
| `bind f1 combatlog` | Opening F1 also requests the combat log. |
| `bind f1 consoletoggle` | Restore standard F1 behavior. |
| `bind h clear` | Remove the current H shortcut. |
| `bandage 2` or `tc` | Queue a craft once without creating a bind. |
| `perf 1` or `perf 0` | Show or hide FPS. Values 0 through 6 are supported. |
| `ping` or `combatlog` | Request your latency or recent combat details in Rust. |

Craft aliases include `bandage`, `tc`, `bag`, `plan`, `hammer` and `lock`. Quantities range from 1 to 10. Crafting needs materials and a free queue slot. Each shortcut runs once per press.

**Respawn warning** — The optional **Respawn (F1 kill)** action defaults to Shift+K. It kills your character and drops your inventory. It requires a Shift combination. The unmodified key’s action can also run. Nothing is assigned until you confirm.

The terminal accepts the supported player commands and presets only. The [Facepunch keybind reference](https://wiki.facepunch.com/rust/Keybinds), [console guide](https://wiki.facepunch.com/rust/useful_commands) and [item list](https://lone.design/full-rust-item-list-shortnames-crafting-requirements-stacksize/) cover the underlying Rust syntax and IDs.

## Crosshair

1. Pick one of 12 shapes or choose **Draw custom**. Drag to paint and right-drag to erase on the 31 × 31 grid. Use the mirror controls for symmetry. With the grid focused, arrow keys move the cursor, Space switches a pixel on or off, and Ctrl+Z undoes a stroke.
2. Adjust the color, opacity, outline and shape controls under **Design**. The scene and zoom buttons affect the preview only. Changes save locally to the selected design. Enter a name and choose **Save copy** for a separate variation. You can keep up to 32 personal designs alongside the 12 editable presets.
3. Try the aim button over the preview. Select **Enable overlay** to use it while Rust is in front. Keep the optimizer open. **Disable overlay** switches it off completely. It starts disabled on a new installation.

| Default | Action |
|---|---|
| Hold right mouse | Hide the crosshair until you release the button |
| F8 | Hide or show the overlay for this session |
| F7 / F9 | Previous or next preset |

**Advanced** lets you change the buttons, disable individual shortcuts, cycle only saved designs, offset the center by up to 50 pixels per axis and switch aim hiding between **Hold**, **Toggle** and **Never**. Toggle mode resets when Rust loses focus. Hiding follows the assigned input, so it also responds to that button outside aiming. The optimizer does not read the game's aiming state. Choose unused shortcuts because Rust still receives these keys.

The overlay is a separate click-through Windows window. It hides when you switch apps or run the automatic FPS test. Check your server's rules before using overlays. Exclusive fullscreen can cover the crosshair. You can choose [borderless launch mode](https://docs.unity.com/en-us/engine/6000.0/manual/unity-editor/command-line-arguments/player) under **Advanced** for launches from the optimizer. Borderless may affect stretched resolutions. Saved Steam launch options still require a separate review in **PC & Steam**.

## Updates, logs and Windows protection

The desktop installer and portable ZIP check [GitHub's latest stable release](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) for `Plokasmo/rust-optimizer` in the background. GitHub receives the app version. No account or personal settings are needed. Source commits alone do not trigger upgrades. **Updates** shows the result or lets you retry when offline. In the Store edition, **Updates** opens Microsoft Store.

Starting with v3.8.0, each launch with a newer stable version offers **Update now** or **Stay on this version**. Staying skips the download this time. The prompt will return next time you open the optimizer if a newer version is still available. You can reopen **Update ready** at any time.

Rust can keep running during a desktop update. Finish active tasks and queued changes first. Closing the optimizer temporarily stops its crosshair overlay and ends any temporary power plan. The installer updates the optimizer only. Earlier versions may still ask you to close Rust. You can download the latest installer directly instead.

Choose **Update now** to open the installer after the optimizer closes, or **Install on exit** to download now and keep playing. Install on exit waits for you to close the optimizer normally. The crosshair can keep running in the meantime. You can choose **Cancel update** before closing. A queued graphics profile still needs the optimizer open until Rust exits. Update consent lasts for this session only.

The installer is checked again before opening. The app restricts the download to this repository's release asset, checks the size and [SHA-256 digest provided by GitHub](https://docs.github.com/en/rest/releases/assets#get-a-release-asset), and uses [Windows Attachment Services](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-iattachmentexecute-save) before opening the MSI. These checks rely on the same GitHub account that publishes the release. They cannot independently authenticate the publisher. Use the Start menu after installation. An earlier portable copy remains in its old folder.

### Errors and crashes

Choose **Errors** or press **Ctrl+E**. The number in the header counts failures since the app started. The window shows up to 30 recent reports across sessions, newest first. Filter by errors or crashes, try the suggested next step, then expand **Details** for the exception type, Windows error code and available app method names. Times are UTC.

**Copy report** copies the selected report, including its technical details. Review it before sharing. Match its reference to the same entry in the daily activity log to see what happened beforehand. If the folder is unavailable, copy the report before closing the app.

**Ctrl+L** opens the logs folder in either mode. Advanced also shows **Open logs**. Desktop builds use `%LOCALAPPDATA%\Rust Optimizer Logs`. Store builds keep logs in the package’s LocalState folder.

| File | Contents |
| --- | --- |
| `activity-YYYY-MM-DD.log` | Actions, warnings, cancellations and short error references |
| `errors-YYYY-MM-DD.log` | Detailed reports for errors and crashes |
| `crash-*.log` | A separate report for each captured fatal error |

The app removes its own logs older than 30 days at startup. Reports exclude raw exception messages, user input, account details and clipboard contents. A forced stop, power failure or disk problem can prevent a report. Older versions only have activity and crash files.

### Windows protection

Some builds are unsigned. Leave Windows protections enabled. If Windows flags the app, stop and check Protection History. Suspected incorrect detections can be sent for [Microsoft review](https://www.microsoft.com/en-us/wdsi/filesubmission). The app requests no administrator rights on startup. Only optional Ethernet changes request elevation. Windows PowerShell shows the included helper after the app checks its hash. If Windows policy blocks it, those Ethernet features are unavailable. The app does not change script policy.

## Wipe day

1. Open **Wipe day** and use the two dropdowns beside Search. Choose a region and a server view. Both choices are saved. Search by name, country code or IP within the current view. Changing filters leaves your selected address and any armed join unchanged. Check the operator’s announcements for changes to scheduled or estimated times.
2. Select a row to fill in the server address and local time. **Saved** uses your Rust favorites and recent servers. You can also paste `IP:port` or `client.connect IP:port` and enter the local time as `yyyy-MM-dd HH:mm:ss`. You can edit the time if the server announces a delay.
3. Optional **Check ping** sends eight ICMP pings to that host. Repeat for your shortlist, then choose **Best tested** to select the server with the fewest missed replies. Ties use average latency plus twice the jitter. A host needs at least five replies to qualify. Measurements last for this session and can differ from gameplay. **Ethernet** copies the selected IP to the full benchmark. Finish adapter tests well before a wipe.
4. Choose **Join now** or **Auto-join** and confirm the exact IP, port and time. **Cancel join** disarms the countdown. Keep the optimizer running and the PC awake. Closing it clears the timer. Changing Rust’s running state, missing the time by more than five seconds or starting a conflicting task can prevent a join.

**For the fastest start**, update Rust and open its main menu before arming. Where the server permits automation, the optimizer prepares one [F1 connection command](https://wiki.facepunch.com/rust/creating-a-server) just before the wipe and waits until the selected time to submit it. Keep Rust in front with F1 closed and keys released for at least three seconds beforehand. The optimizer checks the game window and reads the command back before pressing Enter. It cannot verify the menu state. Joining from an active session can disconnect you. The command temporarily uses the clipboard. Clipboard history and formatting can change.

**If Rust is closed when armed**, leave it closed. At the selected time, Steam starts Rust with a single [`+connect` argument](https://rustpotato.com/tools/console-commands/client/). Startup, updates or Steam prompts can delay entry. Saved Steam launch options stay unchanged.

The timer makes one request. It cannot reserve a place, skip the queue, detect when a delayed server actually reopens or confirm entry. If the server is late, use **Join now** when it opens.

### Server views

| View | Order and scope |
| --- | --- |
| Next wipe | Earliest upcoming wipe first. Ties favor more players online |
| Most popular | Best [Wipe Board rank](https://wipeboard.net/how-it-works) first. Rank factors in seven-day activity, current players, uptime and schedule reliability |
| Pop (online) | Highest player count at the last refresh first |
| Favorites | Your Rust favorites, with upcoming wipes first |
| Last played | Rust’s connection history, newest first. A favorite also appears here if you played on it |

The three public views show up to 100 matching servers with wipes in the next seven days. The two personal views use Rust’s local favorites.cfg file, including addresses outside those lists. They match by IPv4 address and game port. Choose **All regions** to see saved servers with unknown locations. A server with no listed wipe can still be joined immediately or scheduled manually.

Calendar data comes from [Wipe Board](https://wipeboard.net/api) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Times use your PC’s time zone. The active calendar refreshes about every ten minutes while open and idle, with a one-minute cooldown for manual refresh. Region choices, search text, favorites, history and ping results stay local.

If the directory is outdated or incomplete, **Partial schedule** combines up to 100 upcoming wipes and 100 busy servers from Wipe Board's seven-day schedule. It can miss servers in your region. Player counts marked with ~ may be out of date. Confirm times with the server operator before arming. When a refresh removes or changes an upcoming wipe, the app clears its suggested time. Manual times and already confirmed countdowns stay as entered.

## One-click setup

1. Use **Change file** under the title to select another Rust installation's `cfg\client.cfg`. If it is missing, start Rust once and exit normally.
2. The first run selects a starting profile from the hardware scan. Later runs remember your choices. Use **Use suggestion** or **Use winner** to switch to the current recommendation, or choose a profile yourself.
3. Pick a resolution and an upscaling preference. Open **Auto commands** to customize the startup settings. **Review settings** compares the combined plan with the saved file. Hover over a row for its console variable.
4. Click **Optimize & play**. The app backs up changes, saves the profile and enabled commands, then asks Steam to launch Rust at your selected size. Accept any Steam prompt. If the save fails, launch stops.

Use **Apply game settings** to save the profile and enabled commands without launching. **Launch only** uses your chosen resolution and skips extra one-time flags. Steam still uses its saved launch options. **Auto commands → Apply commands** saves only the selected commands and frame cap. These actions leave Windows preferences alone.

If Rust is running, use **Queue after exit**, or **Queue commands after exit** on the command page. Keep the optimizer open. It waits several seconds after Rust exits, reads the latest config and applies the queued settings. Closing the optimizer cancels the queue. Cancel a pending queue before starting an automatic test.

## PC & Steam

### Apply recommended

1. Close Rust and other Steam games. Finish downloads and cloud sync. Open **PC & Steam**. If several accounts have Rust, use **Switch** to select the right account. The confirmation shows its numeric Steam account ID.
2. Select **Apply recommended**. Review the Windows changes, their tradeoffs and the final Rust launch line. The preview uses your selected resolution and current PC preset, including any command and animation changes you made. **Use PC preset** resets the command choices to the hardware suggestions.
3. Choose **Apply & save** once. If Steam needs to be updated while running, the optimizer requests a normal exit, waits for Steam to close, then reopens it after the save. Steam stays closed if it was already closed. Leave the optimizer running for the temporary High performance plan. The other preferences and launch options persist across restarts.

**Cancel** leaves your settings and Steam session alone. If Steam does not exit, the app stops without forcing it to close. If Rust starts or the launch line changes during review, check the latest values and try again. A failed launch-file write triggers a rollback of the new Windows changes from that attempt. If a preference could not be restored, its backup stays available.

### Restore all

Choose **PC & Steam → Restore all**, verify the account and approve the restore. This restores the original launch options for that account, reverses Windows changes for this user and the selected Rust installation, and disarms the session power plan. It includes Windows changes made with individual buttons. If you also used **Tune Ethernet**, the warning includes the adapter and the reconnect. Canceling Windows administrator approval leaves the Ethernet backup available. Reapplying keeps your first backup. A preference that was originally absent is removed. Later changes made outside the app are preserved and reported. The button is disabled when there is nothing to restore, while Rust is open or while a game change is queued.

**Game profile → Backups** handles separate changes to graphics and commands in `client.cfg`. Selecting **Restore all** leaves the game file and your choices in the optimizer alone.

### Windows tuning

Each Windows change has a separate button, a description of its tradeoffs and a confirmation with **No** selected by default. You can apply one change, restart Rust, then repeat your benchmark. Select **Undo** on the same row to restore the previous preference. **Windows default** means no explicit preference was found. Your OS, drivers and policies determine the effective setting.

| Change | Scope | What you might notice |
| --- | --- | --- |
| Enable Game Mode | All games for your Windows account | Background applications such as streaming apps may get fewer resources |
| Stop background recording | All games for your Windows account | Xbox stops keeping a rolling video buffer. You lose the ability to save a clip retroactively |
| High performance GPU | This installation of RustClient.exe | Windows prefers a higher-performance GPU. Heat, fan noise and battery use can increase. A single-GPU system may behave the same |
| High performance power plan | All apps during a Rust session | Can increase power consumption and heat. Needs an existing Windows High performance plan |

The first three preferences persist after exit. The app backs up their previous values in `%LOCALAPPDATA%\RustOptimizerV2\Windows` before applying them. Undo removes a preference if it was previously absent. It also checks for changes made outside the app and preserves later edits. The GPU preference uses the current Rust installation path and retains unrelated GPU options. Keep that installation selected when undoing. Use **Refresh** to reread the saved values. The session power switch is shared with **System health**.

### Steam launch options

On first use without saved auto commands, the app selects a preset from installed RAM, usable memory, GPU and primary display refresh rate. **Use PC preset** resets the command switches to these suggestions. You can change them under **Edit commands**. The resolution comes from **Game profile**. The preview updates before you launch.

**Apply recommended** edits only the Rust launch-options entry under `Software → Valve → Steam → apps → 252490` in the selected account’s `userdata\<account>\config\localconfig.vdf`. It keeps unrelated arguments and replaces matching flags, including the two inertia spellings. On a new save it merges your choices with the original line. A skipped flag that existed before optimization will remain in that line. The original and last saved launch lines are backed up locally under `%LOCALAPPDATA%\RustOptimizerV2\Steam`. These can contain private values. Keep them private.

**Optimize & play** uses matching options already saved by the optimizer without passing them twice. After changing resolution or launch commands, choose **Apply recommended** again to update Steam. After **Restore all**, the optimizer resumes sending one-time options.

If no Steam account appears, run Rust from Steam once, close Rust and click **Refresh**. Unrecognized Steam layouts, ambiguous entries and custom `%command%` wrappers require manual review. **Copy** puts the preview on the clipboard. **Copy & open Steam** also opens Rust’s Steam properties. To set options manually, paste into **General → Launch Options**. Preserve your other options and remove conflicting flags.

The eye and head switches are enabled by default and add the following arguments in order.

```text
-player.eye_blinking False -player.eye_movement False -client.headlerp 10 -headlerp_inertia 0
```

These are animation preferences. They can change the appearance of eyes and head motion. There is no assumed FPS gain. Rust may clamp the head smoothing value or ignore a short flag. **Short name** switches to **Full name**, which uses `-client.headlerp_inertia False` in place of the last pair. Toggle either group off to omit it from the launch line. The four flags are launch-only and are separate from the settings written to client.cfg.

## Auto commands

Rust loads these settings from `cfg\client.cfg` at startup, including launches from Steam. **Optimize & play** also passes enabled max gibs, GC buffer, FPS limit, NVIDIA Reflex and automatic CPU affinity values as launch arguments. **Copy size for Steam** on the profile page copies resolution flags only.

| Option | Default | Effect |
| --- | --- | --- |
| Max gibs | 0 | Limit debris during destruction with `effects.maxgibs 0` |
| Background FPS | On | Lower frame rate when the game loses focus |
| Menu FPS | On | Use the game cap in menus. An unlimited cap may save no work |
| Distant object groups | On | Request hierarchical level of detail for distant scenery |
| Volumetric clouds | Skip | Optionally drop cloud detail |
| GC buffer | Auto on systems with at least 24 GB installed and 22,000 MB usable | Trade more memory for fewer collections. Try disabling if you see stutter |
| Auto CPU affinity | Skip | Let Rust choose CPU cores on startup. Mainly worth testing on multi-chip CPUs |
| NVIDIA Reflex | Auto on RTX when exposed | Request Reflex On. The preset leaves an existing On + Boost value alone |
| Renderer consolidation | On with PC preset | Group renderer detail levels to reduce memory use. Restart Rust to apply |
| Render queue · 1 frame | Skip | Shorten the queue to try lower input latency. This can reduce throughput. Compare FPS and 1% lows with the same scene |
| FPS limit | Unlimited for Competitive, display when detected for other profiles | Competitive remembers its own limit mode. You can still select a cap under Auto commands. The custom FPS number is shared. |

The GC option needs at least 16 GB installed. The suggested size stays within one eighth of usable RAM and caps at 2048 MB below 32 GB installed, or 4096 MB otherwise. The game can clamp or ignore settings.

**Skip** leaves an existing value alone. To undo an earlier save, use **Backups**. For live testing, click **Copy for F1**, open Rust's F1 console, paste the command and press Enter. Live commands exclude CPU affinity and renderer consolidation, which require a restart. Manual console changes can persist and bypass the optimizer's backup. Use the queue for a backed-up save.

## System health

While this tab is visible, the app samples system CPU, busiest GPU 3D engine, RAM and Rust drive usage. An unavailable counter shows a dash. The largest-app list groups working sets by name and excludes Rust. Windows shortcuts open settings for your review. **Test link** sends ten pings to a detected local IPv4 gateway. Blocked ICMP can cause missing replies. Check the game log for server ping.

**High performance plan** is optional and starts off each time. Click it to arm the existing Windows plan while Rust and the optimizer are both running. This can increase power draw and heat. A switch may have no effect on FPS. The optimizer restores the prior plan when either app exits normally, unless you switched plans manually. After a crash, reopen the optimizer so it can check its recovery file. This tool leaves clock speeds, voltages, BIOS and other processes alone.

### Ethernet latency

The Microsoft Store edition offers **Test ping** for the selected server. Adapter tuning and automatic testing of driver settings below apply to the desktop installer and portable ZIP.

In **System health → Ethernet**, open **Rust servers** to pick a favorite or recent connection. Filter by hostname or IP. The picker reads `cfg\favorites.cfg` from the selected Rust installation and shows entries with a saved IPv4 address. It leaves the file untouched and sends no pings while browsing. If a server changed its address, paste its current IP into **Target IP**.

**Target IP** accepts an IPv4 address, `IP:port`, or a command such as `client.connect 192.0.2.10:28015`. The optimizer extracts the address without running the command. The first run defaults to Cloudflare (1.1.1.1) for a general connection test. The app remembers your last confirmed address locally. Choose Cloudflare in the picker to switch back.

Close Rust and choose **Test all**. Check the target in the warning, finish transfers and calls, and stay off remote desktop. After you confirm, the optimizer checks for a stable Ethernet route and ping replies before requesting administrator approval. If the host blocks ping, the test stops without switching targets. The test changes the physical wired adapter for every user and can disconnect the network up to seven times. Allow a few minutes. Some combinations may increase CPU load or power use.

The test starts with your current settings. It tries Interrupt Moderation and Energy Efficient Ethernet (EEE) both on, both off, and each on by itself. With one supported switch it compares just two states. It repeats the same settings in reverse order. Each pass waits for three replies on the selected Ethernet route before sending 25 scored pings to the same IP, with 250 ms between attempts and an 800 ms timeout. Reconnection checks do not count toward loss.

Rows update after each pass. The winner has the fewest missed replies out of 50. Ties use the lowest average ping plus twice the jitter, in milliseconds. Jitter is the average absolute difference between successive successful replies within each pass. At equal loss, an improvement below 1 ms keeps the starting combination. The app applies the winner, checks that the connection returned, and marks the active row. **ICMP measures the path to the host.** The game port helps identify the server and is ignored for ping. In-game latency and packet loss can differ.

**Stop & restore** asks the helper to return to the settings that were active at the start of this test. It also attempts recovery if Rust starts, the link fails to return, or any pass receives fewer than 13 replies. A hard shutdown can interrupt recovery. Reopen the app and use **Restore Ethernet** or **Restore all** if needed. Repeated tests preserve the original pre-tuning values, including switches that were originally off.

#### Manual tuning

1. In **System health**, use **Test link** for a baseline. Jitter here means the average absolute difference between consecutive successful router replies. The ten local pings cannot predict your Rust server latency. Compare the same server under similar load before and after each change.
2. Close Rust, finish transfers and calls, and avoid using remote desktop for this step. Select **Tune Ethernet** to check the wired adapter. Only enabled switches with supported driver values are offered. Try one at a time to see what helps.
   - Disabling **Interrupt Moderation** can reduce packet processing delay. The extra CPU work can hurt frame times, especially during downloads.
   - Disabling **Energy Efficient Ethernet** avoids low-power transitions on supported links. Power consumption may increase.
3. **Apply & reconnect** saves the selected adapter ID and switches in `%LOCALAPPDATA%\RustOptimizerV2\ethernet.undo`, then asks Windows to run the included Ethernet.ps1 adapter helper as administrator. It checks the physical Ethernet adapter and driver values again, changes only the selected enabled switches and restarts the adapter. **All users and apps on this adapter may briefly lose connectivity.** Changes persist after exit.
4. Choose **Restore Ethernet** in System health or **Restore all** in PC & Steam to restore the saved on/off values. If the driver reports an error, keep the backup and retry the restore. Check the adapter’s Advanced tab in Windows Device Manager if it stays offline. A restart of Windows may be necessary.

**Apply recommended** leaves Ethernet alone. No Wi-Fi, DNS, MTU, firewall, TCP or router settings are changed. There is no guarantee of better ping or FPS.

## Automatic four-profile benchmark

1. Launch Rust and load a stable, representative scene at the resolution you actually use. A fixed view of a detailed area in a private session or paused demo works best. Use a setting where automated console input is allowed. Finish loading, stop any existing FPS recording and close chat, overlays, menus and the F1 console. Leave F1 bound to the Rust console.
2. In **Benchmarks → Auto test**, click **Test all 4 profiles**. The app focuses Rust, switches settings, records each profile, reads the resulting CSV files, calculates scores and selects the winner. Leave Rust in front and avoid keyboard and mouse input. The default 30-second samples take about four minutes altogether.
3. Check the table or use **Export CSV**. **Use winner in Rust** is on by default. It sends the winning settings to the current session and selects that profile in the optimizer. Turn it off before testing to send the pre-test settings back to the game instead. For a persistent save, choose **Queue after exit** or **Apply game settings** once Rust closes.

The test uses the current Rust window size. The resolution box controls the next launch. Each profile gets the same selected upscaling preference and live-compatible commands. CPU affinity and renderer consolidation stay unchanged during live tests. Rust's FPS cap is temporarily set to unlimited to expose differences. An external driver cap can still limit the test. The winning script uses the selected cap or your saved cap if you chose Keep current.

Each pass loads a generated list of graphics settings with `global.exec` and starts Rust's own `fps.startlogging` recorder. The app runs `fps.stoplogging` and waits for one fresh, stable CSV in Rust's Diagnostics directory. It excludes warm-up frames and the last two seconds, then measures a fixed 15, 30 or 60 second interval. Select **Repeat in reverse order** for two runs per profile. That helps reduce the influence of caching and changing scene load. The app averages the two runs' metrics before scoring.

The score is the weighted geometric mean of average FPS (40%) and 1% low FPS (60%). Higher wins. The extra weight rewards consistent frame delivery. Scores within 3% are flagged as close. Changing servers, locations, weather, players, driver options or game versions can change the outcome. Repeat the test when conditions change. A matching completed run takes priority over the hardware estimate on the profile page. The latest completed comparison is stored locally in `%LOCALAPPDATA%\RustOptimizerV2\comparison.txt`.

### Interruptions and recovery

The test uses temporary CFG files, foreground F1 keyboard shortcuts and the Windows clipboard. It checks the Rust process, window focus, size and pasted command text. It attempts to restore your previous plain clipboard text. Formatting and clipboard history can change. It cannot verify that each engine setting was accepted. Do not copy anything or change focus during a test. Keep both programs at the same Windows permission level.

Alt+Tab stops further input. If interrupted, the game may still be recording or using a temporary profile. Follow the on-screen recovery message. If offered, choose **Copy recovery command**, open a blank F1 console in Rust, paste and press Enter. This calls `fps.stoplogging` and reloads the graphics values saved on disk before testing. If necessary, stop logging manually, close Rust and choose **Backups → Restore pre-test settings**. Unsaved changes made inside Rust before the test may differ from that snapshot. Use **Launch only** to keep restored values.

The optimizer rejects ambiguous, missing or short logs. If Rust refuses automation, use the manual frame log below. It does not create simulated FPS numbers in the app.

## Manual frame log

1. In **Benchmarks → Frame log**, click **Copy start**, then paste `fps.startlogging` into Rust's F1 console and press Enter. Wait five seconds. Play the same route for about a minute.
2. Run `fps.stoplogging` in F1. The tab automatically looks for the newest CSV in Rust's `Diagnostics` folder. Use **Import CSV** to choose a different file.
3. **Set baseline** stores the filename, average FPS and 1% low locally. Change one option, repeat the route on the same server and compare both numbers. **Clear** forgets the baseline and keeps your logs.

Average FPS is the number of frames divided by elapsed frame time. The 1% low is 1000 divided by the mean duration in milliseconds of the slowest 1% of frames, rounded up to a whole frame count. A chart shows the worst frame in each of 100 equal frame-count segments. Ping appears only if recorded. The reader accepts common frame-time or FPS headers, comma, tab and semicolon separators, and at least 100 valid samples. It assumes milliseconds unless the header says seconds. FPS-only logs give estimates. Avoid including loading screens.

## Resolution and stretching

**Native** uses the primary display's preferred mode, falling back to its desktop size if necessary. **4:3 Stretched** selects the largest listed 4:3 mode up to the native height, or offers 1440 × 1080 when no suitable mode is listed. **Sizes** lists common options and detected Windows modes. Enter a width and height directly for a custom size.

To fill a widescreen panel, enable GPU scaling in your driver. In AMD Software, open Display, turn on GPU Scaling and choose Full panel. In NVIDIA Control Panel, open Adjust desktop size and position, select Full-screen and choose GPU scaling. The optimizer leaves driver settings alone.

The game stores a resolution index that varies between monitors. The app passes dimensions as Steam launch arguments. To reuse just the resolution outside the app, choose **Copy size for Steam** and paste into Rust's Properties → General → Launch Options in Steam. Preserve your other options and remove conflicting size or window flags. To undo, remove the copied flags. If Rust overrides the size, choose the matching fullscreen resolution in Rust's display settings. The monitor, driver and game must all accept the size. The app does not create driver modes or change desktop resolution.

## Profiles

| Profile | Draw distance | Shadows | Textures | Intent |
| --- | ---: | --- | --- | --- |
| Performance | 1200 | Low | Half | Reduce scene complexity, water, particles and foliage |
| Quality | 2500 | High | Full | Preserve texture detail, lighting, reflections and distant scenery |
| Balanced | 1900 | Medium | Half | Moderate object and terrain detail with fewer expensive effects |
| Competitive | 1500 | Low | Quarter | Preserve a 90° field of view while minimizing scene detail and effects |

Competitive sets a 90° field of view and 1,500 m draw distance. It keeps trees, objects, particles and terrain at minimum detail and requests that Rust disable sharpening, advanced weather, volumetric clouds, filtering and anti-aliasing. Rust can clamp individual settings.

Version 3.1 adjusts [shadow detail and foot placement](https://rustpotato.com/tools/console-commands/client/) when those settings exist in your installation. Performance and Competitive reduce clothing shadows earlier. Balanced also reduces distant object shadow detail. Other players’ feet follow uneven ground within 10 m on Performance, 30 m on Quality, 20 m on Balanced and 5 m on Competitive. Reducing this work can leave distant feet floating above slopes. Earlier benchmark results remain visible. Rerun the comparison to update the recommendation for these presets.

If you previously saved Steam options with a frame cap, use **PC & Steam → Apply recommended** to update them. **Backups** restores your previous game settings, including Competitive-only overrides that other profiles leave alone. Run a fresh benchmark after updating. Previous results refer to the older preset.

All four disable motion blur, depth of field and VSync. Outside a benchmark, your FPS cap follows the selection under Auto commands. Profile saves leave controls, sound, networking and Steam launch options alone. Normal profile saves only write FOV for Competitive. In a benchmark, the other three profiles each use the FOV from your starting file. Use **Backups** to recover an earlier value.

The initial scan estimates a starting profile from CPU thread count, system RAM, the GPU with the most dedicated memory, VRAM and pixel count. It cannot tell which GPU Rust will actually use on a hybrid system. Use the automatic benchmark to measure frame delivery in your game.

## Upscaling

All four profiles set Rust’s **render scale to 100%** (`graphics.renderscale 1`) for saves and benchmarks and switch off `graphics.dynamicrenderscale` when available. This applies to every upscaling option. A backup restore can still recover an earlier render scale.

**Auto** requests DLSS Max Quality (`graphics.dlss 2`) when an RTX adapter, Rust’s DLSS library and the DLSS config entry are present. Otherwise it uses native rendering. **Off** disables DLSS and DLAA. **Keep current** preserves the saved DLSS and DLAA settings. The render scale slider is separate from DLSS, which can use a lower internal resolution.

The FSR check looks for matching config keys and plug-in names. It cannot verify driver support or infer an undocumented Quality value. If Rust offers FSR, set Quality in Rust and choose **Keep current** in the app.

## Backups and recovery

Before a change, the app verifies a full backup under `%LOCALAPPDATA%\RustOptimizerV2\Backups`. Backups can contain personal game preferences. Keep them private. Each new backup has a matching `.keys` file listing the settings changed by that save. Keep both together. **Backups** can undo one batch at a time. Older snapshots without that list restore the original managed graphics values and FOV. Each installation has its own backup list. A restore also creates a backup if anything changes. Missing settings are skipped. After restoring, choose **Launch only** to avoid applying the selected optimizations again. A read-only file or a folder without write access will prevent saving.

## Research and implementation notes

- [Unity’s frame queue reference](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/QualitySettings-maxQueuedFrames.html) describes the latency and throughput tradeoff. The one-frame option stays off until you select it.

- [Hypertune's public feature overview](https://hypertune.gg/technology) inspired the selective controls and reversible session tuning. This is an independent Rust utility.
- [Facepunch's FPS logging update](https://rust.facepunch.com/changelist/4015) and [the FPS logger development notes](https://commits.facepunch.com/r/rust_reboot/main/hackweek_fps_logging) describe the in-game logger and CSV folder.
- [Rust client command reference](https://rustpotato.com/tools/console-commands/client/) documents the F1 commands for configuration scripts and starting and stopping the frame log. [Windows input](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) and [foreground window detection](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getforegroundwindow) provide the desktop controls.
- [Rust client commands](https://rustpotato.com/tools/console-commands/client/), [startup values and limits](https://rustpotato.com/tools/launch-options/) and [Facepunch's GC buffer limit](https://commits.facepunch.com/334724) informed the selectable commands.
- [Windows power scheme management](https://learn.microsoft.com/en-us/windows/win32/power/managing-power-schemes) and [Windows Settings links](https://learn.microsoft.com/windows/apps/develop/launch/launch-settings-app) cover the operating-system controls.
- [Microsoft’s low-latency adapter guidance](https://learn.microsoft.com/windows-server/networking/technologies/network-subsystem/net-sub-performance-tuning-nics) describes the CPU tradeoff. [NetAdapter settings](https://learn.microsoft.com/en-us/powershell/module/netadapter/set-netadapteradvancedproperty) and [IEEE’s Energy Efficient Ethernet overview](https://technav.ieee.org/topic/energy-efficient-ethernet/) cover the driver controls and low-power behavior.
- [Microsoft's Game Mode setting](https://learn.microsoft.com/en-us/windows/apps/develop/settings/settings-windows-11), [Microsoft's per-game graphics preferences](https://support.microsoft.com/en-us/windows/hardware/display-graphics/optimizations-for-windowed-games-in-windows-11) and [background capture settings](https://www.elevenforum.com/t/enable-or-disable-record-what-happened-for-gaming-captures-in-windows-11.17900/) describe the Windows options. Windows builds and driver support vary.
- [Steam Support](https://help.steampowered.com/en/faqs/view/7D01-D2DD-D75E-2955) explains how to inspect and manually edit launch options. [Steam launch options utility](https://github.com/baconismycopilot/steam-launchopts) documents the local configuration approach. Direct file editing depends on Steam’s file format and may need updating if it changes.

- [Facepunch's Shipshape update](https://rust.facepunch.com/news/shipshape) explains the revised shadow presets and one-light minimum.
- [Rust client graphics settings](https://docs.cruciblegrounds.com/rust/client-settings/) and [Rust command ranges](https://rustsurvivor.com/tools/console-commands) informed the Competitive preset’s render scale, field of view, filtering and draw distance.
- [RustFront's menu ranges and PvP recommendations](https://rustfront.com/tools/rust-settings) and [spot.gg's visibility and performance guide](https://spot.gg/en/rust/guides/rust-graphics-settings) informed the profile tradeoffs. The specific combinations are starting points chosen for this app.
- [Rust's console settings reference](https://docs.cruciblegrounds.com/rust/client-settings/) describes the resolution index. [Steam's Rust menu mapping](https://steamcommunity.com/sharedfiles/filedetails/?id=3180714936) and [a DLSS-specific guide](https://steamcommunity.com/sharedfiles/filedetails/?id=3425167444) document the Max Quality value used here.
- [Unity player flags](https://docs.unity3d.com/2019.4/Documentation/Manual/PlayerCommandLineArguments.html), [Rust launch options](https://rust.wiki/launch-options), [AMD GPU scaling](https://www.amd.com/en/resources/support-articles/faqs/DH-019.html) and [NVIDIA scaling](https://www.nvidia.com/content/Control-Panel-Help/vLatest/en-us/mergedProjects/nvdsp/CS_Display_Scaling.htm) cover display behavior.

## Build from source

Run `.\Build.ps1 -Test -Package` for the MSI, portable ZIP, checksums and a local publishing bundle under `dist`. See [the publishing guide](https://github.com/Plokasmo/rust-optimizer/blob/main/PUBLISH.md) in the source repository for prerequisites, signing and versioning.

Run `./Build.ps1 -Test` in PowerShell from the source directory. The script uses the Windows .NET Framework compiler and WPF assemblies. Checks run on temporary fixtures and a copy of the detected config if available. A simulated client supplies reference CSVs for the four-profile tests. Steam layout checks are read-only on installed accounts. All writes use temporary fixtures with simulated Windows settings and Steam restarts. The checks do not launch or control Rust or Steam. The executable contains its UI, icon and artwork.
