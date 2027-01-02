# Shmuelie.Dsc.Tools.FileSystem (`shmuelie-dsc-fs`)

Cross-platform, trim-safe, NativeAOT-compatible `.NET` tool hosting the `Shmuelie.Dsc.FileSystem` DSC v3 resources over **both** the DSC v3 CLI and persistent newline-delimited **JSON-RPC 2.0**.

## Resources

- `Shmuelie.Dsc.FileSystem/Directory` (`directory`) — Ensure a directory exists or is absent.
- `Shmuelie.Dsc.FileSystem/FileCopy` (`file-copy`) — Copy a file when missing or when its SHA-256 hash differs from source (with optional timestamped backup).
- `Shmuelie.Dsc.FileSystem/SymbolicLink` (`symbolic-link`) — Create and verify filesystem symbolic links with anchored immediate-target comparison, fail-closed case verification, and optional timestamped backup of drifted regular files (`backupExisting`).
- `Shmuelie.Dsc.FileSystem/TextFile` (`text-file`) — Manage inline UTF-8 text with optional Windows Known Folder resolution, safe symlink replacement, atomic writes, and timestamped drift backups.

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

## Text files

```powershell
# Preview an inline UTF-8 file under the redirected Documents known folder
'{"path":"settings\\app.conf","knownFolder":"MyDocuments","content":"enabled=true\n","lineEnding":"CrLf","backupExisting":true}' |
    shmuelie-dsc-fs text-file set --what-if

# Create or update a file at an explicit path
'{"path":"C:\\Config\\app.conf","content":"enabled=true\n"}' |
    shmuelie-dsc-fs text-file set

# Remove the file (or unlink a legacy symlink without touching its target)
'{"path":"C:\\Config\\app.conf","_exist":false}' |
    shmuelie-dsc-fs text-file set
```

`text-file` supports `get`, `test`, `set`, `delete`, and `set --what-if`. Content is required for `test` and `set` when `_exist` is true (the default). `get` and `delete` need only the path and optional known folder. What-if reports the predicted state without creating, replacing, backing up, or removing files.

`ignoreLineEndings: true` treats CRLF and LF as equal without rewriting an otherwise compliant file. `lineEnding` optionally normalizes supplied content to `Lf` or `CrLf` when a write is needed; omitted or `Preserve` retains the supplied text's line endings.

`replaceSymlink` defaults to true and unlinks an existing symlink or reparse point before writing; false refuses replacement with an actionable error. Symlink targets and other hardlinks are never overwritten. A regular directory at the path is always rejected. `backupExisting: true` preserves a drifted regular file as `<path>.drift-backup-<yyyyMMdd-HHmmss>`, adding a numeric suffix if necessary. Known-folder paths must be relative and stay within the resolved folder.
