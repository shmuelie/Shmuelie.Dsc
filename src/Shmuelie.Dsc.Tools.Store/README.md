# Shmuelie.Dsc.Tools.Store (`shmuelie-dsc-store`)

.NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.Store/*` Microsoft Store CLI (`store.exe`) resources over both CLI (`get`/`test`/`set`/`export`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Store
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-store-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-store manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Store/App` (`app`)
- `Shmuelie.Dsc.Store/AppUpdates` (`app-updates`)
