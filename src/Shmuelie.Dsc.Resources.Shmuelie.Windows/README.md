# Shmuelie.Dsc.Resources.Shmuelie.Windows

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the `Shmuelie.Dsc.Windows` resources hosted by `Shmuelie.Dsc.Tools.Windows` (`shmuelie-dsc-windows`).

## Resource Types

- `RegistryJsonStringResource` / `RegistryJsonStringProperties` (`Shmuelie.Dsc.Windows/RegistryJsonString`)
- `ScheduledTaskResource` / `ScheduledTaskProperties` (`Shmuelie.Dsc.Windows/ScheduledTask`)
- `LocalGroupMemberResource` / `LocalGroupMemberProperties` (`Shmuelie.Dsc.Windows/LocalGroupMember`)
- `EnvironmentPathResource` / `EnvironmentPathProperties` (`Shmuelie.Dsc.Windows/EnvironmentPath`)
- `DevDriveFiltersResource` / `DevDriveFiltersProperties` (`Shmuelie.Dsc.Windows/DevDriveFilters`)
- `DevDriveResource` / `DevDriveProperties` (`Shmuelie.Dsc.Windows/DevDrive`)

## Dev Drive

`DevDriveProperties` requires `driveLetter` (`"D"` or `"D:"`, normalized by the tool to `"D"`).
Optional settings are `minimumSizeGb` (50), `sourceDriveLetter` (`"C"`),
`sourceMinFreeSpaceGb` (100), `autoShrinkSingleDisk` (true), and `label`.
Sizes use GiB (1,073,741,824 bytes). The read-only `exists`, `isDevDrive`,
`fileSystem`, and `sizeGb` properties report observed state.

The resource never reformats a formatted non-Dev-Drive volume. It formats an
existing sufficiently large RAW partition, or creates a partition on a single
disk using unallocated space or a safety-constrained source shrink. See the
[Windows tool documentation](../Shmuelie.Dsc.Tools.Windows/README.md) for prerequisites and safety details.
