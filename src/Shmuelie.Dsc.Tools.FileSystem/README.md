# Shmuelie.Dsc.Tools.FileSystem (`shmuelie-dsc-fs`)

Cross-platform, trim-safe, NativeAOT-compatible `.NET` tool hosting the `Shmuelie.Dsc.FileSystem` DSC v3 resources over **both** the DSC v3 CLI and persistent newline-delimited **JSON-RPC 2.0**.

## Resources

- `Shmuelie.Dsc.FileSystem/Directory` (`directory`) — Ensure a directory exists or is absent.
- `Shmuelie.Dsc.FileSystem/FileCopy` (`file-copy`) — Copy a file when missing or when its SHA-256 hash differs from source (with optional timestamped backup).
- `Shmuelie.Dsc.FileSystem/SymbolicLink` (`symbolic-link`) — Create and verify filesystem symbolic links with anchored immediate-target comparison, fail-closed case verification, and optional timestamped backup of drifted regular files (`backupExisting`).

## Usage

Install as a `.NET` global tool, or download a standalone NativeAOT archive (`shmuelie-dsc-fs-<rid>.zip` / `.tar.gz`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

```powershell
dotnet tool install -g Shmuelie.Dsc.Tools.FileSystem

# Print combined DSC v3 manifest bundle (defaults to CLI transport for DSC 3.3+ compatibility; pass --transport both for DSC 3.4+ JSON-RPC)
shmuelie-dsc-fs manifest print

# Export manifests into a DSC_RESOURCE_PATH directory
shmuelie-dsc-fs manifest export --dir ~/.dsc/manifests --bundle

# Invoke via CLI
'{"path":"/tmp/demo","ensure":true}' | shmuelie-dsc-fs directory set

# Start persistent JSON-RPC 2.0 server over stdio
shmuelie-dsc-fs rpc
```
