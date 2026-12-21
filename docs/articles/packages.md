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
| `Shmuelie.Dsc.ExportMatcher` | Ranks candidate exported DSC configurations against a target configuration (`DscExportMatcher.SelectBestMatch`) with per-resource property diffs. |
| `Shmuelie.Dsc.Resources` | Strongly-typed models and `DscBuiltinResourcesJsonSerializerContext` for the 14 concrete-schema DSC 3.0 built-in resources (Windows Registry, Service, FirewallRuleList, FeatureOnDemandList, OptionalFeatureList, RebootPending, OSInfo, Echo, Apt, Brew, Assertion, RunCommandOnSet, PowerShellScript, WindowsPowerShellScript). |

## Code Generation Tooling

| Package | Kind | Purpose |
| --- | --- | --- |
| `Shmuelie.Dsc.ResourceGen` | `.NET` Tool (`dsc-resourcegen`) | Generates NativeAOT C# resource models and optional `JsonSerializerContext` classes from JSON Schemas, `*.dsc.resource.json` manifests, or local `dsc` discovery. |
| `Shmuelie.Dsc.ResourceGen.Build` | MSBuild Task (`DevelopmentDependency`) | Runs `ResourceGen` incrementally before `CoreCompile` so `System.Text.Json` source generation can consume emitted types directly. |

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
