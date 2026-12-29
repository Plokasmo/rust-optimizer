# RUST OPTIMIZER

[![Windows build and tests](https://github.com/Plokasmo/rust-optimizer/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/Plokasmo/rust-optimizer/actions/workflows/windows.yml) &nbsp; **Windows x64** · **.NET Framework 4.8** · [MIT license](LICENSE)

Compare four graphics profiles in **Rust**, see how each affects average FPS and 1% lows, and restore your previous settings from a backup. Built for the Steam edition of the game.

**[Download the Windows installer](https://github.com/Plokasmo/rust-optimizer/releases/latest/download/RustOptimizer.msi)** &nbsp; · &nbsp; [Portable ZIP](https://github.com/Plokasmo/rust-optimizer/releases/latest/download/RustOptimizer.zip) &nbsp; · &nbsp; [Release notes and checksums](https://github.com/Plokasmo/rust-optimizer/releases/latest)

> The GitHub downloads are unsigned. The Microsoft Store edition is still in preparation. Screenshots use sample PC settings.

![Simple mode showing four profiles, a recommendation and native or stretched screen size](docs/simple.png)

**Simple** starts on Play. Choose a suggested profile, preview a bind, browse wipe times or design a crosshair. **[Advanced](docs/game-profile.png)** opens all eight tabs, including custom resolution, automatic commands, benchmarks and PC & Steam. Your mode is saved when you switch.

## New engine beta

The same download detects the new engine from the selected Rust installation. **Competitive** starts uncapped with 90° FOV and 1,500 m draw distance. **Balanced** keeps more detail and targets 3 FPS below the display rate, up to 240 FPS. Both use Frame Pacing and low lighting detail at 100% render scale.

Open [**Play → Steam startup**](GUIDE.md#steam-startup-on-ferrite) to change the FPS cap for either profile. Try **Optimize & play** for one launch, or review and save the options to Steam. You can restore the original launch line from the same panel. **Screen tips** covers optional tests from [STELIC’s Ferrite guide](https://www.youtube.com/watch?v=UlskXKlYVbs&t=373s). **Crosshair** and **Binds** are available on both engines.

![Two new engine profiles and a preview of the selected settings](docs/new-engine.png)

[New engine settings](GUIDE.md#new-engine-beta) · [Updating while Rust runs](GUIDE.md#updates-logs-and-windows-protection)

## Is it installed?

The desktop app shows **Installed**, **Portable** or **Check install** in the header. Select the status to see which copy is open and whether Windows has a separate installation. Reopen the same installer to repair missing files or a missing Start shortcut. [Installation help](GUIDE.md#check-your-installation)

## Desktop updates

When a newer version is available, choose **Update now**, **Install on exit** or **Stay on this version**. Rust can keep running. Install on exit keeps your overlay available until you close the optimizer. You can cancel before closing. [Update guide](GUIDE.md#updates-logs-and-windows-protection)

## First launch

1. Run Rust once and close it so the game creates its settings file.
2. Open the MSI, select **Install** and wait for **Installation complete**. Choose **Finish**, then open **RUST OPTIMIZER** from Start. For portable use, extract the ZIP and open **Rust Optimizer.exe**. Keep the files together.
3. Press **F1** for Quick start. Pick a profile and review your changes. **Optimize & play** saves changes with a backup and launches Rust.

Already in a game? Choose **Queue after exit** and leave the optimizer open. For a rollback, use **Backups** for game settings or **PC & Steam → Restore all** for Windows and Steam changes.

## Choose a starting point

| Profile | Draw distance | Best starting point for |
| --- | ---: | --- |
| Performance | 1,200 m | Reducing scene complexity and GPU load |
| Balanced | 1,900 m | Keeping distant detail while cutting reflections |
| Quality | 2,500 m | Full textures, lighting and long views |
| Competitive | 1,500 m | Minimal effects with a 90° field of view |

All four use 100% render scale. The hardware scan suggests a starting point. For a measured comparison, load the same scene and choose **Benchmarks → Test all 4 profiles**. The score gives 60% weight to 1% lows and 40% to average FPS. Results depend on your PC, server and scene.

[Benchmark guide](GUIDE.md#automatic-four-profile-benchmark) · [4:3 stretched and native resolution](GUIDE.md#resolution-and-stretching) · [Steam options](GUIDE.md#pc--steam) · [Ethernet tests](GUIDE.md#ethernet-latency) · [Wipe day](GUIDE.md#wipe-day)

## Binds and the F1 terminal

Select **Hover Loot** to use the front side mouse button by default. Hold the button and move over the items you want. Choose Mouse 3 if your side buttons are reversed.

Pick an action, choose a key and check what it would replace. **Find free key** suggests an unused key. **Saved keys** lets you search your existing shortcuts.

![Hover Loot selected on the front side mouse button in the new engine interface](docs/binds.png)

Try `bind h bandage 2` or `bind p tc` in the optimizer. **Enter** previews the Rust command. With Rust closed, **Save bind** backs up your file. In game, **Send to F1** asks before sending the command. See the [shortcut guide](GUIDE.md#binds-and-f1) for the complete list, live input and undo.

## Profiles and crosshairs

**[Shareable profiles](GUIDE.md#my-profiles)** let you edit a preset, add notes and export a JSON file. Your friend can inspect the changes before saving a copy.

**[Crosshair creator](GUIDE.md#crosshair)** includes 12 presets and a pixel editor. The optional overlay hides while you hold right mouse by default. Change the aim button under **Hotkeys** in Simple mode, press **F8** to toggle visibility, or use **F7** and **F9** to cycle designs.

<details>
<summary>Preview the crosshair editor</summary>

![Crosshair editor with live preview, twelve presets and controls for color, thickness, center dot and opacity](docs/crosshair.png)

The maintainer tested the overlay in Rust. Display modes and server rules vary. Check the rules before enabling overlays or automated console input.

</details>

## Get help

- **[Read the full guide](GUIDE.md)** for setup, recovery and troubleshooting. Still on [v3.5.1](https://github.com/Plokasmo/rust-optimizer/blob/v3.5.1/README.md)? Use the guide for that version.
- **Open logs** or **Ctrl+L** opens local reports. **Ctrl+E** shows recent errors with suggested next steps. [View an example](docs/errors.png) generated with test failures.
- **[Report a bug](https://github.com/Plokasmo/rust-optimizer/issues/new/choose)** with steps to reproduce it. Review any copied report for private information. Keep account details, full logs and backups out of public issues.
- **[Report security concerns privately](https://github.com/Plokasmo/rust-optimizer/security/advisories/new)**. See the [security policy](SECURITY.md) and [privacy policy](PRIVACY.md).

## Code signing policy

The current GitHub downloads are unsigned. Keep Windows protections enabled. If Windows flags a download, stop and check Protection History. See [how signing and verification work](SIGNING.md).

## Build and contribute

From a Windows checkout with .NET Framework 4.8, run the following in PowerShell.

```powershell
.\Build.ps1 -Test
```

[Developer guide and code map](CONTRIBUTING.md) · [Windows checks](https://github.com/Plokasmo/rust-optimizer/actions) · [Release process](PUBLISH.md) · [Store packaging](STORE.md)

RUST OPTIMIZER is an independent community project. Wipe schedules are provided by [Wipe Board](https://wipeboard.net/api) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
