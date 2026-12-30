# Shmuelie.Dsc

Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 libraries and .NET 11 tooling for Microsoft Desired State Configuration (DSC) v3. All packages disable reflection-based JSON serialization (`JsonSerializerIsReflectionEnabledByDefault=false`) and implement structural equality across models.

**Documentation:** [https://shmuelie.github.io/Shmuelie.Dsc/](https://shmuelie.github.io/Shmuelie.Dsc/)

## Packages

### Core

| Package | Description |
| --- | --- |
| [`Shmuelie.Dsc.Json`](src/Shmuelie.Dsc.Json/README.md) | Strongly-typed C# models and source-generated `System.Text.Json` serializer context (`DscJsonSerializerContext`) mirroring the DSC v3 configuration document and operation-result schemas, plus extensible `DscMetadata` and `DscConfigurationResourceBase` types. |
| [`Shmuelie.Dsc.Cli`](src/Shmuelie.Dsc.Cli/README.md) | Strongly-typed, NativeAOT-compatible async wrapper for invoking the `dsc` v3 CLI (`config` and `resource` commands) with injectable process execution, stdin piping, and trace capture. |
| [`Shmuelie.Dsc.Yaml`](src/Shmuelie.Dsc.Yaml/README.md) | Zero-dependency, NativeAOT-compatible YAML 1.2 Core Schema serializer and deserializer for `.dsc.yaml` documents and DSC v3 models via `JsonTypeInfo<T>`. |
| [`Shmuelie.Dsc.JsonRpc.Server`](src/Shmuelie.Dsc.JsonRpc.Server/README.md) | NativeAOT-compatible DSC v3 JSON-RPC 2.0 server library for hosting strongly-typed .NET DSC resources over stdio or streams. |
| [`Shmuelie.Dsc.JsonRpc.Client`](src/Shmuelie.Dsc.JsonRpc.Client/README.md) | NativeAOT-compatible DSC v3 JSON-RPC 2.0 client library for talking to DSC resource hosts and tools with correlated requests and streaming notifications. |
| [`Shmuelie.Dsc.Hosting`](src/Shmuelie.Dsc.Hosting/README.md) | NativeAOT-compatible dual-transport (CLI and JSON-RPC 2.0) hosting library, manifest generator, and process/file utilities for building .NET DSC v3 resources and tools. |
| [`Shmuelie.Dsc.ExportMatcher`](src/Shmuelie.Dsc.ExportMatcher/README.md) | In-memory matcher (`DscExportMatcher.SelectBestMatch`) that ranks candidate exported DSC configurations against a target resolved configuration using resource alignment and property similarity. |
| [`Shmuelie.Dsc.Resources`](src/Shmuelie.Dsc.Resources/README.md) | Strongly-typed models and `DscBuiltinResourcesJsonSerializerContext` for the 14 concrete-schema DSC 3.0 built-in resources. |
| [`Shmuelie.Dsc.ResourceGen`](src/Shmuelie.Dsc.ResourceGen/README.md) | Schema-to-C# generator CLI and `.NET` tool (`dsc-resourcegen`) emitting NativeAOT-compatible resource models and optional `JsonSerializerContext` classes from DSC v3 JSON Schemas or local `dsc` discovery. |
| [`Shmuelie.Dsc.ResourceGen.Build`](src/Shmuelie.Dsc.ResourceGen.Build/README.md) | Build-only MSBuild task and targets package (`DevelopmentDependency=true`) running `ResourceGen` before `CoreCompile` with incremental builds so `System.Text.Json` source generation can consume emitted types. |
| [`Shmuelie.Dsc.SchemaGen`](src/Shmuelie.Dsc.SchemaGen/README.md) | Roslyn incremental source generator (`DevelopmentDependency=true`) emitting compile-time DSC v3 JSON Schema (`draft/2020-12`) documents from `[DscResourceSchema]` and `[DscSchemaFor]` models with zero runtime reflection. |

### Resource Provider Packages

| Package | DSC Resource Type(s) |
| --- | --- |
| [`Shmuelie.Dsc.Resources.WinGet`](src/Shmuelie.Dsc.Resources.WinGet/README.md) | `Microsoft.WinGet/Package` and `DscWinGetMetadata` |
| [`Shmuelie.Dsc.Resources.PSResourceGet`](src/Shmuelie.Dsc.Resources.PSResourceGet/README.md) | `Microsoft.PowerShell.PSResourceGet/PSResourceList` |
| [`Shmuelie.Dsc.Resources.VisualStudio`](src/Shmuelie.Dsc.Resources.VisualStudio/README.md) | `Microsoft.VisualStudio.DSC/VSComponents` |
| [`Shmuelie.Dsc.Resources.Appx`](src/Shmuelie.Dsc.Resources.Appx/README.md) | `Microsoft.Appx/Package` |
| [`Shmuelie.Dsc.Resources.Git`](src/Shmuelie.Dsc.Resources.Git/README.md) | `Microsoft.Git/Clone` |
| [`Shmuelie.Dsc.Resources.FileSystem`](src/Shmuelie.Dsc.Resources.FileSystem/README.md) | `Microsoft.Filesystem.File/Content` |
| [`Shmuelie.Dsc.Resources.WindowsUpdate`](src/Shmuelie.Dsc.Resources.WindowsUpdate/README.md) | `Microsoft.Windows/UpdateList` |
| [`Shmuelie.Dsc.Resources.WindowsDeveloper`](src/Shmuelie.Dsc.Resources.WindowsDeveloper/README.md) | `Microsoft.Windows.Developer/{DeveloperMode,EnableDarkMode,ShowSecondsInClock,WindowsExplorer}` |
| [`Shmuelie.Dsc.Resources.Shmuelie.FileSystem`](src/Shmuelie.Dsc.Resources.Shmuelie.FileSystem/README.md) | `Shmuelie.Dsc.FileSystem/{Directory,FileCopy,SymbolicLink}` |
| [`Shmuelie.Dsc.Resources.Shmuelie.DevTools`](src/Shmuelie.Dsc.Resources.Shmuelie.DevTools/README.md) | `Shmuelie.Dsc.DevTools/{CopilotPlugin,CopilotMarketplace,CopilotConfig,UvTool,NuGetSource,PythonRuntime,PipPackage,ClaudeMcpServers,VsCodeUserProfile,EdgeLocalStateFlags,NpmUserConfig,NpmPackage,GitHubCliConfig,GitHubCliExtension,GitHubCliAlias,GitHubCliGitCredential,GitHubReleaseAsset}` |
| [`Shmuelie.Dsc.Resources.Shmuelie.Windows`](src/Shmuelie.Dsc.Resources.Shmuelie.Windows/README.md) | `Shmuelie.Dsc.Windows/{RegistryJsonString,ScheduledTask,LocalGroupMember,VsSettings,EnvironmentPath,DevDriveFilters,VsExtension}` |
| [`Shmuelie.Dsc.Resources.Shmuelie.Store`](src/Shmuelie.Dsc.Resources.Shmuelie.Store/README.md) | `Shmuelie.Dsc.Store/{App,AppUpdates}` |
| [`Shmuelie.Dsc.Resources.Shmuelie.Git`](src/Shmuelie.Dsc.Resources.Shmuelie.Git/README.md) | `Shmuelie.Dsc.Git/{GitRepository}` |
| [`Shmuelie.Dsc.Resources.Shmuelie.PowerShell`](src/Shmuelie.Dsc.Resources.Shmuelie.PowerShell/README.md) | `Shmuelie.Dsc.PowerShell/{PSResourceRepository,SavePSResource}` |
| [`Shmuelie.Dsc.Resources.Shmuelie.WinGet`](src/Shmuelie.Dsc.Resources.Shmuelie.WinGet/README.md) | `Shmuelie.Dsc.WinGet/{WinGetPin}` |

### DSC v3 Resource `.NET` Tools (Dual CLI & JSON-RPC)

| Package | Command | DSC Resource Type(s) |
| --- | --- | --- |
| [`Shmuelie.Dsc.Tools.FileSystem`](src/Shmuelie.Dsc.Tools.FileSystem/README.md) | `shmuelie-dsc-fs` | `Shmuelie.Dsc.FileSystem/{Directory,FileCopy,SymbolicLink}` |
| [`Shmuelie.Dsc.Tools.DevTools`](src/Shmuelie.Dsc.Tools.DevTools/README.md) | `shmuelie-dsc-devtools` | `Shmuelie.Dsc.DevTools/{CopilotPlugin,CopilotMarketplace,CopilotConfig,UvTool,NuGetSource,PythonRuntime,PipPackage,ClaudeMcpServers,VsCodeUserProfile,EdgeLocalStateFlags,NpmUserConfig,NpmPackage,GitHubCliConfig,GitHubCliExtension,GitHubCliAlias,GitHubCliGitCredential,GitHubReleaseAsset}` |
| [`Shmuelie.Dsc.Tools.Windows`](src/Shmuelie.Dsc.Tools.Windows/README.md) | `shmuelie-dsc-windows` | `Shmuelie.Dsc.Windows/{RegistryJsonString,ScheduledTask,LocalGroupMember,VsSettings,EnvironmentPath,DevDriveFilters,VsExtension}` |
| [`Shmuelie.Dsc.Tools.Store`](src/Shmuelie.Dsc.Tools.Store/README.md) | `shmuelie-dsc-store` | `Shmuelie.Dsc.Store/{App,AppUpdates}` |
| [`Shmuelie.Dsc.Tools.Git`](src/Shmuelie.Dsc.Tools.Git/README.md) | `shmuelie-dsc-git` | `Shmuelie.Dsc.Git/{GitRepository}` |
| [`Shmuelie.Dsc.Tools.PowerShell`](src/Shmuelie.Dsc.Tools.PowerShell/README.md) | `shmuelie-dsc-powershell` | `Shmuelie.Dsc.PowerShell/{PSResourceRepository,SavePSResource}` |
| [`Shmuelie.Dsc.Tools.WinGet`](src/Shmuelie.Dsc.Tools.WinGet/README.md) | `shmuelie-dsc-winget` | `Shmuelie.Dsc.WinGet/{WinGetPin}` |

Standalone NativeAOT archives (`.zip` for `win-x64`/`win-arm64`, `.tar.gz` for `linux-x64`/`linux-arm64`/`osx-arm64` on cross-platform tools) with pre-exported `*.dsc.resource.json` manifests and `SHA256SUMS.txt` are also attached to each [GitHub Release](https://github.com/shmuelie/Shmuelie.Dsc/releases) for clean-machine bootstrap without a pre-installed `.NET` runtime.

Provider schema snapshots and provenance documentation live under [`schemas/providers/`](schemas/providers/README.md).

## Build and Test

```powershell
dotnet build Shmuelie.Dsc.slnx -c Release
dotnet test --solution Shmuelie.Dsc.slnx -c Release --no-build
dotnet pack Shmuelie.Dsc.slnx -c Release --no-build
.\eng\package\Test-Packages.ps1

# Build documentation site locally
dotnet tool restore
dotnet docfx docs/docfx.json --serve
```

## License

MIT — see [LICENSE](LICENSE).
