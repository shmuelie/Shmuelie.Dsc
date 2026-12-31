# Shmuelie.Dsc.Tools.Windows (`shmuelie-dsc-windows`)

.NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.Windows/*` Windows-focused resources over both CLI (`get`/`test`/`set`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Windows
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-windows-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-windows manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Windows/RegistryJsonString` (`registry-json-string`)
- `Shmuelie.Dsc.Windows/ScheduledTask` (`scheduled-task`)
- `Shmuelie.Dsc.Windows/LocalGroupMember` (`local-group-member`)
- `Shmuelie.Dsc.Windows/VsSettings` (`vs-settings`)
- `Shmuelie.Dsc.Windows/EnvironmentPath` (`environment-path`)
- `Shmuelie.Dsc.Windows/DevDriveFilters` (`dev-drive-filters`)
- `Shmuelie.Dsc.Windows/VsExtension` (`vs-extension`)
- `Shmuelie.Dsc.Windows/VsComponents` (`vs-components`)
