# Shmuelie.Dsc.Tools.Store (`shmuelie-dsc-store`)

.NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.Store/*` Microsoft Store CLI (`store.exe`) resources over both CLI (`get`/`test`/`set`/`export`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Store
```

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-store manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Store/App` (`app`)
- `Shmuelie.Dsc.Store/AppUpdates` (`app-updates`)
