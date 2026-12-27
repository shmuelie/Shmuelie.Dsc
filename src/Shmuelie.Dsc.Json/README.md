# Shmuelie.Dsc.Json

A portable .NET 10 & .NET 11 library defining strongly-typed C# models and a
`System.Text.Json` source-generated serializer context (`DscJsonSerializerContext`)
mirroring the DSC v3 configuration document and operation result JSON schemas.
It has no external package dependencies, declares `IsAotCompatible=true`, and
disables reflection-based JSON serialization.

## Installation

```powershell
dotnet add package Shmuelie.Dsc.Json
```

## Usage

Deserialize or serialize directly using `DscJsonSerializerContext.Default`:

```csharp
using System.Text.Json;
using Shmuelie.Dsc.Json;

DscConfigurationDocument? configuration = JsonSerializer.Deserialize(
    File.ReadAllText("resolved.json"),
    DscJsonSerializerContext.Default.DscConfigurationDocument);

foreach (DscConfigurationResource resource in configuration!.Resources)
{
    Console.WriteLine($"{resource.Type} {resource.Name}");
}

DscConfigurationGetResult? get = JsonSerializer.Deserialize(
    File.ReadAllText("get.json"),
    DscJsonSerializerContext.Default.DscConfigurationGetResult);

foreach (DscResourceResult<DscGetResponse> entry in get!.Results)
{
    if (entry.Result is DscLeafResult<DscGetResponse> leaf)
    {
        Console.WriteLine(leaf.Response.ActualState.GetRawText());
    }
}

string roundTripped = JsonSerializer.Serialize(
    configuration,
    DscJsonSerializerContext.Default.DscConfigurationDocument);
```

## Schema models

| Type | Mirrors DSC Schema |
| --- | --- |
| `DscConfigurationDocument` / `<TDocumentMetadata>` / `<TDocumentMetadata, TResourceMetadata>` / `DscTypedConfigurationDocument<TResource>` / `<TResource, TDocumentMetadata>` | `configuration` (`$schema`, `contentVersion`, `directives`, `executionInformation`, `metadata`, `parameters`, `variables`, `functions`, `resources`, `outputs`) |
| `DscConfigurationResource` / `<TResourceMetadata>` / `DscResource<TProperties>` / `<TProperties, TResourceMetadata>` / `DscGroupResource` / `DscIncludeResource` | `Resource` (`type`, `name`, `requireVersion`, `condition`, `dependsOn`, `directives`, `executionInformation`, `copy`, `properties`, `resources`, `metadata`) |
| `DscConfigurationResult<TResponse>` / `DscConfigurationGetResult` / `TestResult` / `SetResult` (plus `<TDocumentMetadata>` and `<TDocumentMetadata, TResourceMetadata>` variants) | `configuration-{get,test,set}-result` envelopes (`results`, `messages`, `hadErrors`, `outputs`, `executionInformation`, `metadata`) |
| `DscGetResponse` / `<TState>`, `DscTestResponse` / `<TState>`, `DscSetResponse` / `<TState>`, `DscLeafResult` / `DscChildResults` | `GetResult` / `TestResult` / `SetResult` union (leaf response object or nested array of child resource results) |
| `DscExecutionInformation` / `DscMetadata` | Execution timing (`DateTimeOffset?`, `duration`), enums, `restartRequired`, `copyLoops`, `whatIf`, `Microsoft.DSC` |
| `DscOperation`, `DscExecutionKind`, `DscSecurityContextKind`, `DscMessageLevel`, `DscResourceDiscoveryMode`, `DscCopyMode`, `DscDataType` | Built-in `JsonStringEnumConverter<T>` string enums |

All schema records implement structural `IEquatable<T>` and matching `GetHashCode()`
over collections, dictionaries, and `JsonElement` values (via `DscEquality`).

## Strongly-typed resources and custom metadata

1. **Typed helpers on default models**:
   - Built-in wrappers: `DscGroupResource` (`Microsoft.DSC/Group`) and `DscIncludeResource` (`Microsoft.DSC/Include`).
   - On `DscConfigurationResource` / `DscConfigurationResourceBase`: `GetProperties<T>`, `TryGetProperties<T>`, `WithProperties<T>`, `ToResource<TResource>`, and `FromResource<TResource>`.
   - On `DscGetResponse`, `DscTestResponse`, and `DscSetResponse`: `GetActualState<T>`, `TryGetActualState<T>`, `GetDesiredState<T>`, `GetBeforeState<T>`, `GetAfterState<T>`, `FromState<T>`, and `ToTypedResponse<T>`.
2. **Strongly-typed resource classes and generic models**:
   - Subclass `DscConfigurationResourceBase` (or `DscResource<TProperties>` / `DscResource<TProperties, TResourceMetadata>`) and use `DscTypedConfigurationDocument<TResource>` (or `<TResource, TDocumentMetadata>`). Override `GetProperties()` if passing custom subclasses directly to `Shmuelie.Dsc.ExportMatcher`.
   - Subclass `DscMetadata` for strongly-typed custom document/resource metadata POCOs and register closed generic document/result types on your `JsonSerializerContext`.
