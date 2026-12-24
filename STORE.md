# Microsoft Store submission

## Account owner

1. [Register with Microsoft](https://storedeveloper.microsoft.com/) and complete identity verification privately. Choose the account type that describes you. Review and accept the developer agreement yourself.
2. In [Partner Center](https://partner.microsoft.com/dashboard/windows/overview), create a new **MSIX app** and reserve **RUST OPTIMIZER**. If the name is unavailable, choose an available name and update the package display name and listing together before submitting.
3. Open **Product management → Product identity**. Copy the three public fields below. A screenshot cropped to those fields also works. Leave out passwords, verification codes, ID documents and credentials.

| Microsoft field | Local identity field |
| --- | --- |
| Package/Identity/Name | Name |
| Package/Identity/Publisher | Publisher |
| Package/Properties/PublisherDisplayName | PublisherDisplayName |

## Package handoff

The preview uses a placeholder identity. **Do not install or upload PREVIEW-ONLY.msix**. Once Microsoft assigns the three values the maintainer can build the real package. Players never run a packaging script, install a certificate or change Windows security settings.

For a new submission, upload **Store-upload/RustOptimizer.msix** under Packages. Use the files in **Listing** for the English description, logo and screenshots. Include the privacy and support URLs. Paste the full-trust explanation and certification notes in the appropriate non-public fields. Complete the required ratings, declarations, countries and pricing, then review and submit. Microsoft decides certification and signs the approved Store package.

After approval, verify a clean install through the Store, then check Play, saving, restoring, game launch, the optional overlay and a Store update. Share the Store listing link instead of the developer package.

## Maintainer build

On Windows with .NET Framework 4.8 and the Windows SDK, run `.\Store.ps1 -Preview` for local checks. This builds the Store variant, renders the listing with sample data, packs using MakeAppx and verifies extracted files. It does not publish or install anything.

For the actual build, put the assigned values in an untracked `Store.identity.json` in the project directory and run `.\Store.ps1 -IdentityPath .\Store.identity.json`.

```json
{
  "Name": "<Package/Identity/Name>",
  "Publisher": "<Package/Identity/Publisher including CN=>",
  "PublisherDisplayName": "<Package/Properties/PublisherDisplayName>"
}
```

The package uses only the full-trust desktop capability. It relies on Store updates, uses Windows Settings links for game mode, capture and graphics preferences, and tests network latency without administrator privileges. Store-local data is separate from the desktop distribution. Game and Steam file changes can survive uninstallation. Restore them before removing the app.

[Microsoft identity instructions](https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details) · [MSIX package requirements](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements) · [Store signing](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options)
