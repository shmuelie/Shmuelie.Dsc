# Shmuelie.Dsc.Tools.PowerShell (`shmuelie-dsc-powershell`)

Cross-platform .NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.PowerShell/*` resources over both CLI (`get`/`test`/`set`/`delete`/`export`/`schema`/`--what-if`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.PowerShell
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-powershell-<rid>.zip` / `.tar.gz`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-powershell manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.PowerShell/PSResourceRepository` (`ps-resource-repository`) — Manage `Microsoft.PowerShell.PSResourceGet` repository registrations (`PSResourceRepository.xml`).
- `Shmuelie.Dsc.PowerShell/PSResourceRepositoryList` (`ps-resource-repository-list`) — Reconcile multiple `Microsoft.PowerShell.PSResourceGet` repository registrations in a single batched pass.
- `Shmuelie.Dsc.PowerShell/SavePSResource` (`save-ps-resource`) — Save one or more PowerShell modules to a target directory via `Save-PSResource`.
