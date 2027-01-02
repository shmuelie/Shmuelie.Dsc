# Shmuelie.Dsc.Resources.Shmuelie.FileSystem

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the `Shmuelie.Dsc.FileSystem` resources hosted by `Shmuelie.Dsc.Tools.FileSystem` (`shmuelie-dsc-fs`).

## Resource Types

- `DirectoryResource` / `DirectoryProperties` (`Shmuelie.Dsc.FileSystem/Directory`)
- `FileCopyResource` / `FileCopyProperties` (`Shmuelie.Dsc.FileSystem/FileCopy`)
- `SymbolicLinkResource` / `SymbolicLinkProperties` (`Shmuelie.Dsc.FileSystem/SymbolicLink`)
- `TextFileResource` / `TextFileProperties` (`Shmuelie.Dsc.FileSystem/TextFile`)

## Managed text files

`TextFileProperties` manages inline UTF-8 `content` at `path`. Set `knownFolder` (for example, `MyDocuments`) to resolve a relative path using the current user's Windows Known Folder, including OneDrive Known Folder Move redirection. Rooted paths and paths escaping the known folder are rejected.

Content is required when `_exist` is true (the default); an empty string creates an empty file. `ignoreLineEndings` defaults to false and optionally treats CRLF and LF as equal. `lineEnding` accepts `Preserve`, `Lf`, or `CrLf` and controls normalization of the supplied content when writing.

`replaceSymlink` defaults to true: existing symlinks and reparse points are unlinked without modifying their targets. Setting it to false refuses replacement. Atomic writes also break hardlinks without modifying other links. `backupExisting` defaults to false; when enabled, drifted regular files are moved to `<path>.drift-backup-<yyyyMMdd-HHmmss>` (with a numeric suffix on collision). `_exist: false` removes a file or link, never a regular directory.

Read-only `resolvedPath`, `isSymbolicLink`, `contentSha256`, and `inSync` report observed state. A symlink is never in sync with a managed regular file, and its content and hash are not read.
