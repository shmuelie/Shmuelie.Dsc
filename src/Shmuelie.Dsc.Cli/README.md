# Shmuelie.Dsc.Cli

Portable, trim-safe, NativeAOT-compatible .NET 10 & .NET 11 client wrapper for invoking the Microsoft Desired State Configuration (`dsc`) v3 CLI executable using strongly-typed [`Shmuelie.Dsc.Json`](../Shmuelie.Dsc.Json/README.md) models.

## Features

- Strongly-typed async operations for `dsc config` (`get`, `test`, `set`, `export`, `resolve`) and `dsc resource` (`list`, `schema`, `get`, `test`, `set`, `delete`, `export`).
- Zero reflection (`JsonSerializerIsReflectionEnabledByDefault=false`) and full NativeAOT compatibility.
- Configurable executable path, working directory, environment variables, `--trace-level` trace capture, stdin JSON piping, cancellation, and structured `DscCliException` diagnostics.
- Injectable `IDscProcessRunner` abstraction for deterministic offline unit testing.

## Quick Start

```csharp
using Shmuelie.Dsc.Cli;
using Shmuelie.Dsc.Json;

DscCliClient client = new(new DscCliOptions
{
    ExecutablePath = "dsc",
    TraceLevel = DscTraceLevel.Warn
});

DscCliResult<IReadOnlyList<DscResourceListEntry>> resources = await client.ResourceListAsync();
```
