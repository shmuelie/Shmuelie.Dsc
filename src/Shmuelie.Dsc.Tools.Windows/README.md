# Shmuelie.Dsc.Tools.Windows (`shmuelie-dsc-windows`)

.NET 10 DSC v3 tool hosting the `Shmuelie.Dsc.Windows/*` Windows-focused resources over both CLI (`get`/`test`/`set`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Windows
```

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
