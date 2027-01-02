# Shmuelie.Dsc.Resources.Shmuelie.Chocolatey

Strongly-typed, NativeAOT-compatible .NET 10 & .NET 11 DSC v3 resource models and a source-generated `System.Text.Json` serializer context for the `Shmuelie.Dsc.Chocolatey` resources hosted by `Shmuelie.Dsc.Tools.Chocolatey` (`shmuelie-dsc-chocolatey`).

## Resource Types

- `ChocoInstallerResource` / `ChocoInstallerProperties` (`Shmuelie.Dsc.Chocolatey/ChocoInstaller`)
- `ChocoShimResource` / `ChocoShimProperties` (`Shmuelie.Dsc.Chocolatey/ChocoShim`)

## Chocolatey Shims

`ChocoShimProperties` manages `<ChocolateyInstall>\bin\<name>.exe`. Use a plain
`name` without `.exe`, path separators, control characters, or a leading `-`.
`targetPath` must be a full executable path for `test` and `set` when `_exist`
is omitted or `true`. Set `_exist: false` to remove a shim without a target.

Optional `gui` (default `false`) and `command` embed the GUI flag and default
arguments. `installDirectory` overrides the process `ChocolateyInstall`, then
the machine variable, then `C:\ProgramData\chocolatey`. Read-only `shimPath` and
`resolvedTargetPath` report the shim location and inspectable target.
