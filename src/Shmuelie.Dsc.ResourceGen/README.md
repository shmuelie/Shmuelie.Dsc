# Shmuelie.Dsc.ResourceGen

Generates NativeAOT-compatible, strongly-typed C# resource models, structural
`IEquatable<T>` / `GetHashCode()` implementations, custom discriminated-union
converters, and optional `System.Text.Json` `JsonSerializerContext` classes from
DSC v3 JSON Schemas.

Packaged as a `.NET` tool (`dsc-resourcegen`).

## Installation

```powershell
dotnet tool install -g Shmuelie.Dsc.ResourceGen
```

## Usage

```powershell
# Generate a single resource to stdout (default when --output is omitted)
dsc-resourcegen generate `
  --resource-type Microsoft.Windows/Registry `
  --schema registry.schema.json `
  --namespace Contoso.Dsc

# Read schema JSON from stdin and emit a named JsonSerializerContext to stdout
Get-Content firewall.schema.json -Raw | dsc-resourcegen generate `
  -r Microsoft.Windows/FirewallRuleList `
  -s - `
  --context-name FirewallJsonContext > FirewallRuleList.g.cs

# Generate per-type files into a directory from a batch manifest
dsc-resourcegen generate `
  --manifest schemas\manifest.json `
  --output src\GeneratedResources `
  --context-name GeneratedResourcesJsonContext `
  --overwrite

# Emit structured JSON file map to stdout
dsc-resourcegen generate `
  --manifest schemas\manifest.json `
  --stdout `
  --output-format json

# Generate directly from a DSC v3 resource manifest (*.dsc.resource.json)
dsc-resourcegen generate `
  --resource-manifest osinfo.dsc.resource.json `
  --namespace Contoso.Dsc

# Discover schemas directly from locally installed `dsc` resources
dsc-resourcegen generate `
  --from-dsc `
  --resource "Microsoft.Windows/*" `
  --output src\WindowsResources

# Snapshot local `dsc` schemas + manifest.json for offline/CI generation
dsc-resourcegen snapshot `
  --output schemas `
  --namespace Contoso.Dsc
```

## Options (`generate`)

- `-r, --resource-type <type>`: Canonical DSC resource type (e.g. `Microsoft.Windows/Registry`).
- `-s, --schema <path|->`: Schema JSON file path, or `-` for standard input.
- `-m, --manifest <path>`: Batch manifest JSON (`{ rootNamespace, contextName, metadataType, layout, friendAssembly, resources: [...] }`).
- `--resource-manifest <path>`: DSC v3 resource manifest (`*.dsc.resource.json` or `*.dsc.manifests.json`); auto-extracts `type`, `description`, and embedded/referenced JSON Schema.
- `--from-dsc`: Query local `dsc resource list` and `dsc resource schema`.
- `--resource <filter>`: Filter passed to `dsc resource list` with `--from-dsc`.
- `-o, --output <dir|->`: Output directory, or `-` / omitted to write to stdout.
- `--stdout`: Force writing output to stdout.
- `--output-format <csharp|json>`: Format for stdout (`csharp` emits a single compilation unit; `json` emits `{ "files": [...] }`).
- `-n, --namespace <ns>`: Root C# namespace (default: `Shmuelie.Dsc.GeneratedResources`).
- `--context-name <name>`: Emit a public `JsonSerializerContext` with this class name (omitted by default).
- `--metadata-type <name>`: Metadata POCO type name used on generated resource classes (default: `DscMetadata`).
- `--layout <per-type|per-resource>`: File layout for directory or JSON output (default: `per-type`).
- `--friend-assembly`: Emit `protected internal override` instead of `protected override` for assemblies listed in `Shmuelie.Dsc.Json` `InternalsVisibleTo`.
- `--overwrite` / `--clean` / `--dry-run`: Control file replacement when writing to a directory.
