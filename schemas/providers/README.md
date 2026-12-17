# Provider Schema Snapshots & Provenance Audit

This directory stores versioned JSON Schema snapshots and `dsc-resourcegen`-compatible `manifest.json` files for per-provider resource packages under `src/Shmuelie.Dsc.Resources.*`, enabling offline regeneration and schema-diff review in CI.

## Provider Provenance Audit

| Package | DSC Resource Type(s) | Upstream Source / Provenance | Snapshot Path |
| --- | --- | --- | --- |
| `Shmuelie.Dsc.Resources.FileSystem` | `Microsoft.Filesystem.File/Content` | `PowerShell/DSC` `v3.3.0` (`4b492407ef4a9875c78986bbb08e1db277581ec9`, `resources/filecontent/filecontent.dsc.resource.json`) | `schemas/providers/FileSystem/` |
| `Shmuelie.Dsc.Resources.WindowsUpdate` | `Microsoft.Windows/UpdateList` | `PowerShell/DSC` `v3.3.0` (`4b492407ef4a9875c78986bbb08e1db277581ec9`, `resources/WindowsUpdate/windowsupdate.dsc.resource.json`) | `schemas/providers/WindowsUpdate/` |
| `Shmuelie.Dsc.Resources.WindowsDeveloper` | `Microsoft.Windows.Developer/DeveloperMode`, `EnableDarkMode`, `ShowSecondsInClock`, `WindowsExplorer` | `Microsoft.Windows.Developer` PowerShell Gallery DSC module (`v0.2.x` WinGet Configuration / Dev Home resources) | `schemas/providers/WindowsDeveloper/` |
| `Shmuelie.Dsc.Resources.WinGet` | `Microsoft.WinGet/Package` | `microsoft/winget-cli` (`Microsoft.WinGet.DSC` / `winget dscv3-resource`) | Tracked upstream (`winget-cli`) |
| `Shmuelie.Dsc.Resources.PSResourceGet` | `Microsoft.PowerShell.PSResourceGet/PSResourceList` | `PowerShell/PSResourceGet` DSC v3 resource (`PSResourceList`) | Tracked upstream (`PSResourceGet`) |
| `Shmuelie.Dsc.Resources.VisualStudio` | `Microsoft.VisualStudio.DSC/VSComponents` | `Microsoft.VisualStudio.DSC` (`VSComponents` resource: `productId`, `channelId`, `installationPath`, `components`, `includeRecommended`, `_exist`, `_inDesiredState`, `_metadata`) | Audited against published Visual Studio DSC schema |
| `Shmuelie.Dsc.Resources.Appx` | `Microsoft.Appx/Package` | `Microsoft.Appx` MSIX/Appx DSC resource (`packageFamilyName`, `name`, `path`, `version`, `forceApplicationShutdown`, `allowUnsigned`, `installed`, `_exist`, `_inDesiredState`, `_metadata`) | Audited against published Windows Appx DSC schema |
| `Shmuelie.Dsc.Resources.Git` | `Microsoft.Git/Clone` | `Microsoft.Git` DSC resource (`url`, `path`, `branch`, `depth`, `_exist`, `_inDesiredState`, `_metadata`) | Audited against published Git DSC resource schema |

## Refreshing Snapshots & Reviewing Schema Diffs

1. Capture fresh upstream schemas using `dsc-resourcegen snapshot` (or extract `schema.embedded` from an upstream release manifest):
   ```powershell
   dsc-resourcegen snapshot --resource "Microsoft.Filesystem.File/*" --output schemas/providers/FileSystem --namespace Shmuelie.Dsc.Resources.FileSystem
   ```
2. Preview code generation offline against any checked-in provider `manifest.json`:
   ```powershell
   dsc-resourcegen generate --manifest schemas/providers/FileSystem/manifest.json --stdout
   ```
3. Diff the updated schema snapshot and generated models in a pull request, then run `dotnet test --solution Shmuelie.Dsc.slnx -c Release`.
