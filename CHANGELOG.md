# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [2027-01-01] — Independent Per-Package Releases

Starting with this release, `Shmuelie.Dsc` publishes packages independently with per-package `<PackageId>/v<Version>` tags (#166).

### Added
- `Shmuelie.Dsc.Hosting` (`1.6.0`): Default `manifest print` / `manifest export` to embedded JSON Schemas (`schema.embedded` via `DscManifestSchemaMode`, #159, #167) and expose a `DeserializeProperties` hook for custom resource handler base classes (#181, #191).
- `Shmuelie.Dsc.Settings` (`1.0.0`): New NativeAOT-compatible library providing `JsonSettingsFileStore` (cross-process Windows named `Mutex` + Unix lock file, `AbandonedMutexException` recovery, atomic UTF-8 no-BOM writes, owner-only permissions), non-destructive `JsonSettingsPatcher`, and `JsonSettingsResourceHandlerBase<TProperties>` (#181, #191).
- `Shmuelie.Dsc.Resources.Shmuelie.FileSystem` / `Shmuelie.Dsc.Tools.FileSystem` (`1.6.0`): Add `Shmuelie.Dsc.FileSystem/TextFile` (`text-file`) supporting inline UTF-8 content, native Windows Known Folder resolution (including OneDrive KFM), symlink- and hardlink-safe atomic replacement, and `backupExisting` drift backups (#186, #189).
- `Shmuelie.Dsc.Resources.Shmuelie.PowerShell` / `Shmuelie.Dsc.Tools.PowerShell` (`1.6.0`): Add `Shmuelie.Dsc.PowerShell/PSResourceRepositoryList` (`ps-resource-repository-list`), canonical local/UNC/HTTP URI normalization (#163, #164, #168), `SavePSResource` exact version pinning, `includeXml`, manifest validation, and `missingModules` (#165, #169), plus automatic `AzArtifacts` credential provider inference for Azure Artifacts feeds (#194, #195).
- `Shmuelie.Dsc.Resources.Shmuelie.Windows` / `Shmuelie.Dsc.Tools.Windows` (`2.0.0`): Add `Shmuelie.Dsc.Windows/DevDrive` (`dev-drive`) for non-destructive ReFS Dev Drive provisioning and formatting (#182, #190).
- `Shmuelie.Dsc.Resources.Shmuelie.DotNet` / `Shmuelie.Dsc.Tools.DotNet` (`1.0.0`): New cross-platform `.NET` tool provider hosting `Shmuelie.Dsc.DotNet/DotNetTool` (#156, #173).
- `Shmuelie.Dsc.Resources.Shmuelie.Chocolatey` / `Shmuelie.Dsc.Tools.Chocolatey` (`1.0.0`): New Windows Chocolatey provider hosting `Shmuelie.Dsc.Chocolatey/ChocoInstaller` (#176) and `Shmuelie.Dsc.Chocolatey/ChocoShim` (`choco-shim`, #185, #187).
- `Shmuelie.Dsc.Resources.Shmuelie.GitHub` / `Shmuelie.Dsc.Tools.GitHub` (`1.0.0`) & `Shmuelie.Dsc.Resources.Shmuelie.Copilot` / `Shmuelie.Dsc.Tools.Copilot` (`1.0.0`): Dedicated cross-platform providers extracted from `DevTools` (#177).
- `Shmuelie.Dsc.Resources.Shmuelie.Python` / `Shmuelie.Dsc.Tools.Python` (`1.0.0`): Dedicated cross-platform Python provider extracted from `DevTools`, including `PipPackageList` and `UvToolList` batch resources (#160, #162, #170, #178).
- `Shmuelie.Dsc.Resources.Shmuelie.Npm` / `Shmuelie.Dsc.Tools.Npm` (`1.0.0`): Dedicated cross-platform npm provider extracted from `DevTools`, including `NpmPackageList` batch resource (#161, #171, #179).
- `Shmuelie.Dsc.Resources.Shmuelie.VisualStudio` / `Shmuelie.Dsc.Tools.VisualStudio` (`1.0.0`): Dedicated Windows Visual Studio provider extracted from `Windows`, hosting `VsSettings`, `VsComponents` (#175), `VsInstance` (`vs-instance` via `setup.exe`, #183, #188), `VsExtension` with `allInstances` multi-instance targeting, and `VsExtensionList` (`vs-extension-list` with `.vsext` manifest support, #184, #193).
- `Shmuelie.Dsc.Tools.{Store,Git,WinGet}` (`1.6.0`): Rebuilt with `Shmuelie.Dsc.Hosting 1.6.0` to ship embedded JSON Schemas (`schema.embedded`) in default manifests (#159, #167).

### Changed
- **Breaking** `Shmuelie.Dsc.Resources.Shmuelie.DevTools` / `Shmuelie.Dsc.Tools.DevTools` (`2.0.0`): Split GitHub, Copilot, Python, and npm resources into their own dedicated packages (#177, #178, #179).
- **Breaking** `Shmuelie.Dsc.Resources.Shmuelie.Windows` / `Shmuelie.Dsc.Tools.Windows` (`2.0.0`): Split Visual Studio resources into `Shmuelie.Dsc.Resources.Shmuelie.VisualStudio` and `Shmuelie.Dsc.Tools.VisualStudio` (#180).

## [1.5.0] - 2026-12-30

### Added
- `Shmuelie.Dsc.Resources.Shmuelie.FileSystem` / `Shmuelie.Dsc.Tools.FileSystem`: Add optional `backupExisting` property to `Shmuelie.Dsc.FileSystem/SymbolicLink` to move drifted regular files to `<path>.drift-backup-<yyyyMMdd-HHmmss>` (with collision-safe suffixes) before creating the symbolic link (#134, #144).
- `Shmuelie.Dsc.Resources.Shmuelie.DevTools` / `Shmuelie.Dsc.Tools.DevTools`: Add four cross-platform DSC v3 resources — `Shmuelie.Dsc.DevTools/NpmPackage` (`npm-package`, #129), `Shmuelie.Dsc.DevTools/PipPackage` (`pip-package`, #130), `Shmuelie.Dsc.DevTools/CopilotConfig` (`copilot-config`, #131), and `Shmuelie.Dsc.DevTools/GitHubReleaseAsset` (`github-release-asset`, #138) — over both CLI and JSON-RPC 2.0 (#145, #147).
- `Shmuelie.Dsc.Resources.Shmuelie.Git` / `Shmuelie.Dsc.Tools.Git`: Add dedicated cross-platform Git provider models (`net10.0`/`net11.0`) and dual-transport `.NET 11` / standalone NativeAOT tool (`shmuelie-dsc-git`) hosting `Shmuelie.Dsc.Git/GitRepository` (`git-repository`) (#128, #150).
- `Shmuelie.Dsc.Resources.Shmuelie.PowerShell` / `Shmuelie.Dsc.Tools.PowerShell`: Add dedicated cross-platform PowerShell `PSResourceGet` provider models (`net10.0`/`net11.0`) and dual-transport `.NET 11` / standalone NativeAOT tool (`shmuelie-dsc-powershell`) hosting `Shmuelie.Dsc.PowerShell/PSResourceRepository` (`ps-resource-repository`, #135) and `Shmuelie.Dsc.PowerShell/SavePSResource` (`save-ps-resource`, #136) (#151).
- `Shmuelie.Dsc.Resources.Shmuelie.Windows` / `Shmuelie.Dsc.Tools.Windows`: Add three Windows DSC v3 resources — `Shmuelie.Dsc.Windows/EnvironmentPath` (`environment-path`, #132), `Shmuelie.Dsc.Windows/DevDriveFilters` (`dev-drive-filters`, #139), and `Shmuelie.Dsc.Windows/VsExtension` (`vs-extension`, #137) (#152, #153).
- `Shmuelie.Dsc.Resources.Shmuelie.WinGet` / `Shmuelie.Dsc.Tools.WinGet`: Add dedicated Windows WinGet provider models (`net10.0`/`net11.0`) and dual-transport `.NET 11` / standalone NativeAOT tool (`shmuelie-dsc-winget`) hosting `Shmuelie.Dsc.WinGet/WinGetPin` (`winget-pin`) (#133, #153).

### Fixed
- `Shmuelie.Dsc.Hosting`: Emit standard DSC v3 single-key JSON trace lines (`{"error"|"warn"|"info"|"debug"|"trace":"..."}`) on `stderr` in CLI mode for `TraceAsync`, `ProgressAsync`, and resource error/exception exit paths so `dsc.exe` surfaces resource errors and diagnostics cleanly (#146, #148).

## [1.4.1] - 2026-12-28

### Added
- Publish standalone NativeAOT executables for all four `Shmuelie.Dsc.Tools.*` DSC v3 resource tools (`shmuelie-dsc-fs`, `shmuelie-dsc-devtools`, `shmuelie-dsc-windows`, `shmuelie-dsc-store`) on GitHub Releases (`.zip` for `win-x64`/`win-arm64`, `.tar.gz` for `linux-x64`/`linux-arm64`/`osx-arm64` on cross-platform tools) with pre-exported DSC 3.3-compatible `*.dsc.resource.json` manifests and `SHA256SUMS.txt` checksums covering all release assets (#96, #123).

## [1.4.0] - 2026-12-28

### Added
- `Shmuelie.Dsc.Resources.Shmuelie.DevTools` / `Shmuelie.Dsc.Tools.DevTools`: Add four cross-platform GitHub CLI (`gh`) DSC v3 resources — `Shmuelie.Dsc.DevTools/GitHubCliConfig` (`github-cli-config`), `Shmuelie.Dsc.DevTools/GitHubCliExtension` (`github-cli-extension`), `Shmuelie.Dsc.DevTools/GitHubCliAlias` (`github-cli-alias`), and `Shmuelie.Dsc.DevTools/GitHubCliGitCredential` (`github-cli-git-credential`) — supporting `get`, `test`, `set`, `delete`, `export`, `--what-if`, and `_exist` over both CLI and JSON-RPC 2.0 (#113, #114, #115, #116, #119).
- `Shmuelie.Dsc.Resources.Shmuelie.Store` / `Shmuelie.Dsc.Tools.Store`: Add a dedicated Microsoft Store CLI (`store.exe`) provider models library (`net10.0`/`net11.0`) and dual-transport `.NET 11` tool (`shmuelie-dsc-store`) hosting `Shmuelie.Dsc.Store/App` (`app`) and `Shmuelie.Dsc.Store/AppUpdates` (`app-updates`) over `store.exe --format jsonl` (#117, #118, #120).

## [1.3.0] - 2026-12-26

### Added
- Multi-target all 19 library packages for `net10.0` and `net11.0` (#73, #110).

### Changed
- Upgrade the repository SDK to .NET 11 (`11.0.101`) and target `net11.0` for `.NET` tools (`Shmuelie.Dsc.ResourceGen`, `Shmuelie.Dsc.Tools.*`) and the `Shmuelie.Dsc.ResourceGen.Build` MSBuild task (#73, #110).
- `Shmuelie.Dsc.ResourceGen.Build`: Update `Microsoft.Build.Framework` and `Microsoft.Build.Utilities.Core` references to `18.13.1` (#108).

## [1.2.2] - 2026-12-23

### Fixed
- `Shmuelie.Dsc.Tools.Windows`: Resolve Windows account names and SIDs canonically when comparing `ScheduledTask` `userId` and `groupId` principals (in both property-driven and `xmlPath` modes) so tasks registered with account names such as `SYSTEM`, `NT AUTHORITY\SYSTEM`, `DOMAIN\user`, or `BUILTIN\Administrators` test compliant and are idempotent on `set` (#101, #102).

## [1.2.1] - 2026-12-22

### Fixed
- `Shmuelie.Dsc.Cli`: Pass `--file -` whenever `DscCliClient` pipes JSON input on standard input across all `config` and input-bearing `resource` operations, and configure BOM-less UTF-8 `StandardInputEncoding` in `ProcessDscProcessRunner` (#92, #95).
- `Shmuelie.Dsc.Hosting` / `Shmuelie.Dsc.Tools.*`: Default `manifest export`, `manifest print`, `CreateManifest(handler)`, and `CreateManifestList()` to `DscManifestTransport.Cli` so emitted manifests are accepted by stable DSC 3.3.0 without rejecting the DSC 3.4+ `jsonrpc` / `set.supportsWhatIf` fields (`--transport both` and `--transport jsonrpc` remain available for DSC 3.4+; `--cli-only` remains a supported alias) (#93, #97).
- `Shmuelie.Dsc.Cli`: Pass the canonical documented `--required-version` option in `DscCliClient.ResourceSchemaAsync` instead of the hidden `--version` alias (#94, #98).

## [1.2.0] - 2026-12-21

### Added
- `Shmuelie.Dsc.SchemaGen`: Roslyn incremental source generator for compile-time DSC v3 JSON Schema documents (`#86`).
- `Shmuelie.Dsc.Hosting`: `DscManifestTransport` and `--transport` / `--cli-only` manifest options (`#88`).

### Fixed
- Aligned JSON-RPC wire protocol and manifest generation with DSC 3.4 (`#88`) and ensured absent-state resource outputs conform to emitted JSON Schemas (`#89`).

## [1.1.0] - 2026-12-21

### Added
- `Shmuelie.Dsc.Hosting` and the three dual-transport DSC v3 `.NET` tools and provider model packages (`FileSystem`, `DevTools`, and `Windows`).

## [1.0.0] - 2026-12-21

### Added
- `Shmuelie.Dsc.Json`: DSC v3 configuration document and operation-result schema models with source-generated `System.Text.Json` serialization and structural equality.
- `Shmuelie.Dsc.ExportMatcher`: In-memory export similarity matcher and ranking engine.
- `Shmuelie.Dsc.Resources`: Strongly-typed models for the 14 concrete-schema DSC 3.0 built-in resources.
- Per-provider resource packages: `Shmuelie.Dsc.Resources.WinGet`, `Shmuelie.Dsc.Resources.PSResourceGet`, `Shmuelie.Dsc.Resources.VisualStudio`, `Shmuelie.Dsc.Resources.Appx`, and `Shmuelie.Dsc.Resources.Git`.
- `Shmuelie.Dsc.ResourceGen`: `.NET` tool (`dsc-resourcegen`) generating NativeAOT-compatible C# resource models from DSC v3 JSON Schemas.
- CI validation, NuGet packaging verification harness, and OIDC Trusted Publishing release workflow.

[Unreleased]: https://github.com/shmuelie/Shmuelie.Dsc/compare/v1.5.0...HEAD
[1.5.0]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.5.0
[1.4.1]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.4.1
[1.4.0]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.4.0
[1.3.0]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.3.0
[1.2.2]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.2.2
[1.2.1]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.2.1
[1.2.0]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.2.0
[1.1.0]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.1.0
[1.0.0]: https://github.com/shmuelie/Shmuelie.Dsc/releases/tag/v1.0.0
