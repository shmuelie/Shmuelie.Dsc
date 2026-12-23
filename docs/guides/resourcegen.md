---
title: Resource Generation
description: Generate strongly-typed, NativeAOT-compatible C# DSC v3 resource models from JSON Schemas using dsc-resourcegen or MSBuild.
---

# Resource Generation (`dsc-resourcegen` & MSBuild)

`Shmuelie.Dsc` provides two ways to generate strongly-typed, NativeAOT-compatible C# resource models from DSC v3 JSON Schemas:

1. **`Shmuelie.Dsc.ResourceGen`** — a `.NET` CLI tool (`dsc-resourcegen`) for on-demand generation, schema snapshotting, and CI checks.
2. **`Shmuelie.Dsc.ResourceGen.Build`** — a build-only MSBuild task/targets package (`DevelopmentDependency=true`) that emits `.g.cs` files into `obj/` before `CoreCompile`, allowing `System.Text.Json`'s source generator to consume generated types in the same build.

## CLI Tool (`dsc-resourcegen`)

### Install

```powershell
dotnet tool install -g Shmuelie.Dsc.ResourceGen
```

### Common Commands

```powershell
# Generate a single resource to stdout
dsc-resourcegen generate `
  --resource-type Microsoft.Windows/Registry `
  --schema registry.schema.json `
  --namespace Contoso.Dsc

# Read schema JSON from stdin and emit a named JsonSerializerContext
Get-Content firewall.schema.json -Raw | dsc-resourcegen generate `
  -r Microsoft.Windows/FirewallRuleList `
  -s - `
  --context-name FirewallJsonContext > FirewallRuleList.g.cs

# Generate directly from a DSC v3 resource manifest (*.dsc.resource.json or *.dsc.manifests.json)
dsc-resourcegen generate `
  --resource-manifest osinfo.dsc.resource.json `
  --namespace Contoso.Dsc

# Generate a batch of resources from manifest.json
dsc-resourcegen generate `
  --manifest schemas/manifest.json `
  --output src/GeneratedResources `
  --context-name GeneratedResourcesJsonContext `
  --overwrite

# Snapshot locally installed `dsc` schemas + manifest.json for offline/CI generation
dsc-resourcegen snapshot `
  --output schemas `
  --namespace Contoso.Dsc
```

### `generate` Options

| Option | Description |
| --- | --- |
| `-r, --resource-type <type>` | Canonical DSC resource type (e.g. `Microsoft.Windows/Registry`). |
| `-s, --schema <path\|->` | Schema JSON file path, or `-` for stdin. |
| `-m, --manifest <path>` | Batch manifest JSON (`{ rootNamespace, contextName, metadataType, layout, friendAssembly, resources: [...] }`). |
| `--resource-manifest <path>` | Official DSC v3 resource manifest (`*.dsc.resource.json` or `*.dsc.manifests.json`). |
| `--from-dsc` | Discover resources via local `dsc resource list` and `dsc resource schema`. |
| `--resource <filter>` | Resource type filter passed to `dsc resource list` with `--from-dsc`. |
| `-o, --output <dir\|->` | Output directory, or `-` / omitted for stdout. |
| `--stdout` | Force output to stdout even when `--output` is set. |
| `--output-format <csharp\|json>` | Stdout format: single compilation unit (`csharp`) or `{ "files": [...] }` (`json`). |
| `-n, --namespace <ns>` | Root C# namespace (default: `Shmuelie.Dsc.GeneratedResources`). |
| `--context-name <name>` | Emit a public `JsonSerializerContext` with this class name. |
| `--metadata-type <name>` | Metadata POCO type name on generated resource classes (default: `DscMetadata`). |
| `--layout <per-type\|per-resource>` | Output file layout for directory/JSON modes (default: `per-type`). |
| `--friend-assembly` | Emit `protected internal override` for friend assemblies of `Shmuelie.Dsc.Json`. |
| `--overwrite` / `--clean` / `--dry-run` | Control existing file handling when writing to a directory. |

## MSBuild Integration (`Shmuelie.Dsc.ResourceGen.Build`)

Reference `Shmuelie.Dsc.ResourceGen.Build` with `PrivateAssets="all"` alongside `Shmuelie.Dsc.Json`:

```xml
<ItemGroup>
  <PackageReference Include="Shmuelie.Dsc.Json" Version="1.1.0" />
  <PackageReference Include="Shmuelie.Dsc.ResourceGen.Build" Version="1.1.0" PrivateAssets="all" />
</ItemGroup>

<PropertyGroup>
  <DscResourceGenRootNamespace>MyApp.Dsc</DscResourceGenRootNamespace>
  <DscResourceGenContextName>MyGeneratedResourcesContext</DscResourceGenContextName>
</PropertyGroup>

<ItemGroup>
  <DscResourceSchema Include="schemas\widget.schema.json" ResourceType="Contoso.Example/Widget" />
  <DscResourceManifest Include="schemas\osinfo.dsc.resource.json" />
</ItemGroup>
```

The task computes a SHA-256 fingerprint over all input schemas, manifests, and MSBuild properties so unchanged builds skip regeneration while stale `.g.cs` files are automatically pruned.

### MSBuild Properties & Item Metadata

- `DscResourceGenRootNamespace` (defaults to `$(RootNamespace)`)
- `DscResourceGenContextName` (optional generated `JsonSerializerContext` class name)
- `DscResourceGenMetadataType` (default: `DscMetadata`)
- `DscResourceGenLayout` (`per-type` or `per-resource`, default: `per-type`)
- `DscResourceGenFriendAssembly` (`true` / `false`, default: `false`)
- `DscResourceGenOutputDir` (default: `$(IntermediateOutputPath)DscResourceGen\`)
- `@(DscResourceSchema)` metadata: `ResourceType` (required), optional `Namespace`, `ClassName`, `MetadataType`
- `@(DscResourceManifest)`: batch `manifest.json`, `*.dsc.resource.json`, or `*.dsc.manifests.json`
