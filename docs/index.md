# Shmuelie.Dsc

Portable, trim-safe, NativeAOT-compatible .NET 10 libraries and tooling for **Microsoft Desired State Configuration (DSC) v3**.

Every library disables reflection-based JSON serialization (`JsonSerializerIsReflectionEnabledByDefault=false`), ships source-generated `System.Text.Json` contexts, and implements structural value equality across all models.

## Quick Links

- [Getting Started](articles/getting-started.md) — Install packages, build `.dsc.json`/`.dsc.yaml` documents, and invoke `dsc` from .NET.
- [Packages Overview](articles/packages.md) — Explore all 17 core, provider, CLI tool, and MSBuild task packages.
- [Resource Generation (`dsc-resourcegen`)](articles/resourcegen.md) — Generate strongly-typed NativeAOT models from JSON Schemas via CLI or MSBuild.
- [Schema Conformance & Snapshots](articles/schema-conformance.md) — Offline schema validation against pinned `PowerShell/DSC` releases.
- [API Reference](api/index.md) — Full XML-documented .NET API reference for all 15 libraries.

## Design Guarantees

- **Zero runtime reflection**: All serialization uses `System.Text.Json` source generation (`JsonSerializerContext`) and passes `PublishAot=true` smoke tests with zero `IL2xxx`/`IL3xxx` warnings.
- **Zero third-party runtime dependencies**: Core and resource provider libraries depend only on `Shmuelie.Dsc.Json` and the .NET 10 BCL.
- **Structural equality**: Collections, dictionaries, and `JsonElement` properties compare by value for deterministic diffing and testing.
- **Public API tracking**: All 15 library assemblies are tracked with `PublicApiAnalyzers` and `EnablePackageValidation=true`.
