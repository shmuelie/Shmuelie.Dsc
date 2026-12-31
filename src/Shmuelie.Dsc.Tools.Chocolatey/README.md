# Shmuelie.Dsc.Tools.Chocolatey (`shmuelie-dsc-chocolatey`)

.NET 11 Windows DSC v3 tool hosting `Shmuelie.Dsc.Chocolatey/ChocoInstaller` over both CLI (`get`/`test`/`set`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Chocolatey
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-chocolatey-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests with schema.embedded; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-chocolatey manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Chocolatey/ChocoInstaller` (`choco-installer`)
