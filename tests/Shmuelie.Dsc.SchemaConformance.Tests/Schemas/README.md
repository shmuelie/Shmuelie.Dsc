# Pinned DSC v3 JSON Schemas

This directory contains pinned copies of the official DSC v3 bundled configuration, operation-result (`get`/`test`/`set`), and built-in resource JSON Schemas from [`PowerShell/DSC`](https://github.com/PowerShell/DSC).

All schema conformance tests execute **strictly offline** using these local files. Source version, commit SHA, and per-file origin are tracked in [`provenance.json`](provenance.json).

## Directory Layout

- `provenance.json` — Pinned `PowerShell/DSC` release tag, exact commit SHA, and origin of every checked-in schema file.
- `bundled/config/document.json` — Bundled DSC v3 configuration document schema (`schemas/v3/bundled/config/document.json`).
- `bundled/outputs/config/{get,set,test}.json` — Bundled DSC v3 configuration operation-result schemas (`schemas/v3/bundled/outputs/config/*.json`).
- `bundled/outputs/resource/{get,set,test}.json` — Bundled DSC v3 resource operation-result schemas (`schemas/v3/bundled/outputs/resource/*.json`).
- `bundled/resource/manifest.json` — Official DSC v3 resource manifest schema (`dsc schema --type resource-manifest -o pretty-json`).
- `resources/*.schema.json` — Official built-in resource property schemas (`schema.embedded` extracted from upstream `*.dsc.resource.json` manifests, plus `dsc resource schema` output for command-schema built-in resources `Microsoft.DSC.Debug/Echo` and `Microsoft.Windows/Registry`).

## Refreshing Pinned Schemas for a New DSC v3 Release

When a new stable `PowerShell/DSC` release ships:

1. **Resolve the release tag's commit SHA:**
   ```powershell
   $tag = 'v3.x.y'
   $ref = gh api "repos/PowerShell/DSC/git/ref/tags/$tag" | ConvertFrom-Json
   $sha = if ($ref.object.type -eq 'tag') {
       (gh api "repos/PowerShell/DSC/git/tags/$($ref.object.sha)" | ConvertFrom-Json).object.sha
   } else {
       $ref.object.sha
   }
   ```

2. **Re-download bundled schemas from `PowerShell/DSC` at `$sha`:**
   For each `sourceKind: "github-bundled"` entry in `provenance.json`:
   ```powershell
   gh api "repos/PowerShell/DSC/contents/$sourcePath?ref=$sha" -H "Accept: application/vnd.github.raw"
   ```
   Write UTF-8 (no BOM, LF line endings) to the corresponding `localPath`.

3. **Re-extract embedded resource schemas from `PowerShell/DSC` manifests at `$sha`:**
   For each `sourceKind: "github-manifest-embedded"` entry in `provenance.json`, download `sourcePath` at `$sha`, parse JSON, extract `.schema.embedded`, and write formatted UTF-8 JSON to `localPath`.

4. **Re-export command-based resource schemas using the matching `dsc` release binary:**
   Install the matching `PowerShell/DSC` release (`$tag`) and run each `sourceKind: "dsc-cli-command"` command recorded in `provenance.json` (e.g., `dsc resource schema -r Microsoft.Windows/Registry -o pretty-json`), writing output to `localPath`.

5. **Update `provenance.json`:**
   Update `version` and `commit` (and add/remove entries under `schemas` if upstream resources change).

6. **Validate conformance:**
   ```powershell
   dotnet test --project tests/Shmuelie.Dsc.SchemaConformance.Tests/Shmuelie.Dsc.SchemaConformance.Tests.csproj -c Release
   ```
   Review any schema diff or validation failure carefully — schema changes may indicate new or changed DSC v3 model fields in `Shmuelie.Dsc.Json` or `Shmuelie.Dsc.Resources`.
