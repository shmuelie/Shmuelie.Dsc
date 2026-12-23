---
title: Schema Conformance & Snapshots
description: Offline validation of Shmuelie.Dsc C# models against pinned Microsoft DSC v3 JSON Schemas and provider snapshots.
---

# Schema Conformance & Provider Snapshots

`Shmuelie.Dsc` validates serialized C# models strictly offline against pinned official DSC v3 JSON Schemas using `Corvus.Text.Json.Validator` (Apache-2.0) with `allowFileSystemAndHttpResolution: false` and `alwaysAssertFormat: true`.

## Official DSC v3 Bundled & Built-In Schemas

`tests/Shmuelie.Dsc.SchemaConformance.Tests/Schemas/` stores pinned Draft 7 and Draft 2020-12 schemas from `PowerShell/DSC` together with a `provenance.json` manifest recording the exact release tag, 40-character commit SHA, and per-file origin:

- Configuration document schema (`bundled/config/document.json`)
- Configuration and resource `get` / `test` / `set` operation-result schemas (`bundled/outputs/**`)
- Official built-in resource property schemas (`resources/*.schema.json`)

## Provider Schema Snapshots

`schemas/providers/` stores versioned JSON Schema snapshots and `dsc-resourcegen` manifests for provider resource packages (`FileSystem`, `WindowsUpdate`, `WindowsDeveloper`) along with a provenance audit covering all provider packages.

To preview offline generation against a checked-in provider snapshot:

```powershell
dsc-resourcegen generate --manifest schemas/providers/FileSystem/manifest.json --stdout
```

To run the offline conformance suite:

```powershell
dotnet test --project tests/Shmuelie.Dsc.SchemaConformance.Tests/Shmuelie.Dsc.SchemaConformance.Tests.csproj -c Release
```
