---
_layout: landing
title: Shmuelie.Dsc
description: Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 libraries and dual-transport CLI + JSON-RPC 2.0 tooling for Microsoft Desired State Configuration (DSC) v3.
---

# Shmuelie.Dsc

Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 libraries and .NET 11 tooling for **Microsoft Desired State Configuration (DSC) v3**.

Every library disables reflection-based JSON serialization (`JsonSerializerIsReflectionEnabledByDefault=false`), ships source-generated `System.Text.Json` contexts, and implements structural value equality across all models.

## Quick Links

- [Getting Started](guides/getting-started.md) — Install packages, build `.dsc.json`/`.dsc.yaml` documents, and invoke `dsc` from .NET.
- [Packages Overview](guides/packages.md) — Explore all 33 core, provider, CLI tool, source generator, and MSBuild task packages.
- [Hosting DSC v3 Resources](guides/hosting-resources.md) — Build NativeAOT dual-transport (CLI and JSON-RPC 2.0) resources with `Shmuelie.Dsc.Hosting`.
- [Shmuelie DSC Resource Tools](guides/shmuelie-dsc-tools.md) — Use `shmuelie-dsc-fs`, `shmuelie-dsc-devtools`, `shmuelie-dsc-windows`, `shmuelie-dsc-store`, `shmuelie-dsc-git`, `shmuelie-dsc-powershell`, and `shmuelie-dsc-winget` with `dsc`.
- [Resource Generation (`dsc-resourcegen`)](guides/resourcegen.md) — Generate strongly-typed NativeAOT models from JSON Schemas via CLI or MSBuild.
- [Schema Conformance & Snapshots](guides/schema-conformance.md) — Offline schema validation against pinned `PowerShell/DSC` releases.
- [API Reference](api/index.md) — Full XML-documented .NET API reference for all 23 libraries.

## Design Guarantees

- **Zero runtime reflection**: All serialization uses `System.Text.Json` source generation (`JsonSerializerContext`) and passes `PublishAot=true` smoke tests with zero `IL2xxx`/`IL3xxx` warnings.
- **Zero third-party runtime dependencies**: Core and resource provider libraries depend only on `Shmuelie.Dsc.Json` and the .NET BCL (`net10.0` and `net11.0`).
- **Structural equality**: Collections, dictionaries, and `JsonElement` properties compare by value for deterministic diffing and testing.
- **Public API tracking**: All 23 library assemblies are tracked with `PublicApiAnalyzers` and `EnablePackageValidation=true`.
