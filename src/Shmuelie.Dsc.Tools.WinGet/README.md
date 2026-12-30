# Shmuelie.Dsc.Tools.WinGet (`shmuelie-dsc-winget`)

Windows .NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.WinGet/*` resources over both CLI (`get`/`test`/`set`/`delete`/`export`/`schema`/`--what-if`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.WinGet
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-winget-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-winget manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.WinGet/WinGetPin` (`winget-pin`) — Manage `winget pin` (`Pinning`, `Blocking`, `Gating`) rules.
