# Shmuelie.Dsc.Tools.VisualStudio (`shmuelie-dsc-vs`)

.NET 11 Windows DSC v3 tool hosting the `Shmuelie.Dsc.VisualStudio/*` resources over both CLI (`get`/`test`/`set`/`delete`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.VisualStudio
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-vs-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
shmuelie-dsc-vs manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.VisualStudio/VsSettings` (`vs-settings`)
- `Shmuelie.Dsc.VisualStudio/VsExtension` (`vs-extension`)
- `Shmuelie.Dsc.VisualStudio/VsExtensionList` (`vs-extension-list`)
- `Shmuelie.Dsc.VisualStudio/VsComponents` (`vs-components`)
- `Shmuelie.Dsc.VisualStudio/VsInstance` (`vs-instance`)

## Install or Uninstall a Visual Studio Instance

`vs-instance` supports `get`, `test`, `set`, `delete`, and `set --what-if`. Discovery uses `vswhere.exe` with exact, case-insensitive `channelId` matching and optional normalized `installPath` matching.

```powershell
'{"productId":"Microsoft.VisualStudio.Product.Enterprise","channelId":"VisualStudio.18.Canary","channelUri":"https://example.org/vs/channel","installPath":"C:\\VS\\Canary"}' | shmuelie-dsc-vs vs-instance set
```

Installation uses Visual Studio Installer `setup.exe install`, with optional `--channelUri`, `--installChannelUri` (defaults to `channelUri`), `--installPath`, and `--config` from an existing `vsConfigFile`. Recommended components are included by default; set `includeRecommended` to `false` to omit them.

Set `_exist` to `false` or use `delete` to run `setup.exe uninstall` against the detected installation path. Already-converged states are no-ops. Both operations wait for active `setup` processes, use `--quiet --norestart`, and default to a `3600`-second timeout (`timeoutSeconds`).

Exit codes `0`, `3010`, and `862968` are accepted; `3010` reports `_restartRequired`. Installer output is captured separately from DSC JSON output. `--what-if` previews the change without launching or waiting for the installer. Visual Studio Installer must already be installed; this resource does not bootstrap it or seed authentication token caches.

## Manage Extensions Across Instances

`vs-extension` still requires `extensionId` and targets the single best instance by default. Set `allInstances` to `true` to converge every instance matching optional `productId` and `channelId` (an exact channel ID or major-version prefix such as `"18"`). Read-only `installedInstances` lists where the extension is installed.

`vs-extension-list` accepts `vsextPath`, inline `extensions`, or both, and defaults `allInstances` to `true`. Standard `.vsext` entries supply `vsixId`, `downloadUrl`, and/or a `moreInfoUrl` whose `itemName` query parameter resolves the Marketplace item. Inline entries require `vsixId` and optionally specify `marketplaceName` or `vsixPath`. Inline entries override manifest entries with the same case-insensitive identity; the merged list must contain at least one extension.

```powershell
'{"channelId":"18","extensions":[{"vsixId":"Contoso.Extension","marketplaceName":"Contoso.Sample"}]}' | shmuelie-dsc-vs vs-extension-list set --what-if
'{"channelId":"18","vsextPath":"C:\\Config\\team.vsext"}' | shmuelie-dsc-vs vs-extension-list set
```

Both resources detect per-user and per-machine installations, invoke `VSIXInstaller.exe /quiet /norepair /instanceIds:<id>` only for missing pairs, and download a required remote VSIX once for all targeted instances. Download files are created in the current working directory and removed after use, so that directory must be writable. Set `_exist` to `false` or use `delete` to uninstall only present pairs. Install exit codes `0`, `1001` (already installed), and `3010` (reboot required), and uninstall codes `0`, `1002` (not installed), and `3010` are accepted.

List results expose read-only `targetInstanceIds`, `missingExtensions`, and `installedCount` (installed instance-extension pairs). Desired installation requires every entry on every target; desired removal requires absence everywhere. With no matching targets, installation is noncompliant and a real install fails clearly; removal is a no-op. `set --what-if` never downloads or invokes the installer. All extension operations are unsupported on non-Windows systems.
