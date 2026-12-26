# Working on RUST OPTIMIZER

For help using the app, see the [user guide](GUIDE.md). For a security concern, follow the [private reporting instructions](SECURITY.md).

## Build and test

Use Windows x64, Windows PowerShell and .NET Framework 4.8. From the repository root, run

```powershell
.\Build.ps1 -Test
```

[Build.ps1](Build.ps1) compiles the WPF app and the test runner with the .NET Framework C# compiler. Keep changes compatible with C# 5. The version comes from [app.manifest](app.manifest). Leave version changes to the maintainer.

- Run `.\Checks.exe` to repeat the checks after compiling. The number of checks varies with local game and Steam availability.
- Use `.\Checks.exe -WipeFeed EU` for an optional live directory check. This calls the public wipe schedule service.
- Run `.\Build.ps1 -Test -Package` to also build the MSI and portable ZIP. Packaging needs the .NET SDK, runtime and WiX. See [the release guide](PUBLISH.md) for setup. Run `.\Publish.ps1` without arguments to verify the local bundle.

## Find the right code

[NewEngine.cs](NewEngine.cs) detects the selected installation from its native runtime and graphics defaults. Test both profiles, engine transitions and selective restore against fixtures. Keep Unity startup flags and benchmark commands out of the beta presets.

[InterfaceModes.cs](InterfaceModes.cs) switches between Simple and Advanced and keeps the selected game settings intact. For the [Store edition](STORE.md), run `.\Store.ps1 -Preview` with the Windows SDK installed. [StoreChecks.cs](StoreChecks.cs) exercises the Store-specific controls and renders screenshots with sample data.

| Task | Start here | What to preserve |
| --- | --- | --- |
| Change a page | [Main.xaml](Main.xaml), [App.cs](App.cs), [Dashboard.cs](Dashboard.cs) | The partial `Optimizer` class owns the window and shared state. Keep slow work off the UI thread. |
| Add a game setting | [Profiles.cs](Profiles.cs), [Tuning.cs](Tuning.cs) | `Profiles.Create` plans the changes. `Config` edits existing values. `Store.Apply` checks the current file, creates a backup and writes only when Rust is closed. |
| Edit saved profiles | [CustomProfiles.cs](CustomProfiles.cs), [ProfileEditor.cs](ProfileEditor.cs) | Validate shared JSON before preview. Treat names and notes as display text. A profile import must never run commands. |
| Compare FPS | [Benchmark.cs](Benchmark.cs), [Comparison.cs](Comparison.cs), [AutoBench.cs](AutoBench.cs) | Keep frame order for the chart. Require every pass to finish before selecting a winner. Preserve recovery on cancellation. |
| Manage Windows and Steam | [Recommended.cs](Recommended.cs), [WindowsOptions.cs](WindowsOptions.cs), [SteamConfig.cs](SteamConfig.cs) | Show the proposed changes before applying them. Check for concurrent edits and preserve restorable values. |
| Work on the crosshair | [Crosshair.cs](Crosshair.cs), [CrosshairOverlay.cs](CrosshairOverlay.cs), [CrosshairPage.cs](CrosshairPage.cs), [PixelEditor.cs](PixelEditor.cs) | Test the input state machine separately. Keep the overlay click-through and hide it when the game loses focus. |
| Add a bind | [Bindings.cs](Bindings.cs), [BindsPage.cs](BindsPage.cs), [RustConsole.cs](RustConsole.cs), [BindTests.cs](BindTests.cs) | The picker and terminal both use `BindLine.Parse`. Rebuild one validated command and keep benchmark and join permissions separate. Test files in a temporary directory. |
| Handle servers and network tests | [ServerTarget.cs](ServerTarget.cs), [WipeBoard.cs](WipeBoard.cs), [WipeDay.cs](WipeDay.cs), [LinkBenchmark.cs](LinkBenchmark.cs) | Validate addresses before use. Keep missing data distinct from a measured zero. |
| Investigate a failure | [Activity.cs](Activity.cs), [ErrorViewer.cs](ErrorViewer.cs) | Match the reference in **Errors** to the same entry in the daily log. Keep reports readable across restarts. |
| Change packaging | [Updates.cs](Updates.cs), [Package.ps1](Package.ps1), [Installer.wxs](Installer.wxs) | Verify the download before installation. Both packages ship `GUIDE.md` under the installed name `README.md`. |

### How a profile reaches the game

The preview holds proposed settings in memory. When Rust is running, the queue keeps the selection until the game exits. The timer waits another three seconds for Rust to finish saving. The writer rereads the file and rejects changes to reviewed values. Backups record which keys were touched so a restore can leave later changes to other keys alone.

### How a benchmark picks a winner

For each capture, divide 1,000 by the mean frame duration in milliseconds to get average FPS. Repeat with the slowest 1% of frames, rounding the frame count up, to get the 1% low. Average each metric across passes. The score is `averageFPS ^ 0.4 × onePercentLow ^ 0.6`. A higher score wins. Use the same scene, route and resolution for a meaningful comparison.

### How to log a failure

Use a fixed action name, such as `Activity.Error("Save crosshair settings", error)`. Add guidance in `Activity.Explain` when the user can take a specific recovery step. Use `Activity.Warn` when a fallback succeeds. Reserve the crash flag for fatal errors. Keep paths, account details, server addresses, exception messages and user text out of the action name. [Privacy policy](PRIVACY.md)

## Before opening a pull request

1. Reproduce the problem with a small fixture in [Tests.cs](Tests.cs) or [DiagnosticsTests.cs](DiagnosticsTests.cs). Use a temporary directory for writes. Test cancellation or a failed write where relevant.
2. Run the tests and include the result. For UI changes, check keyboard access, smaller windows and the empty state. Mention which behavior you verified in the game.
3. For documentation images, the tests render sample hardware and synthetic failures to `obj\Docs-profile.png`, `obj\Docs-crosshair.png` and `obj\Errors.png`. Inspect the images before updating the matching files under `docs`. Other captures can show real machine information.
4. Keep personal logs, Steam files, backups and generated builds out of commits. Update [the user guide](GUIDE.md) for visible changes and the explicit file lists in the build and publishing scripts when adding source files.
