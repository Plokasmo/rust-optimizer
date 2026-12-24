# Publishing RUST OPTIMIZER

## Microsoft Store

Use [the MSIX checklist](STORE.md) for Store builds. This channel uses a separate build, an assigned package identity and Store-managed signing and updates. Never submit the preview file or the GitHub MSI as the MSIX package.

The [v3.5.2 desktop release](https://github.com/Plokasmo/rust-optimizer/releases/tag/v3.5.2) was published unsigned. Its [one-time workflow](.github/workflows/release-binds.yml) is date-limited to December 23, 2026.

## Optional desktop signing

There is no active SignPath approval. The following steps are reference material for a future application.

### Application record

1. Confirm [GitHub two-factor authentication](https://github.com/settings/security) and require MFA for everyone with repository or SignPath access. Review the [Foundation conditions](https://signpath.org/terms), [code signing policy](SIGNING.md), [privacy policy](PRIVACY.md) and [MIT license](LICENSE). Confirm you control the project and rights to its code and artwork.
2. Complete the [SignPath Foundation application](https://signpath.org/apply) with your own contact details. Link the [repository](https://github.com/Plokasmo/rust-optimizer), [public releases](https://github.com/Plokasmo/rust-optimizer/releases), [build runs](https://github.com/Plokasmo/rust-optimizer/actions/workflows/windows.yml) and [upgrade tests](https://github.com/Plokasmo/rust-optimizer/actions/workflows/test-upgrade.yml). Supply genuine community or usage evidence if requested. This is a new project and the Foundation considers reputation when deciding eligibility.
3. Answer questions about previous detections accurately. Include the affected filename, build and any Microsoft review outcome. A clean scan of a different version cannot resolve a historical detection.

Suggested project description to adapt for the form

> RUST OPTIMIZER is an MIT-licensed Windows utility for the Steam edition of Rust. It backs up and edits game settings, compares graphics profiles and helps players check server latency. Optional Windows, Steam and Ethernet changes have review and restore controls. The Ethernet helper requests elevation to change the selected adapter. Live benchmarking and server joins can use the clipboard and send game console input. Startup checks GitHub Releases. Downloads require user action. The project needs Authenticode signing for a PowerShell helper, WPF executable and MSI. GitHub-hosted Windows runners build them in sequence from the same commit, with a separate manual approval for each file.

### After the Foundation accepts the project

1. Enable SignPath MFA and follow the Foundation’s onboarding instructions. Authorize the [SignPath GitHub App](https://github.com/apps/signpath) for **Plokasmo/rust-optimizer only**. In SignPath, link the GitHub.com trusted build system to the project and restrict the origin to this repository, the Windows signing workflow and main. See [the GitHub integration guide](https://docs.signpath.io/trusted-build-systems/github).
2. Use project slug `rust-optimizer` and policy slug `release-signing` or the equivalents assigned to you. Require manual approval by Plokasmo for every request. Give the automation identity submitter access only. Ask the Foundation to enable the three configurations below if they administer your settings.

| Artifact configuration slug | XML to import | Expected file in the GitHub artifact |
| --- | --- | --- |
| `helper` | [helper.xml](signpath/helper.xml) | Ethernet.ps1 |
| `app` | [app.xml](signpath/app.xml) | Rust Optimizer.exe with the four-part version from app.manifest |
| `installer` | [installer.xml](signpath/installer.xml) | RustOptimizer.msi containing the two already signed files |

3. Open the [signpath GitHub environment](https://github.com/Plokasmo/rust-optimizer/settings/environments/31526165894/edit). Leave its deployment branch restricted to main. Add **SIGNPATH_ORGANIZATION_ID** as an environment variable and **SIGNPATH_API_TOKEN** as an environment secret. If necessary, override the default slugs with environment variables **SIGNPATH_PROJECT_SLUG** and **SIGNPATH_SIGNING_POLICY_SLUG**. Never put tokens in code, workflow inputs, issues or chat.
4. Confirm the Foundation accepts the XML and three-request sequence. Update the public policy’s status after acceptance. For the first signed release, include the Foundation credit from [SIGNING.md](SIGNING.md) and the actual publisher name.

### Create a signed release

1. Review the source and build workflow, check the candidate version is higher than all published tags, and run [Windows build and signing](https://github.com/Plokasmo/rust-optimizer/actions/workflows/windows.yml) on main. Leave the checkbox empty for a test build. Check it only when ready to submit for signing.
2. The signed path starts after an unsigned build and tests pass. Compare each SignPath request with the GitHub run, repository, commit, version, expected filenames and signing policy. Approve only matching requests. Each request waits up to one hour. The script must be signed before compiling the app because the app pins the script’s hash. The MSI contains the signed executable and script.
3. Check the draft in [Releases](https://github.com/Plokasmo/rust-optimizer/releases). Verify all signatures, publisher, timestamps, hashes, version and release notes. Scan the files, review any warnings and test on a separate machine. Publish the draft as a stable release manually when satisfied. A failed signing workflow must never be replaced with an unsigned test artifact.
4. Run [Test Windows upgrade](https://github.com/Plokasmo/rust-optimizer/actions/workflows/test-upgrade.yml) and confirm an earlier working updater detects the new version. Rotate a compromised signing token in SignPath and update the environment secret before continuing.

## Check the local bundle

Extract the full publishing ZIP into an empty folder. Open PowerShell there and run `.\Publish.ps1`. This checks the files against the build manifest offline. It is also safe to inspect the scripts in a text editor. These local checksums detect accidental changes. They cannot establish who built the files.

The `dist` folder contains the Windows installer, portable ZIP and `SHA256SUMS.txt`. Only those three assets go on a GitHub release. The publishing ZIP is for the maintainer. The uploader copies only the listed source files into a separate clone and leaves unrelated working folders alone.

## Building locally

1. Review the source and build on a trusted Windows PC. To rebuild use `.\Build.ps1 -Test -Package`. Packaging needs the .NET SDK, a compatible .NET runtime and the WiX build tool. The first package build downloads [WiX 4.0.6](https://www.nuget.org/packages/wix/4.0.6) from NuGet into `obj\tools`. Signing is strongly recommended before distributing software.
2. To sign, install your own trusted code-signing certificate in the current user's Personal store and run `.\Build.ps1 -Test -Package -SignThumbprint YOUR_THUMBPRINT`. This timestamps and signs the packaged Ethernet script, executable and MSI. Never include a certificate private key, credentials or user files. Check each signature with `Get-AuthenticodeSignature`. An unsigned build does not provide verified publisher identity.
3. Scan `dist` in Windows Security. If Windows reports a threat, pause distribution and investigate. Keep protections on. Use [Microsoft’s file submission portal](https://www.microsoft.com/en-us/wdsi/filesubmission) for an assessment of suspected incorrect detections. Check the installer, shortcut and an upgrade from the previous release on a separate test PC or Windows VM.
4. Install [Git](https://git-scm.com/download/win) and [GitHub CLI](https://cli.github.com/). Run `gh auth login --hostname github.com` for Plokasmo, choose HTTPS and configure Git credentials with `gh auth setup-git --hostname github.com` if necessary. No token belongs in the source tree.

## Local release path without SignPath

For Foundation signing use the workflow above. The local publisher is separate. It cannot provide a Foundation signature and it publishes immediately.

Run `.\Publish.ps1 -Publish` only when you want the source and binaries to become public. This [creates the public repository](https://cli.github.com/manual/gh_repo_create) if missing, checks the account and visibility, pushes the listed sources and [creates a stable release](https://cli.github.com/manual/gh_release_create) against that commit. It never force-pushes or replaces release tags. If an upload is interrupted, inspect the repository, tags and any draft before retrying.

Open [the latest GitHub release](https://github.com/Plokasmo/rust-optimizer/releases/latest) after publishing. Check that the installer asset is named `RustOptimizer.msi` and has a SHA-256 digest in the release API. Open an older build to confirm it offers the new release. Close Rust and finish active jobs before accepting the upgrade.

## Next release

Advance the three-part version in `app.manifest` and keep the fourth field zero. Rebuild, test and repeat. Keep the MSI UpgradeCode unchanged. The tag is `vMAJOR.MINOR.PATCH`. The installed name remains RUST OPTIMIZER. If moving the repository, review the hard-coded update source and publish in advance to the old location.
