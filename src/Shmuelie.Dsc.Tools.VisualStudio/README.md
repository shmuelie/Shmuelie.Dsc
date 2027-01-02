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
