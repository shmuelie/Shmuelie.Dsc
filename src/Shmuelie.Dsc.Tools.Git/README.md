# Shmuelie.Dsc.Tools.Git (`shmuelie-dsc-git`)

Cross-platform .NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.Git/*` resources over both CLI (`get`/`test`/`set`/`schema`/`--what-if`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Git
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-git-<rid>.zip` / `.tar.gz`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-git manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Git/GitRepository` (`git-repository`) — Declaratively clone and verify local Git repository checkouts without discarding uncommitted local changes.
