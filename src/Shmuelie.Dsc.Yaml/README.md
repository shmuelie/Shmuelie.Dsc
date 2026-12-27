# Shmuelie.Dsc.Yaml

Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 library for reading and writing `.dsc.yaml` configuration documents, resource manifests, and DSC v3 operation results using [`Shmuelie.Dsc.Json`](../Shmuelie.Dsc.Json/README.md) models and `System.Text.Json` source-generated `JsonTypeInfo<T>` metadata with `JsonSerializerIsReflectionEnabledByDefault=false`.

## Features

- Zero external dependencies — bridges YAML 1.2 Core Schema directly to UTF-8 JSON for reflection-free `System.Text.Json` deserialization.
- Supports block mappings and sequences, flow collections (`{...}`, `[...]`), single/double-quoted strings, literal (`|`) and folded (`>`) multiline block scalars, comments, document markers (`---` / `...`), and YAML anchors/aliases (`&` / `*` / `<<`).
- Emits clean, idiomatic YAML with automatic quoting of DSC expressions (such as `[resourceId(...)]`), multiline literal block scalars, and compact sequence-of-mapping layout.

## Quick Start

```csharp
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Yaml;

DscConfigurationDocument? doc = DscYamlSerializer.DeserializeDocument(yamlText);
string yaml = DscYamlSerializer.SerializeDocument(doc!);
```
