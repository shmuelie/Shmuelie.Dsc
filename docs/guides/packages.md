---
title: Packages Overview
description: Overview of all Shmuelie.Dsc core libraries, resource provider packages, CLI tools, Roslyn source generators, and MSBuild tasks.
---

# Packages Overview

`Shmuelie.Dsc` is split into focused NuGet packages so NativeAOT applications only take what they need.

## Core Libraries

| Package | Purpose |
| --- | --- |
| `Shmuelie.Dsc.Json` | Configuration documents, operation results (`get`/`test`/`set`), resource manifests (`DscResourceManifest`), fluent builders (`DscConfigurationDocumentBuilder`), extensible metadata, and `DscJsonSerializerContext`. |
| `Shmuelie.Dsc.Cli` | Strongly-typed async wrapper (`DscCliClient`) for `dsc config` and `dsc resource` commands with `IDscProcessRunner`, stdin piping, and trace capture. |
| `Shmuelie.Dsc.Yaml` | Zero-dependency YAML 1.2 Core Schema serializer and deserializer (`DscYamlSerializer`) bridging YAML with `JsonTypeInfo<T>`. |
| `Shmuelie.Dsc.JsonRpc.Server` | NativeAOT DSC v3 JSON-RPC 2.0 server (`DscJsonRpcServer`, `IDscResourceRpcHandler`) supporting `initialize`, `dsc_invoke`, `shutdown`, `exit`, and trace/progress notifications. |
| `Shmuelie.Dsc.JsonRpc.Client` | NativeAOT DSC v3 JSON-RPC 2.0 client (`DscJsonRpcClient`) with correlated requests and notification callbacks. |
| `Shmuelie.Dsc.Hosting` | Dual-transport (CLI and JSON-RPC 2.0) hosting framework (`DscResourceHandlerBase<T>`, `DscResourceHost`), manifest exporter, and process/file utilities. |
| `Shmuelie.Dsc.Settings` | Cross-process locked atomic JSON settings storage, non-destructive source-generated projections, and partial get/test/set/whatIf settings handlers. |
| `Shmuelie.Dsc.ExportMatcher` | Ranks candidate exported DSC configurations against a target configuration (`DscExportMatcher.SelectBestMatch`) with per-resource property diffs. |
| `Shmuelie.Dsc.Resources` | Strongly-typed models and `DscBuiltinResourcesJsonSerializerContext` for the 14 concrete-schema DSC 3.0 built-in resources (Windows Registry, Service, FirewallRuleList, FeatureOnDemandList, OptionalFeatureList, RebootPending, OSInfo, Echo, Apt, Brew, Assertion, RunCommandOnSet, PowerShellScript, WindowsPowerShellScript). |

## Code Generation Tooling

| Package | Kind | Purpose |
| --- | --- | --- |
| `Shmuelie.Dsc.ResourceGen` | `.NET` Tool (`dsc-resourcegen`) | Generates NativeAOT C# resource models and optional `JsonSerializerContext` classes from JSON Schemas, `*.dsc.resource.json` manifests, or local `dsc` discovery. |
| `Shmuelie.Dsc.ResourceGen.Build` | MSBuild Task (`DevelopmentDependency`) | Runs `ResourceGen` incrementally before `CoreCompile` so `System.Text.Json` source generation can consume emitted types directly. |
| `Shmuelie.Dsc.SchemaGen` | Roslyn Source Generator (`DevelopmentDependency`) | Emits compile-time DSC v3 JSON Schema (`draft/2020-12`) documents from `[DscResourceSchema]` and `[DscSchemaFor]` C# models with zero runtime reflection. |

## Resource Provider Packages

| Package | DSC Resource Type(s) |
| --- | --- |
| `Shmuelie.Dsc.Resources.WinGet` | `Microsoft.WinGet/Package` and `DscWinGetMetadata` |
| `Shmuelie.Dsc.Resources.PSResourceGet` | `Microsoft.PowerShell.PSResourceGet/PSResourceList` |
| `Shmuelie.Dsc.Resources.VisualStudio` | `Microsoft.VisualStudio.DSC/VSComponents` |
| `Shmuelie.Dsc.Resources.Appx` | `Microsoft.Appx/Package` |
| `Shmuelie.Dsc.Resources.Git` | `Microsoft.Git/Clone` |
| `Shmuelie.Dsc.Resources.FileSystem` | `Microsoft.Filesystem.File/Content` |
| `Shmuelie.Dsc.Resources.WindowsUpdate` | `Microsoft.Windows/UpdateList` |
| `Shmuelie.Dsc.Resources.WindowsDeveloper` | `Microsoft.Windows.Developer/{DeveloperMode,EnableDarkMode,ShowSecondsInClock,WindowsExplorer}` |
| `Shmuelie.Dsc.Resources.Shmuelie.FileSystem` | `Shmuelie.Dsc.FileSystem/{Directory,FileCopy,SymbolicLink}` |
| `Shmuelie.Dsc.Resources.Shmuelie.DevTools` | `Shmuelie.Dsc.DevTools/{NuGetSource,ClaudeMcpServers,VsCodeUserProfile,EdgeLocalStateFlags}` |
| `Shmuelie.Dsc.Resources.Shmuelie.Windows` | `Shmuelie.Dsc.Windows/{RegistryJsonString,ScheduledTask,LocalGroupMember,EnvironmentPath,DevDriveFilters}` |
| `Shmuelie.Dsc.Resources.Shmuelie.Store` | `Shmuelie.Dsc.Store/{App,AppUpdates}` |
| `Shmuelie.Dsc.Resources.Shmuelie.Git` | `Shmuelie.Dsc.Git/{GitRepository}` |
| `Shmuelie.Dsc.Resources.Shmuelie.PowerShell` | `Shmuelie.Dsc.PowerShell/{PSResourceRepository,SavePSResource}` |
| `Shmuelie.Dsc.Resources.Shmuelie.WinGet` | `Shmuelie.Dsc.WinGet/{WinGetPin}` |
| `Shmuelie.Dsc.Resources.Shmuelie.DotNet` | `Shmuelie.Dsc.DotNet/{DotNetTool}` |
| `Shmuelie.Dsc.Resources.Shmuelie.Chocolatey` | `Shmuelie.Dsc.Chocolatey/{ChocoInstaller}` |
| `Shmuelie.Dsc.Resources.Shmuelie.GitHub` | `Shmuelie.Dsc.GitHub/{GitHubCliConfig,GitHubCliExtension,GitHubCliAlias,GitHubCliGitCredential,GitHubReleaseAsset}` |
| `Shmuelie.Dsc.Resources.Shmuelie.Copilot` | `Shmuelie.Dsc.Copilot/{CopilotPlugin,CopilotMarketplace,CopilotConfig}` |
| `Shmuelie.Dsc.Resources.Shmuelie.Python` | `Shmuelie.Dsc.Python/{PythonRuntime,UvTool,UvToolList,PipPackage,PipPackageList}` |
| `Shmuelie.Dsc.Resources.Shmuelie.Npm` | `Shmuelie.Dsc.Npm/{NpmUserConfig,NpmPackage,NpmPackageList}` |
| `Shmuelie.Dsc.Resources.Shmuelie.VisualStudio` | `Shmuelie.Dsc.VisualStudio/{VsSettings,VsExtension,VsComponents}` |

## DSC v3 Resource `.NET` Tools (Dual CLI & JSON-RPC)

| Package | Command | DSC Resource Type(s) |
| --- | --- | --- |
| `Shmuelie.Dsc.Tools.FileSystem` | `shmuelie-dsc-fs` | `Shmuelie.Dsc.FileSystem/{Directory,FileCopy,SymbolicLink}` |
| `Shmuelie.Dsc.Tools.DevTools` | `shmuelie-dsc-devtools` | `Shmuelie.Dsc.DevTools/{NuGetSource,ClaudeMcpServers,VsCodeUserProfile,EdgeLocalStateFlags}` |
| `Shmuelie.Dsc.Tools.Windows` | `shmuelie-dsc-windows` | `Shmuelie.Dsc.Windows/{RegistryJsonString,ScheduledTask,LocalGroupMember,EnvironmentPath,DevDriveFilters}` |
| `Shmuelie.Dsc.Tools.Store` | `shmuelie-dsc-store` | `Shmuelie.Dsc.Store/{App,AppUpdates}` |
| `Shmuelie.Dsc.Tools.Git` | `shmuelie-dsc-git` | `Shmuelie.Dsc.Git/{GitRepository}` |
| `Shmuelie.Dsc.Tools.PowerShell` | `shmuelie-dsc-powershell` | `Shmuelie.Dsc.PowerShell/{PSResourceRepository,SavePSResource}` |
| `Shmuelie.Dsc.Tools.WinGet` | `shmuelie-dsc-winget` | `Shmuelie.Dsc.WinGet/{WinGetPin}` |
| `Shmuelie.Dsc.Tools.DotNet` | `shmuelie-dsc-dotnet` | `Shmuelie.Dsc.DotNet/{DotNetTool}` |
| `Shmuelie.Dsc.Tools.Chocolatey` | `shmuelie-dsc-chocolatey` | `Shmuelie.Dsc.Chocolatey/{ChocoInstaller}` |
| `Shmuelie.Dsc.Tools.GitHub` | `shmuelie-dsc-github` | `Shmuelie.Dsc.GitHub/{GitHubCliConfig,GitHubCliExtension,GitHubCliAlias,GitHubCliGitCredential,GitHubReleaseAsset}` |
| `Shmuelie.Dsc.Tools.Copilot` | `shmuelie-dsc-copilot` | `Shmuelie.Dsc.Copilot/{CopilotPlugin,CopilotMarketplace,CopilotConfig}` |
| `Shmuelie.Dsc.Tools.Python` | `shmuelie-dsc-python` | `Shmuelie.Dsc.Python/{PythonRuntime,UvTool,UvToolList,PipPackage,PipPackageList}` |
| `Shmuelie.Dsc.Tools.Npm` | `shmuelie-dsc-npm` | `Shmuelie.Dsc.Npm/{NpmUserConfig,NpmPackage,NpmPackageList}` |
| `Shmuelie.Dsc.Tools.VisualStudio` | `shmuelie-dsc-vs` | `Shmuelie.Dsc.VisualStudio/{VsSettings,VsExtension,VsComponents}` |
