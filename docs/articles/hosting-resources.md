# Hosting Dual-Transport DSC v3 Resources (`Shmuelie.Dsc.Hosting`)

`Shmuelie.Dsc.Hosting` lets you implement a DSC v3 resource once as a strongly-typed, NativeAOT-compatible C# handler and expose it automatically over:

1. **CLI mode** (`<tool> <resource> get|test|set|schema [--what-if]`) using stdin/stdout JSON, structured stderr trace lines, and standardized DSC exit codes (`DscHostExitCodes`).
2. **JSON-RPC 2.0 mode** (`<tool> rpc`) hosting all registered resources over newline-delimited JSON-RPC 2.0 stdio via `Shmuelie.Dsc.JsonRpc.Server`.
3. **Manifest generation** (`<tool> manifest list|print|export --dir <path> [--bundle]`) emitting schema-valid `*.dsc.resource.json` and `*.dsc.manifests.json` manifests declaring both CLI and JSON-RPC transports.

## Implementing a Resource Handler

Derive from `DscResourceHandlerBase<TProperties>` and pass your source-generated `JsonTypeInfo<TProperties>`:

```csharp
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

internal sealed class GreetingHandler()
    : DscResourceHandlerBase<GreetingProperties>(GreetingJsonContext.Default.GreetingProperties)
{
    public override string ResourceType => "Contoso.Example/Greeting";
    public override string CommandName => "greeting";
    public override string Description => "Ensure a greeting file contains the desired text.";
    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;
    public override string JsonSchemaText => """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "additionalProperties": false,
          "required": ["path", "text"],
          "properties": {
            "path": { "type": "string", "minLength": 1 },
            "text": { "type": "string" }
          }
        }
        """;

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

- `IDscToolProcessRunner` / `DscToolProcessRunner` — injectable process execution using `ProcessStartInfo.ArgumentList`, Windows Machine+User `PATH` refresh, ANSI escape stripping (`StripAnsiSequences`), whole-token matching (`ContainsWholeToken`), and `.cmd`/`.bat` metacharacter validation (`ValidateShellSafeArgument`).
- `DscFileUtilities` — atomic UTF-8 no-BOM writes (`WriteAllTextUtf8NoBomAtomic`), SHA-256 hashing (`ComputeSha256Hex`), and property-order-insensitive canonical JSON comparison (`JsonNodeDeepEquals`).
