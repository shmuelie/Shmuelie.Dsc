# Shmuelie.Dsc.Tools.DotNet (`shmuelie-dsc-dotnet`)

Cross-platform .NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.DotNet/*` resources over both CLI (`get`/`test`/`set`/`delete`/`export`/`schema`/`--what-if`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.DotNet
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-dotnet-<rid>.zip` / `.tar.gz`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests with embedded schemas; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-dotnet manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.DotNet/DotNetTool` (`dotnet-tool`) — Manage single or batched .NET global/tool-path CLI tools via `dotnet tool` with a single `dotnet tool list` probe per invocation.
