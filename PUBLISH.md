# Publishing RUST OPTIMIZER

## Check the local bundle

Extract the full publishing ZIP into an empty folder. Open PowerShell there and run `.\Publish.ps1`. This checks the files against the build manifest offline. It is also safe to inspect the scripts in a text editor. These local checksums detect accidental changes. They cannot establish who built the files.

The `dist` folder contains the Windows installer, portable ZIP and `SHA256SUMS.txt`. Only those three assets go on a GitHub release. The publishing ZIP is for the maintainer. The uploader copies only the listed source files into a separate clone and leaves unrelated working folders alone.

## Before the first public release

1. Review the source and build on a trusted Windows PC. To rebuild use `.\Build.ps1 -Test -Package`. Packaging needs the .NET SDK, a compatible .NET runtime and the WiX build tool. The first package build downloads [WiX 4.0.6](https://www.nuget.org/packages/wix/4.0.6) from NuGet into `obj\tools`. Signing is strongly recommended before distributing software.
2. To sign, install your own trusted code-signing certificate in the current user's Personal store and run `.\Build.ps1 -Test -Package -SignThumbprint YOUR_THUMBPRINT`. This timestamps and signs the packaged Ethernet script, executable and MSI. Never include a certificate private key, credentials or user files. Check each signature with `Get-AuthenticodeSignature`. An unsigned build does not provide verified publisher identity.
3. Scan `dist` in Windows Security. If Windows reports a threat, pause distribution and investigate. Keep protections on. Use [Microsoft’s file submission portal](https://www.microsoft.com/en-us/wdsi/filesubmission) for an assessment of suspected incorrect detections. Check the installer, shortcut and an upgrade from the previous release on a separate test PC or Windows VM.
4. Install [Git](https://git-scm.com/download/win) and [GitHub CLI](https://cli.github.com/). Run `gh auth login --hostname github.com` for Plokasmo, choose HTTPS and configure Git credentials with `gh auth setup-git --hostname github.com` if necessary. No token belongs in the source tree.

## Publish when ready

Run `.\Publish.ps1 -Publish` only when you want the source and binaries to become public. This [creates the public repository](https://cli.github.com/manual/gh_repo_create) if missing, checks the account and visibility, pushes the listed sources and [creates a stable release](https://cli.github.com/manual/gh_release_create) against that commit. It never force-pushes or replaces release tags. If an upload is interrupted, inspect the repository, tags and any draft before retrying.

Open [the latest GitHub release](https://github.com/Plokasmo/rust-optimizer/releases/latest) after publishing. Check that the installer asset is named `RustOptimizer.msi` and has a SHA-256 digest in the release API. Open an older build to confirm it offers the new release. Close Rust and finish active jobs before accepting the upgrade.

## Next release

Advance the three-part version in `app.manifest` and keep the fourth field zero. Rebuild, test and repeat. Keep the MSI UpgradeCode unchanged. The tag is `vMAJOR.MINOR.PATCH`. The installed name remains RUST OPTIMIZER. If moving the repository, review the hard-coded update source and publish in advance to the old location.
