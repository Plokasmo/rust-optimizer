# Privacy policy for RUST OPTIMIZER

RUST OPTIMIZER runs on your PC. It does not require an optimizer account, send analytics or upload logs, crash reports, hardware inventories, Steam credentials, configuration files or benchmark results to the maintainer.

## Network activity

| When | Destination and data |
| --- | --- |
| Desktop installer or ZIP, at startup and when checking manually | GitHub receives a request for the latest public release of Plokasmo/rust-optimizer. The request identifies the app and version. GitHub serves an installer only if you choose to download it. |
| Microsoft Store edition | The Store handles updates. The app skips the GitHub update check. Selecting Updates opens Microsoft Store. |
| Opening Wipe day | [Wipe Board](https://wipeboard.net/api) receives a request for the public server directory with the app version. An outdated or empty directory can trigger two global schedule requests sorted by time and players. It refreshes while the page is active. Search text, filters, favorites and recent servers are matched locally. |
| Connection tests | ICMP echo packets go to your gateway or the selected host. The initial general test target is Cloudflare at 1.1.1.1. A selected game port is ignored for ping tests. |
| Launching or joining | Steam or the running game receives your launch settings or the chosen server address. The game contacts the server, which can see your connection. |
| Opening an external link | Your browser or Steam opens the destination shown in the app. |

Network destinations see your source IP address and may log request times. Web requests include standard HTTP metadata. Windows may use its own security services when checking downloads. See the policies of [GitHub](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement), [Microsoft](https://privacy.microsoft.com/privacystatement), [Cloudflare](https://www.cloudflare.com/privacypolicy/), [Steam](https://store.steampowered.com/privacy_agreement/) and [Facepunch](https://facepunch.com/legal/privacy). Wipe Board and individual server operators control their own logs. Avoid those optional features if you do not want those connections.

## Data on this PC

The paths below are for the desktop installer and portable ZIP. The Store edition keeps its own copies of preferences, backups, logs and profiles in its package’s LocalState folder. Game and Steam configuration files remain in their normal locations. The Store edition opens Windows Settings for game mode, captures and graphics preferences. Network tests in this edition measure connectivity without changing adapter settings.

Crosshair designs and key assignments stay in `%LOCALAPPDATA%\RustOptimizerV2\crosshairs.json`. With the overlay enabled, the optimizer checks the foreground window to identify Rust. It checks the current state of the assigned buttons while Rust is focused, or just the aim button while you hover over the preview. It records no keystrokes or screen images. The crosshair draws in a separate window without reading game memory. Crosshair settings are separate from shared graphics profiles.

- The app reads hardware and display information, running processes, network adapters, game settings and relevant Steam account entries to provide its features. Changes use the controls described in the [user guide](README.md).
- Preferences, the last selected benchmark address, benchmark results, downloaded installers and restore data are stored under `%LOCALAPPDATA%\RustOptimizerV2`. Backups can include your existing game settings, Steam account identifiers and private launch options. Never post that folder publicly.
- Saved profiles live in `%LOCALAPPDATA%\RustOptimizerV2\Profiles`. Export writes a plain-text JSON file to the location you choose. It contains the profile name, notes, preset, graphics, display and command choices. The app excludes local paths, account details, server history, system changes and backups. Check your notes and name before sharing. Delete exported copies separately.
- **Open logs** opens `%LOCALAPPDATA%\Rust Optimizer Logs`. The app removes its own logs older than 30 days at startup. Activity entries include action names, UTC times, app versions and a random session reference.
- **Errors** shows up to 30 recent reports. Each report can include a reference, the action, exception types, error codes, app methods and suggested recovery steps. The logger omits raw exception messages. Reports stay local. **Copy report** puts one report on the Windows clipboard, where clipboard history or sync may apply. Review it before sharing.
- Live benchmarking, server joins and **Send to F1** can temporarily use the clipboard and send game console input. Windows clipboard history or sync may retain text. In-game commands can generate files in Rust’s configuration or diagnostics folders. Exported CSVs go to the location you choose.
- **Binds** reads Rust’s `keys.cfg`. Offline edits save a copy under `%LOCALAPPDATA%\RustOptimizerV2\Key backups`. Key files can contain private server commands. Keep these backups private. Use **Undo bind** before deleting them if you want to restore the previous file. Terminal history stays in memory during the session.

**Install on exit** keeps the verified installer locally and remembers your consent only until you close the optimizer. Canceling the pending update attempts to remove that download. No scheduled task or startup entry is created.

## Removal and questions

Uninstalling the Store edition removes its app data, including its local backups. Before uninstalling, restore any changes you want to undo and export profiles you want to keep. Changes to Rust, Steam or Windows may remain after removal.

Use **Backups** and **PC & Steam → Restore all** before removing data if you want to undo changes. In Ferrite, use **Steam startup → Restore Steam** to undo launch options. Close the app. You can delete its two local folders above to remove logs, preferences and backups. Deleting backups permanently removes the optimizer’s ability to restore those settings. Manage exported reports, game logs and clipboard history separately.

For a privacy or security concern, [contact the maintainer privately](https://github.com/Plokasmo/rust-optimizer/security/advisories/new).
