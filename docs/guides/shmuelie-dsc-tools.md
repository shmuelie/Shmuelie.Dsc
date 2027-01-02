---
title: Shmuelie DSC Resource Tools
description: Install and configure shmuelie-dsc-fs, shmuelie-dsc-devtools, shmuelie-dsc-windows, and shmuelie-dsc-store DSC v3 CLI and JSON-RPC 2.0 resource tools.
---

# Shmuelie DSC v3 Resource Tools & Provider Packages

`Shmuelie.Dsc` ships four domain-grouped `.NET` global tools — each supporting both **CLI** (`get`/`test`/`set`/`schema`/`--what-if`) and **JSON-RPC 2.0** (`rpc`) — paired with strongly-typed, NativeAOT-compatible provider model libraries for authoring DSC configuration documents in C#.

## Installation & Manifest Discovery

Install any tool globally with `dotnet tool install`, then export its DSC v3 manifests onto `DSC_RESOURCE_PATH` (or a directory scanned by `dsc`):

```bash
dotnet tool install --global Shmuelie.Dsc.Tools.FileSystem
dotnet tool install --global Shmuelie.Dsc.Tools.DevTools
dotnet tool install --global Shmuelie.Dsc.Tools.Windows
dotnet tool install --global Shmuelie.Dsc.Tools.Store

shmuelie-dsc-fs manifest export --dir ./manifests
shmuelie-dsc-devtools manifest export --dir ./manifests
shmuelie-dsc-windows manifest export --dir ./manifests
shmuelie-dsc-store manifest export --dir ./manifests
```

Pass `--bundle` to emit a single `*.dsc.manifests.json` multi-resource manifest file per tool, `--transport <cli|both|jsonrpc>` (default `cli`, compatible with DSC 3.3+; pass `--transport both` or `--transport jsonrpc` to opt into DSC 3.4+ JSON-RPC transport declarations; `--cli-only` remains a supported alias for `cli`), `--schema <embedded|command>` (default `embedded`, embedding each resource's static JSON Schema under `schema.embedded` to avoid per-run `<cmd> schema` subprocesses; pass `--schema command` to emit `schema.command` instead), or run `<tool> manifest print` to inspect the generated manifests on stdout.

## Standalone NativeAOT Executables (No .NET Required)

Every GitHub Release also publishes self-contained **NativeAOT** archives alongside the `.nupkg` packages so clean machines can run `dsc` bootstrap configurations before any `.NET` runtime or SDK is installed:

| Tool | Archives |
| --- | --- |
| `shmuelie-dsc-fs` | `win-x64.zip`, `win-arm64.zip`, `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `osx-arm64.tar.gz` |
| `shmuelie-dsc-devtools` | `win-x64.zip`, `win-arm64.zip`, `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `osx-arm64.tar.gz` |
| `shmuelie-dsc-windows` | `win-x64.zip`, `win-arm64.zip` |
| `shmuelie-dsc-store` | `win-x64.zip`, `win-arm64.zip` |
| `shmuelie-dsc-git` | `win-x64.zip`, `win-arm64.zip`, `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `osx-arm64.tar.gz` |
| `shmuelie-dsc-powershell` | `win-x64.zip`, `win-arm64.zip`, `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `osx-arm64.tar.gz` |
| `shmuelie-dsc-winget` | `win-x64.zip`, `win-arm64.zip` |
| `shmuelie-dsc-dotnet` | `win-x64.zip`, `win-arm64.zip`, `linux-x64.tar.gz`, `linux-arm64.tar.gz`, `osx-arm64.tar.gz` |

Each archive contains the native executable plus pre-exported individual DSC 3.3-compatible `*.dsc.resource.json` manifests (as well as `README.md` and `LICENSE`). Verify downloads against the release `SHA256SUMS.txt` file, extract into a directory on `PATH` (or configured in `dsc.settings.json` `resourcePath`), and `dsc` discovers the resources immediately:

```powershell
# Verify checksum and extract on Windows (PowerShell)
$expected = (Select-String -Path .\SHA256SUMS.txt -Pattern 'shmuelie-dsc-fs-win-x64\.zip$').Line.Split()[0]
$actual = (Get-FileHash .\shmuelie-dsc-fs-win-x64.zip -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actual -cne $expected) { throw 'Checksum mismatch!' }
Expand-Archive .\shmuelie-dsc-fs-win-x64.zip -DestinationPath C:\Tools\DscResources -Force
```

## FileSystem (`Shmuelie.Dsc.FileSystem/*`)

- **Tool:** `Shmuelie.Dsc.Tools.FileSystem` (`shmuelie-dsc-fs`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.FileSystem`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.FileSystem/Directory` | `directory` | Ensure a directory exists or is absent (`path`, `ensure`). |
| `Shmuelie.Dsc.FileSystem/FileCopy` | `file-copy` | Synchronize a destination file from a source using SHA-256 drift detection and optional backup (`destination`, `source`, `backupExisting`). |
| `Shmuelie.Dsc.FileSystem/SymbolicLink` | `symbolic-link` | Ensure a file or directory symbolic link points to a desired target with parent-anchored immediate target verification and optional backup of drifted regular files (`path`, `target`, `backupExisting`). |
| `Shmuelie.Dsc.FileSystem/TextFile` | `text-file` | Manage inline UTF-8 content with optional Known Folder resolution, line-ending normalization, safe link replacement, drift backups, and deletion (`path`, `content`, `knownFolder`, `ignoreLineEndings`, `lineEnding`, `backupExisting`, `replaceSymlink`, `_exist`). |

## DevTools (`Shmuelie.Dsc.DevTools/*`)

- **Tool:** `Shmuelie.Dsc.Tools.DevTools` (`shmuelie-dsc-devtools`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.DevTools`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.DevTools/CopilotPlugin` | `copilot-plugin` | Ensure a GitHub Copilot CLI plugin is installed (`source`, optional `name`). |
| `Shmuelie.Dsc.DevTools/CopilotMarketplace` | `copilot-marketplace` | Ensure a GitHub Copilot CLI plugin marketplace is registered (`name`, `repository`). |
| `Shmuelie.Dsc.DevTools/UvTool` | `uv-tool` | Ensure a Python CLI tool is installed via `uv tool` (`name`). |
| `Shmuelie.Dsc.DevTools/UvToolList` | `uv-tool-list` | Reconcile multiple Python CLI tools via `uv tool` using a single `uv tool list` probe (`tools`, optional per-tool `version`/`python`, read-only `inSync` & `missingTools`). |
| `Shmuelie.Dsc.DevTools/NuGetSource` | `nuget-source` | Ensure a NuGet package source is registered and enabled/disabled via `dotnet nuget` (`name`, `source`, `urlPattern`, `enabled`). |
| `Shmuelie.Dsc.DevTools/PythonRuntime` | `python-runtime` | Ensure a managed CPython `major.minor` runtime is installed via `pymanager` (`version`). |
| `Shmuelie.Dsc.DevTools/ClaudeMcpServers` | `claude-mcp-servers` | Synchronize MCP servers into Claude Code user scope with canonical JSON normalization (`sourceFile`, `claudeConfigPath`). |
| `Shmuelie.Dsc.DevTools/VsCodeUserProfile` | `vscode-user-profile` | Manage a named VS Code user data profile in `storage.json` and symlink its config files (`name`, `sourceDir`, `userDataDir`, `location`). |
| `Shmuelie.Dsc.DevTools/EdgeLocalStateFlags` | `edge-local-state-flags` | Manage `browser.enabled_labs_experiments` flags in Microsoft Edge `Local State` (`localStatePath`, `flagsFile`). |
| `Shmuelie.Dsc.DevTools/NpmUserConfig` | `npm-user-config` | Manage default `registry` and required `authLines` in `.npmrc` (`path`, `registry`, `authLines`). |
| `Shmuelie.Dsc.DevTools/GitHubCliConfig` | `github-cli-config` | Manage a GitHub CLI (`gh config`) setting globally or per `--host` (`key`, `value`, `host`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.DevTools/GitHubCliExtension` | `github-cli-extension` | Install, pin, remove, and export GitHub CLI (`gh extension`) extensions (`repository`, `name`, `pin`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.DevTools/GitHubCliAlias` | `github-cli-alias` | Manage GitHub CLI (`gh alias`) command and shell aliases (`name`, `expansion`, `shell`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.DevTools/GitHubCliGitCredential` | `github-cli-git-credential` | Configure Git to use `gh auth git-credential` per host via `gh auth setup-git` (`hostname`, `force`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.DevTools/NpmPackage` | `npm-package` | Manage globally installed `npm` packages (`name`, `version`, `registry`, `_exist`, `installedVersion`; supports `delete` & `export`). |
| `Shmuelie.Dsc.DevTools/NpmPackageList` | `npm-package-list` | Reconcile multiple globally installed `npm` packages in a single `npm list -g` / `npm install -g` batch pass (`packages`, `registry`, read-only `inSync` & `missingPackages`). |
| `Shmuelie.Dsc.DevTools/PipPackage` | `pip-package` | Manage Python packages via `<python> -m pip` with PEP 503 name normalization (`name`, `version`, `indexUrl`, `pythonExecutable`, `_exist`, `installedVersion`; supports `delete` & `export`). |
| `Shmuelie.Dsc.DevTools/PipPackageList` | `pip-package-list` | Reconcile multiple Python packages in a single `pip list` / `pip install` batch pass with PEP 503 normalization (`packages`, `indexUrl`, `pythonExecutable`, read-only `inSync` & `missingPackages`). |
| `Shmuelie.Dsc.DevTools/CopilotConfig` | `copilot-config` | Manage GitHub Copilot CLI (`copilot config`) settings with boolean alias normalization (`key`, `value`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.DevTools/GitHubReleaseAsset` | `github-release-asset` | Download and optionally extract `.zip`/`.tar.gz` GitHub Release assets with SHA-256 checksum verification (`repository`, `assetPattern`, `destination`, `tag`, `minimumVersion`, `checksumAsset`, `sha256`, `extract`, `versionCommand`, `installedVersion`). |

## Windows (`Shmuelie.Dsc.Windows/*`)

- **Tool:** `Shmuelie.Dsc.Tools.Windows` (`shmuelie-dsc-windows`, Windows runtime; builds/packs cross-platform and returns exit code `3` / `Unsupported` on non-Windows)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.Windows` (cross-platform `net10.0` / `net11.0`)

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.Windows/RegistryJsonString` | `registry-json-string` | Minify a JSON file (preserving single-element arrays and deep nesting) and store it as a Windows `REG_SZ` value (`keyPath`, `valueName`, `jsonFile`). |
| `Shmuelie.Dsc.Windows/ScheduledTask` | `scheduled-task` | Register and verify a Windows scheduled task from exported XML (`xmlPath`) or explicit properties (`execute`, `arguments`, `groupId`/`userId`, `runLevel`, triggers/settings). |
| `Shmuelie.Dsc.Windows/LocalGroupMember` | `local-group-member` | Additively ensure principals belong to a local Windows group via native `netapi32.dll` (`groupName`, `members`). |
| `Shmuelie.Dsc.Windows/VsSettings` | `vs-settings` | Idempotently import a `.vssettings` file into a Visual Studio instance discovered via `vswhere.exe` with running-`devenv.exe` protection, bounded timeout, and SHA-256 stamp tracking (`productId`, `channelId`, `settingsFile`). |
| `Shmuelie.Dsc.Windows/EnvironmentPath` | `environment-path` | Manage individual entries in the Windows Machine or User `PATH` while preserving `REG_EXPAND_SZ` tokens and broadcasting `WM_SETTINGCHANGE` (`entry`, `scope`, `position`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.Windows/DevDriveFilters` | `dev-drive-filters` | Manage Windows Dev Drive allowed filesystem minifilters via `fsutil devdrv` (`driveLetter`, `filters`, `mode`, `allowedFilters`). |
| `Shmuelie.Dsc.Windows/DevDrive` | `dev-drive` | Provision a ReFS Dev Drive without reformatting formatted volumes (`driveLetter`, `minimumSizeGb`, `sourceDriveLetter`, `sourceMinFreeSpaceGb`, `autoShrinkSingleDisk`, optional `label`; read-only `exists`, `isDevDrive`, `fileSystem`, `sizeGb`). Supports non-destructive label updates and `--what-if`; automatic creation/shrink requires a single disk. |
| `Shmuelie.Dsc.Windows/VsExtension` | `vs-extension` | Install and uninstall Visual Studio Marketplace or local `.vsix` extensions via `vswhere.exe` and `VSIXInstaller.exe` (`extensionId`, `marketplaceName`, `vsixPath`, `productId`, `channelId`, `_exist`, `installedVersion`; supports `delete`). |
| `Shmuelie.Dsc.Windows/VsComponents` | `vs-components` | Converge Visual Studio workloads and components from a `.vsconfig` file or explicit component list via `vswhere.exe`, instance `state.json`, and `vs_installer.exe modify` (`productId`, `channelId`, `installationPath`, `vsConfigFile`, `components`, `includeRecommended`, `includeOptional`, `timeoutSeconds`, `configured`, `missingComponents`, `_restartRequired`). |

## Store (`Shmuelie.Dsc.Store/*`)

- **Tool:** `Shmuelie.Dsc.Tools.Store` (`shmuelie-dsc-store`, Windows runtime using Microsoft Store CLI `store.exe`; builds/packs cross-platform and returns exit code `3` / `Unsupported` on non-Windows)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.Store` (cross-platform `net10.0` / `net11.0`)

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.Store/App` | `app` | Ensure a Microsoft Store app is installed (and optionally up to date) via `store install` / `store installed` / `store update` (`product`, `packageId`, `ensureLatest`; supports `export`). |
| `Shmuelie.Dsc.Store/AppUpdates` | `app-updates` | Check and apply pending updates across installed Microsoft Store apps via `store updates [--filter] [--apply]` (`filter`, `apply`). |

## Git (`Shmuelie.Dsc.Git/*`)

- **Tool:** `Shmuelie.Dsc.Tools.Git` (`shmuelie-dsc-git`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.Git`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.Git/GitRepository` | `git-repository` | Declaratively clone and verify a local Git repository checkout with optional symlink support, strict branch check, clean fast-forward sync, and unauthenticated bootstrap skip (`path`, `url`, `branch`, `strictBranch`, `syncToRemote`, `symlinks`, `depth`, `skipIfUnauthenticated`, `gitHubAuthUser`). |

## PowerShell (`Shmuelie.Dsc.PowerShell/*`)

- **Tool:** `Shmuelie.Dsc.Tools.PowerShell` (`shmuelie-dsc-powershell`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.PowerShell`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.PowerShell/PSResourceRepository` | `ps-resource-repository` | Manage `Microsoft.PowerShell.PSResourceGet` repository registrations in `PSResourceRepository.xml` (`name`, `uri`, `trusted`, `priority`, `apiVersion`, `credentialProvider`, `preserveExistingOptions`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.PowerShell/PSResourceRepositoryList` | `ps-resource-repository-list` | Reconcile multiple `Microsoft.PowerShell.PSResourceGet` repository registrations in a single batched read/write pass (`repositories`, read-only `inSync` & `driftedRepositories`). |
| `Shmuelie.Dsc.PowerShell/SavePSResource` | `save-ps-resource` | Save one or more PowerShell modules into a target directory via `Save-PSResource` with zero-PowerShell flat/versioned `.psd1` manifest & local-file validation, exact `version` pinning, `includeXml` (default `true`), read-only `missingModules`, optional `gh auth token` credentials, and offline/unauthenticated skip guards (`path`, `names`, `repository`, `version`, `minimumVersion`, `includeXml`, `prerelease`, `gitHubAuthUser`, `skipIfUnauthenticated`, `skipIfUnreachable`). |

## WinGet (`Shmuelie.Dsc.WinGet/*`)

- **Tool:** `Shmuelie.Dsc.Tools.WinGet` (`shmuelie-dsc-winget`, Windows runtime using `winget.exe`; builds/packs cross-platform and returns exit code `3` / `Unsupported` on non-Windows)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.WinGet` (cross-platform `net10.0` / `net11.0`)

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.WinGet/WinGetPin` | `winget-pin` | Manage `winget pin` (`Pinning`, `Blocking`, `Gating`) rules (`id`, `source`, `pinType`, `version`, `installed`, `_exist`; supports `delete` & `export`). |

## DotNet (`Shmuelie.Dsc.DotNet/*`)

- **Tool:** `Shmuelie.Dsc.Tools.DotNet` (`shmuelie-dsc-dotnet`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.DotNet`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.DotNet/DotNetTool` | `dotnet-tool` | Manage single or batched .NET global/tool-path CLI tools via `dotnet tool` with a single `dotnet tool list` probe (`packageId` or `tools`, `version`, `prerelease`, `addSource`, `configFile`, `toolPath`, `interactive`, `maxConcurrency`, `_exist`; supports `delete` & `export`). |

## Chocolatey (`Shmuelie.Dsc.Chocolatey/*`)

- **Tool:** `Shmuelie.Dsc.Tools.Chocolatey` (`shmuelie-dsc-chocolatey`, Windows runtime; builds/packs cross-platform and returns exit code `3` / `Unsupported` on non-Windows)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.Chocolatey` (cross-platform `net10.0` / `net11.0`)

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.Chocolatey/ChocoInstaller` | `choco-installer` | Ensure Chocolatey CLI (`choco.exe`) is installed with zero-PowerShell `get`/`test` detection, `Machine`-scope `ChocolateyInstall` persistence for custom `installDirectory`, optional `version`, `installScriptUrl`, and `packageSource`. |
| `Shmuelie.Dsc.Chocolatey/ChocoShim` | `choco-shim` | Create, inspect, update, or remove `<ChocolateyInstall>\bin\<name>.exe` via `shimgen.exe` (`name` without `.exe`, full `targetPath` for presence, optional `gui`, `command`, `installDirectory`, `_exist`; read-only `shimPath` and `resolvedTargetPath`; supports `delete` and `set --what-if`). Unavailable shim metadata falls back to existence-only compliance. |

## GitHub (`Shmuelie.Dsc.GitHub/*`)

- **Tool:** `Shmuelie.Dsc.Tools.GitHub` (`shmuelie-dsc-github`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.GitHub`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.GitHub/GitHubCliConfig` | `github-cli-config` | Manage GitHub CLI (`gh config`) settings (`key`, `value`, `host`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.GitHub/GitHubCliExtension` | `github-cli-extension` | Manage GitHub CLI extensions (`repository`, `name`, `pin`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.GitHub/GitHubCliAlias` | `github-cli-alias` | Manage GitHub CLI aliases (`name`, `expansion`, `shell`, `_exist`; supports `delete` & `export`). |
| `Shmuelie.Dsc.GitHub/GitHubCliGitCredential` | `github-cli-git-credential` | Ensure `gh auth setup-git` credential helper integration (`hostname`, `force`, `_exist`). |
| `Shmuelie.Dsc.GitHub/GitHubReleaseAsset` | `github-release-asset` | Download and optionally extract GitHub Release assets with SHA-256/version tracking (`repository`, `assetPattern`, `destination`, `tag`, `extract`, `installedVersion`). |

## Copilot (`Shmuelie.Dsc.Copilot/*`)

- **Tool:** `Shmuelie.Dsc.Tools.Copilot` (`shmuelie-dsc-copilot`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.Copilot`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.Copilot/CopilotPlugin` | `copilot-plugin` | Manage GitHub Copilot CLI plugins (`source`, `name`, `installed`). |
| `Shmuelie.Dsc.Copilot/CopilotMarketplace` | `copilot-marketplace` | Manage GitHub Copilot CLI plugin marketplaces (`name`, `repository`, `installed`). |
| `Shmuelie.Dsc.Copilot/CopilotConfig` | `copilot-config` | Manage GitHub Copilot CLI configuration settings (`key`, `value`, `_exist`; supports `delete` & `export`). |

## Python (`Shmuelie.Dsc.Python/*`)

- **Tool:** `Shmuelie.Dsc.Tools.Python` (`shmuelie-dsc-python`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.Python`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.Python/PythonRuntime` | `python-runtime` | Ensure a Python runtime version is installed via `pymanager` (`version`, `executable`). |
| `Shmuelie.Dsc.Python/UvTool` | `uv-tool` | Manage a single CLI tool installed via `uv tool` (`name`, `installed`). |
| `Shmuelie.Dsc.Python/UvToolList` | `uv-tool-list` | Reconcile multiple `uv tool` entries in a single `uv tool list` probe (`tools`, read-only `inSync` & `missingTools`). |
| `Shmuelie.Dsc.Python/PipPackage` | `pip-package` | Manage a single Python package via `pip` (`name`, `version`, `indexUrl`, `pythonExecutable`, `_exist`, `installedVersion`; supports `delete` & `export`). |
| `Shmuelie.Dsc.Python/PipPackageList` | `pip-package-list` | Reconcile multiple `pip` packages in a single `pip list --format=json` probe and `pip install` call (`packages`, `indexUrl`, `pythonExecutable`, read-only `inSync` & `missingPackages`). |

## Npm (`Shmuelie.Dsc.Npm/*`)

- **Tool:** `Shmuelie.Dsc.Tools.Npm` (`shmuelie-dsc-npm`, cross-platform)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.Npm`

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.Npm/NpmUserConfig` | `npm-user-config` | Manage `.npmrc` registry and scoped auth lines while preserving unrelated directives (`path`, `registry`, `authLines`, `inSync`). |
| `Shmuelie.Dsc.Npm/NpmPackage` | `npm-package` | Manage a single global npm package (`name`, `version`, `registry`, `_exist`, `installedVersion`; supports `delete` & `export`). |
| `Shmuelie.Dsc.Npm/NpmPackageList` | `npm-package-list` | Reconcile multiple global npm packages in a single `npm list -g --depth=0 --json` probe and `npm install -g` call (`packages`, `registry`, read-only `inSync` & `missingPackages`). |

## Visual Studio (`Shmuelie.Dsc.VisualStudio/*`)

- **Tool:** `Shmuelie.Dsc.Tools.VisualStudio` (`shmuelie-dsc-vs`, Windows runtime; builds/packs cross-platform and returns exit code `3` / `Unsupported` on non-Windows)
- **Provider Models:** `Shmuelie.Dsc.Resources.Shmuelie.VisualStudio` (cross-platform `net10.0` / `net11.0`)

| Resource Type | Subcommand | Description |
| --- | --- | --- |
| `Shmuelie.Dsc.VisualStudio/VsSettings` | `vs-settings` | Idempotently import a `.vssettings` file into a Visual Studio instance discovered via `vswhere.exe` with running-`devenv.exe` protection, bounded timeout, and SHA-256 stamp tracking (`productId`, `channelId`, `settingsFile`). |
| `Shmuelie.Dsc.VisualStudio/VsExtension` | `vs-extension` | Install and uninstall a required `extensionId` through Marketplace or local/remote `vsixPath`. Optional `allInstances` defaults to `false`; `installedInstances` reports installed targets. Supports exact or major-version `channelId`, `productId`, `_exist`, `delete`, and `set --what-if`. |
| `Shmuelie.Dsc.VisualStudio/VsExtensionList` | `vs-extension-list` | Converge a `.vsext` manifest (`vsextPath`) and/or inline `extensions` (`vsixId`, optional `marketplaceName`/`vsixPath`) across matching instances; `allInstances` defaults to `true`. Reports `targetInstanceIds`, `missingExtensions`, and installed pair `installedCount`. Deduplicates IDs case-insensitively, downloads once per required extension, and changes only missing/present pairs. Supports `_exist`, `delete`, and `set --what-if`. |
| `Shmuelie.Dsc.VisualStudio/VsComponents` | `vs-components` | Converge Visual Studio workloads and components from a `.vsconfig` file or explicit component list via `vswhere.exe`, instance `state.json`, and `vs_installer.exe modify` (`productId`, `channelId`, `installationPath`, `vsConfigFile`, `components`, `includeRecommended`, `includeOptional`, `timeoutSeconds`, `configured`, `missingComponents`, `_restartRequired`). |
| `Shmuelie.Dsc.VisualStudio/VsInstance` | `vs-instance` | Install or uninstall a Visual Studio instance via `vswhere.exe` and Installer `setup.exe`, with exact `productId`/`channelId` selection, optional `installPath`, custom `channelUri`/`installChannelUri`, initial `vsConfigFile`, `includeRecommended` (default `true`), and `timeoutSeconds` (default `3600`). Reports `instanceId`, `installationPath`, `installationVersion`, and `_restartRequired`; supports `_exist`, `delete`, and `--what-if`. |
