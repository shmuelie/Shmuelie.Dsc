# Shmuelie.Dsc.Tools.Windows (`shmuelie-dsc-windows`)

.NET 11 DSC v3 tool hosting the `Shmuelie.Dsc.Windows/*` Windows-focused resources over both CLI (`get`/`test`/`set`/`schema`) and persistent JSON-RPC 2.0 (`rpc`).

## Install

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.Windows
```

Or download a standalone NativeAOT archive (`shmuelie-dsc-windows-win-x64.zip` / `win-arm64.zip`, including pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt`) from [GitHub Releases](https://github.com/shmuelie/Shmuelie.Dsc/releases) — no `.NET` runtime required.

## Export DSC v3 Manifests

```bash
# Default emits DSC 3.3-compatible CLI manifests; pass --transport both for DSC 3.4+ JSON-RPC
shmuelie-dsc-windows manifest export --dir ./manifests
```

## Resources

- `Shmuelie.Dsc.Windows/RegistryJsonString` (`registry-json-string`)
- `Shmuelie.Dsc.Windows/ScheduledTask` (`scheduled-task`)
- `Shmuelie.Dsc.Windows/LocalGroupMember` (`local-group-member`)
- `Shmuelie.Dsc.Windows/EnvironmentPath` (`environment-path`)
- `Shmuelie.Dsc.Windows/DevDriveFilters` (`dev-drive-filters`)
- `Shmuelie.Dsc.Windows/DevDrive` (`dev-drive`)

## Provision a Dev Drive

Run elevated on a Dev Drive-capable Windows version with the Windows Storage
PowerShell module (`powershell.exe`) and `fsutil.exe` available.

```powershell
'{"driveLetter":"D","minimumSizeGb":50,"label":"Development"}' |
    shmuelie-dsc-windows dev-drive set --what-if
```

Remove `--what-if` to apply the plan. `get` reports `exists`, `isDevDrive`,
`fileSystem`, `sizeGb`, and the current label; `test` checks ReFS Dev Drive
optimization, the minimum size, and the requested label. Omit `label` to preserve
an existing label. Label-only changes use `Set-Volume`, never reformatting.

- **Existing formatted volumes are protected:** NTFS, FAT32, and non-Dev-Drive
  ReFS cause an actionable error in `get`, `test`, and `set`. Choose a different
  drive letter or back up and manually prepare a RAW partition.
- **Existing RAW partitions:** a partition of at least `minimumSizeGb` is
  formatted as ReFS with `Format-Volume -DevDrive`, even with multiple disks or
  `autoShrinkSingleDisk: false`. Existing undersized partitions are never resized.
- **Missing partitions:** automatic creation requires exactly one online,
  writable, initialized disk and `autoShrinkSingleDisk: true` (default).
  Otherwise, create an unformatted partition at the target letter in Disk Management.
- **Single-disk creation:** use a sufficiently large contiguous unallocated
  extent first. Otherwise shrink `sourceDriveLetter` (default `"C"`, healthy NTFS)
  by half its free space, limited by the supported partition minimum and rounded
  down to whole GiB. The new extent must meet `minimumSizeGb` (default 50), and
  the source must retain `sourceMinFreeSpaceGb` (default 100). Separate unallocated
  extents are not added together. An unsafe plan fails before any disk writes.
- **What-if:** reads current storage state, traces planned resize/create/format
  or label actions, and returns a simulated after-state without disk modifications.

Back up important data before applying any partition operation. This resource
does not initialize disks, delete partitions, convert existing filesystems,
change Dev Drive filter policy, or expand existing Dev Drives. Once compliant,
repeated `set` calls perform no writes.
