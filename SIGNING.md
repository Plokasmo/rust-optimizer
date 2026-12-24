# Code signing policy

**Current status.** The current GitHub downloads are unsigned. The project has no active SignPath approval. Microsoft Store distribution is in preparation. Microsoft signs an MSIX after Store certification. Local preview packages are unsigned and use a temporary identity. See [Microsoft’s signing guidance](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options).

For releases accepted and signed under the Foundation program, the applicable credit will be “Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).” Those terms apply only to releases explicitly identified as Foundation-signed.

## Responsibility

[Plokasmo](https://github.com/Plokasmo) is the repository owner, committer, reviewer and designated signing approver. External contributions require maintainer review. Each signing request requires manual approval in SignPath. Anyone with these roles must use multi-factor authentication on GitHub and SignPath.

## What gets signed

The [Windows workflow](.github/workflows/windows.yml) builds from a specific commit. Only a manual run on the main branch of Plokasmo/rust-optimizer is eligible for signing. The approver must review the source, dependencies, workflow, version and each artifact against the same commit before approving.

1. Sign the reviewed Ethernet helper. The build compares its script content to the source and embeds the returned file’s SHA-256 hash in the app.
2. Build and test the desktop executable. Sign the executable and verify its publisher, product name and version.
3. Build the MSI with those exact files, verify the embedded payload and sign the installer. Validate the returned installer and create checksums for the final MSI and portable ZIP.

The ZIP contains individually signed executable files. Releases require a separate publishing decision. A failed signing check stops the signing job. The unsigned test build is never a substitute for signed release files.

## Checking a download

Use the [official releases](https://github.com/Plokasmo/rust-optimizer/releases). For a release marked signed, open **Properties → Digital Signatures** on the installer, app or script. Check Windows reports a valid timestamped signature from the publisher listed in that release. You can also use `Get-AuthenticodeSignature` in PowerShell. Compare `Get-FileHash` for the MSI or ZIP with SHA256SUMS.txt. The checksums come from the same GitHub release and provide an integrity check only.

Stop if Windows reports malware, a checksum differs or the signature does not match the release description. See [security reporting](SECURITY.md) and the [privacy policy](PRIVACY.md), including network requests and third-party services.
