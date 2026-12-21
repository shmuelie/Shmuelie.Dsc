# Shmuelie.Dsc.SchemaGen

Roslyn incremental source generator (`IIncrementalGenerator`) that emits compile-time DSC v3 JSON Schema (`draft/2020-12`) documents directly from strongly-typed C# resource property models — with zero runtime reflection and full NativeAOT compatibility.

## Usage

Annotate a `partial` properties model with `[DscResourceSchema]` (from `Shmuelie.Dsc.Json`) and standard BCL / `System.Text.Json` / `[DscSchemaProperty]` attributes:

```csharp
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

[DscResourceSchema(Title = "UvTool")]
public sealed partial record UvToolProperties
{
    /// <summary>Python CLI tool package name managed via uv tool install.</summary>
    [JsonPropertyName("name")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Name { get; init; }

    /// <summary>Indicates whether the uv tool is currently installed.</summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public bool? Installed { get; init; }
}
```

The generator implements `IDscJsonSchemaProvider` on `UvToolProperties`, exposing `UvToolProperties.JsonSchema` as a compile-time constant string. For external or non-`partial` models, annotate a `partial` context class with `[DscSchemaFor(typeof(MyProperties))]`.
