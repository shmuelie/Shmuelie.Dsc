---
title: Hosting DSC v3 Resources
description: Build NativeAOT dual-transport CLI and JSON-RPC 2.0 Microsoft DSC v3 resources with Shmuelie.Dsc.Hosting.
---

# Hosting Dual-Transport DSC v3 Resources (`Shmuelie.Dsc.Hosting`)

`Shmuelie.Dsc.Hosting` lets you implement a DSC v3 resource once as a strongly-typed, NativeAOT-compatible C# handler and expose it automatically over:

1. **CLI mode** (`<tool> <resource> get|test|set|schema [--what-if]`) using stdin/stdout JSON, structured stderr trace lines, and standardized DSC exit codes (`DscHostExitCodes`).
2. **JSON-RPC 2.0 mode** (`<tool> rpc`) hosting all registered resources over newline-delimited JSON-RPC 2.0 stdio via `Shmuelie.Dsc.JsonRpc.Server`.
3. **Manifest generation** (`<tool> manifest list|print|export --dir <path> [--bundle] [--transport <cli|both|jsonrpc>]`) emitting schema-valid `*.dsc.resource.json` and `*.dsc.manifests.json` manifests (defaulting to CLI-only for DSC 3.3+ compatibility, with `--transport both` or `--transport jsonrpc` to opt into DSC 3.4+ JSON-RPC transport declarations).

## Implementing a Resource Handler

Annotate your `partial` properties record with `[DscResourceSchema]` (from `Shmuelie.Dsc.Json`) and reference `Shmuelie.Dsc.SchemaGen` (`PrivateAssets="all"`). Then derive your handler from `DscSchemaResourceHandlerBase<TProperties>` — no hand-written `JsonSchemaText` string needed:

```csharp
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

[DscResourceSchema(Title = "Greeting")]
public sealed partial record GreetingProperties
{
    /// <summary>Target file path.</summary>
    [JsonPropertyName("path")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Path { get; init; }

    /// <summary>Desired greeting text.</summary>
    [JsonPropertyName("text")]
    public required string Text { get; init; }
}

internal sealed class GreetingHandler()
    : DscSchemaResourceHandlerBase<GreetingProperties>(GreetingJsonContext.Default.GreetingProperties)
{
    public override string ResourceType => "Contoso.Example/Greeting";
    public override string CommandName => "greeting";
    public override string Description => "Ensure a greeting file contains the desired text.";
    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    protected override Task<GreetingProperties> GetCoreAsync(
        GreetingProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string current = File.Exists(desired.Path) ? File.ReadAllText(desired.Path) : string.Empty;
        return Task.FromResult(desired with { Text = current });
    }

    protected override async Task<DscResourceTestResult<GreetingProperties>> TestCoreAsync(
        GreetingProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        GreetingProperties actual = await GetCoreAsync(desired, context, cancellationToken);
        bool ok = string.Equals(actual.Text, desired.Text, StringComparison.Ordinal);
        return new DscResourceTestResult<GreetingProperties>(actual, ok, ok ? [] : ["text"]);
    }

    protected override async Task<DscResourceSetResult<GreetingProperties>> SetCoreAsync(
        GreetingProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        GreetingProperties before = await GetCoreAsync(desired, context, cancellationToken);
        if (string.Equals(before.Text, desired.Text, StringComparison.Ordinal))
        {
            return new DscResourceSetResult<GreetingProperties>(before, before, []);
        }

        if (context.ExecutionType != DscExecutionKind.WhatIf)
        {
            DscFileUtilities.WriteAllTextUtf8NoBomAtomic(desired.Path, desired.Text);
        }

        return new DscResourceSetResult<GreetingProperties>(before, desired, ["text"]);
    }
}
```

## Wiring `DscResourceHost`

```csharp
using Shmuelie.Dsc.Hosting;

DscResourceHost host = new DscResourceHostBuilder("contoso-dsc", "1.0.0")
    .AddResource(new GreetingHandler())
    .Build();

return await host.RunAsync(args);
```

## Shared Utilities

For application settings backed by a JSON file, reference `Shmuelie.Dsc.Settings` and derive from
`JsonSettingsResourceHandlerBase<TProperties>` with a source-generated `JsonTypeInfo<TProperties>`.
Implement `GetFileStore` and resource identity properties; get/test/set/whatIf and generated schema
support are supplied. Only explicitly present top-level input properties are patched, including
null/default resets, while unmanaged keys are preserved. Override `GetManagedPropertyNames` to
exclude routing keys, `GetSettingsObject` for nested sections, and `ValidateSettings` for validation.
`JsonSettingsFileStore` holds a cross-process lock across read-modify-write and replaces settings
atomically without a UTF-8 BOM. Configure recovery, migration, timeout, and owner-only permissions
through `JsonSettingsFileStoreOptions`. See the [Settings package README](../../src/Shmuelie.Dsc.Settings/README.md).

- `IDscToolProcessRunner` / `DscToolProcessRunner` — injectable process execution using `ProcessStartInfo.ArgumentList`, Windows Machine+User `PATH` refresh, ANSI escape stripping (`StripAnsiSequences`), whole-token matching (`ContainsWholeToken`), and `.cmd`/`.bat` metacharacter validation (`ValidateShellSafeArgument`).
- `DscFileUtilities` — atomic UTF-8 no-BOM writes (`WriteAllTextUtf8NoBomAtomic`), SHA-256 hashing (`ComputeSha256Hex`), and property-order-insensitive canonical JSON comparison (`JsonNodeDeepEquals`).
