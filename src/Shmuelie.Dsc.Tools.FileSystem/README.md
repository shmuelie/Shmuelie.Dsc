# Shmuelie.Dsc.Tools.FileSystem (`shmuelie-dsc-fs`)

Cross-platform, trim-safe, NativeAOT-compatible `.NET` tool hosting the `Shmuelie.Dsc.FileSystem` DSC v3 resources over **both** the DSC v3 CLI and persistent newline-delimited **JSON-RPC 2.0**.

## Resources

- `Shmuelie.Dsc.FileSystem/Directory` (`directory`) — Ensure a directory exists or is absent.
- `Shmuelie.Dsc.FileSystem/FileCopy` (`file-copy`) — Copy a file when missing or when its SHA-256 hash differs from source (with optional timestamped backup).
- `Shmuelie.Dsc.FileSystem/SymbolicLink` (`symbolic-link`) — Create and verify filesystem symbolic links with anchored immediate-target comparison and fail-closed case verification.

## Usage

```powershell
dotnet tool install -g Shmuelie.Dsc.Tools.FileSystem

# Print combined DSC v3 manifest bundle (declares both CLI and JSON-RPC transports)
shmuelie-dsc-fs manifest print

# Export manifests into a DSC_RESOURCE_PATH directory
shmuelie-dsc-fs manifest export --dir ~/.dsc/manifests --bundle

# Invoke via CLI
'{"path":"/tmp/demo","ensure":true}' | shmuelie-dsc-fs directory set

# Start persistent JSON-RPC 2.0 server over stdio
shmuelie-dsc-fs rpc
```
