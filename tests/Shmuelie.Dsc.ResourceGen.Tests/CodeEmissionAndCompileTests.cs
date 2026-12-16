using System.Reflection;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.ResourceGen.Models;

namespace Shmuelie.Dsc.ResourceGen.Tests;

public sealed class CodeEmissionAndCompileTests
{
    private const string FirewallSchemaJson = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#",
          "type": "object",
          "required": ["rules"],
          "properties": {
            "rules": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "name": { "type": "string" },
                  "protocol": { "type": "integer", "minimum": 0, "maximum": 256 },
                  "direction": { "type": "string", "enum": ["Inbound", "Outbound"] },
                  "profiles": {
                    "type": "array",
                    "items": { "type": "string", "enum": ["Domain", "Private", "Public", "All"] }
                  }
                }
              }
            }
          }
        }
        """;

    private const string RegistrySchemaJson = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#",
          "type": "object",
          "required": ["keyPath"],
          "properties": {
            "keyPath": { "type": "string" },
            "valueName": { "type": "string" },
            "valueData": {
              "oneOf": [
                { "const": "None" },
                { "type": "object", "required": ["String"], "properties": { "String": { "type": "string" } } },
                { "type": "object", "required": ["DWord"], "properties": { "DWord": { "type": "integer", "minimum": 0, "maximum": 4294967295 } } },
                { "type": "object", "required": ["Binary"], "properties": { "Binary": { "type": "array", "items": { "type": "integer", "minimum": 0, "maximum": 255 } } } }
              ]
            }
          }
        }
        """;

    private const string AssertionSchemaJson = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#",
          "type": "object",
          "properties": {
            "$schema": { "type": "string" },
            "resources": { "type": "array" }
          }
        }
        """;

    [Fact]
    public void SingleResourceStdoutUnitWithoutContextCompilesCleanlyWithRoslyn()
    {
        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Microsoft.Windows/FirewallRuleList",
                    SchemaJson = FirewallSchemaJson
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = null,
                FriendAssembly = false
            });

        Assert.DoesNotContain("public sealed partial class", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("protected override JsonElement? GetProperties()", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("internal sealed partial class FirewallRuleListResourceJsonContext : JsonSerializerContext;", result.CombinedCSharp, StringComparison.Ordinal);

        AssertCompilesWithZeroDiagnostics([result.CombinedCSharp], "ExternalSingleResource");
    }

    [Fact]
    public void MultiNamespaceBatchWithPublicContextAndPerTypeFilesCompilesCleanlyWithRoslyn()
    {
        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Microsoft.Windows/FirewallRuleList",
                    SchemaJson = FirewallSchemaJson
                },
                new ResourceSchemaInput
                {
                    ResourceType = "Microsoft.Windows/Registry",
                    SchemaJson = RegistrySchemaJson
                },
                new ResourceSchemaInput
                {
                    ResourceType = "Microsoft.DSC/Assertion",
                    SchemaJson = AssertionSchemaJson
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = "GeneratedDscContext",
                Layout = OutputLayout.PerType,
                FriendAssembly = false
            });

        Assert.Contains(result.Files, static f => f.RelativePath == "GeneratedDscContext.cs");
        Assert.DoesNotContain(result.Files, static f => f.RelativePath.EndsWith("JsonContext.cs", StringComparison.Ordinal) && f.RelativePath != "GeneratedDscContext.cs");
        Assert.Contains("public sealed partial class GeneratedDscContext : JsonSerializerContext;", result.CombinedCSharp, StringComparison.Ordinal);

        AssertCompilesWithZeroDiagnostics(result.Files.Select(static f => f.Content).ToArray(), "ExternalPerTypeBatch");
        AssertCompilesWithZeroDiagnostics([result.CombinedCSharp], "ExternalCombinedBatch");
    }

    [Fact]
    public void PerResourceLayoutWithFriendAssemblyUsesProtectedInternalOverride()
    {
        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Microsoft.Windows/Registry",
                    SchemaJson = RegistrySchemaJson
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "Shmuelie.Dsc.Resources",
                ContextName = null,
                Layout = OutputLayout.PerResource,
                FriendAssembly = true
            });

        GeneratedFile single = Assert.Single(result.Files);
        Assert.Equal("Windows/RegistryResource.cs", single.RelativePath);
        Assert.Contains("protected internal override JsonElement? GetProperties()", single.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void EnumAndNullableUnionVariantsAndJsonElementCollectionsCompileAndRoundTrip()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "properties": {
                "nullableElements": {
                  "type": "array",
                  "items": {
                    "anyOf": [
                      {},
                      { "type": "null" }
                    ]
                  }
                },
                "nullableDict": {
                  "type": "object",
                  "additionalProperties": {
                    "anyOf": [
                      {},
                      { "type": "null" }
                    ]
                  }
                },
                "nestedArrayDict": {
                  "type": "object",
                  "additionalProperties": {
                    "type": "array",
                    "items": {}
                  }
                },
                "actionChoice": {
                  "oneOf": [
                    { "const": "None" },
                    {
                      "type": "object",
                      "required": ["EnumMode"],
                      "properties": {
                        "EnumMode": { "type": "string", "enum": ["Fast", "Safe"] }
                      }
                    },
                    {
                      "type": "object",
                      "required": ["NullableEnumMode"],
                      "properties": {
                        "NullableEnumMode": {
                          "anyOf": [
                            { "type": "string", "enum": ["Auto", "Manual"] },
                            { "type": "null" }
                          ]
                        }
                      }
                    },
                    {
                      "type": "object",
                      "required": ["NullableText"],
                      "properties": {
                        "NullableText": { "type": ["string", "null"] }
                      }
                    }
                  ]
                }
              }
            }
            """;

        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Example/ComplexUnion",
                    SchemaJson = schema
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = "ComplexUnionJsonContext",
                Layout = OutputLayout.PerType,
                FriendAssembly = false
            });

        Assert.Contains("DscEquality.NullableJsonSequenceEquals", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("DscEquality.NullableJsonDictionaryEquals", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("DscEquality.JsonSequenceDictionaryEquals(NestedArrayDict", result.CombinedCSharp, StringComparison.Ordinal);

        byte[] assemblyBytes = AssertCompilesWithZeroDiagnostics(
            result.Files.Select(static f => f.Content).ToArray(),
            "ComplexUnionAssembly");

        Assembly compiled = Assembly.Load(assemblyBytes);
        Type? resourceType = compiled.GetType("ExternalConsumer.Dsc.Example.ComplexUnionResource");
        Type? contextType = compiled.GetType("ExternalConsumer.Dsc.ComplexUnionJsonContext");
        Assert.NotNull(resourceType);
        Assert.NotNull(contextType);

        object? defaultContext = contextType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        Assert.NotNull(defaultContext);
        JsonSerializerOptions options = new()
        {
            TypeInfoResolver = (System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver)defaultContext
        };

        const string payloadJson = """
            {
              "type": "Example/ComplexUnion",
              "name": "test",
              "properties": {
                "nullableElements": [null, { "k": 1 }],
                "nullableDict": { "empty": null, "data": { "v": 2 } },
                "nestedArrayDict": { "items": [1, 2] },
                "actionChoice": { "NullableText": null }
              }
            }
            """;

        object? parsed = JsonSerializer.Deserialize(payloadJson, resourceType, options);
        Assert.NotNull(parsed);
        string reserialized = JsonSerializer.Serialize(parsed, resourceType, options);
        using JsonDocument reparsedDoc = JsonDocument.Parse(reserialized);
        JsonElement propsEl = reparsedDoc.RootElement.GetProperty("properties");
        Assert.Equal(JsonValueKind.Null, propsEl.GetProperty("actionChoice").GetProperty("NullableText").ValueKind);
        Assert.Equal(JsonValueKind.Null, propsEl.GetProperty("nullableElements")[0].ValueKind);
        Assert.Equal(JsonValueKind.Null, propsEl.GetProperty("nullableDict").GetProperty("empty").ValueKind);

        const string enumPayloadJson = """
            {
              "type": "Example/ComplexUnion",
              "name": "enum-test",
              "properties": {
                "actionChoice": { "EnumMode": "Fast" }
              }
            }
            """;
        object? enumParsed = JsonSerializer.Deserialize(enumPayloadJson, resourceType, options);
        Assert.NotNull(enumParsed);
        string enumReserialized = JsonSerializer.Serialize(enumParsed, resourceType, options);
        Assert.Contains("\"EnumMode\":\"Fast\"", enumReserialized, StringComparison.Ordinal);

        const string nullableEnumPayloadJson = """
            {
              "type": "Example/ComplexUnion",
              "name": "null-enum-test",
              "properties": {
                "actionChoice": { "NullableEnumMode": null }
              }
            }
            """;
        object? nullEnumParsed = JsonSerializer.Deserialize(nullableEnumPayloadJson, resourceType, options);
        Assert.NotNull(nullEnumParsed);
        string nullEnumReserialized = JsonSerializer.Serialize(nullEnumParsed, resourceType, options);
        Assert.Contains("\"NullableEnumMode\":null", nullEnumReserialized, StringComparison.Ordinal);

        const string nonNullEnumPayloadJson = """
            {
              "type": "Example/ComplexUnion",
              "name": "nonnull-enum-test",
              "properties": {
                "actionChoice": { "NullableEnumMode": "Auto" }
              }
            }
            """;
        object? nonNullEnumParsed = JsonSerializer.Deserialize(nonNullEnumPayloadJson, resourceType, options);
        Assert.NotNull(nonNullEnumParsed);
        string nonNullEnumReserialized = JsonSerializer.Serialize(nonNullEnumParsed, resourceType, options);
        Assert.Contains("\"NullableEnumMode\":\"Auto\"", nonNullEnumReserialized, StringComparison.Ordinal);

        object? parsedAgain = JsonSerializer.Deserialize(reserialized, resourceType, options);
        Assert.Equal(parsed, parsedAgain);
        Assert.Equal(parsed.GetHashCode(), parsedAgain!.GetHashCode());
    }

    [Fact]
    public void CompositeUnionPayloadsAndNullableNestedCollectionsQualifyTypesAndCompileWithZeroWarnings()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "properties": {
                "nullableInnerArrays": {
                  "type": "array",
                  "items": {
                    "anyOf": [
                      {
                        "type": "array",
                        "items": { "$ref": "#/$defs/itemRecord" }
                      },
                      { "type": "null" }
                    ]
                  }
                },
                "nullableJsonInnerArrays": {
                  "type": "array",
                  "items": {
                    "type": ["array", "null"],
                    "items": {}
                  }
                },
                "recordListByKey": {
                  "type": "object",
                  "additionalProperties": {
                    "type": "array",
                    "items": { "$ref": "#/$defs/itemRecord" }
                  }
                },
                "compositeUnion": {
                  "oneOf": [
                    { "const": "Empty" },
                    {
                      "type": "object",
                      "required": ["Items"],
                      "properties": {
                        "Items": {
                          "type": "array",
                          "items": { "$ref": "#/$defs/itemRecord" }
                        }
                      }
                    },
                    {
                      "type": "object",
                      "required": ["Map"],
                      "properties": {
                        "Map": {
                          "type": "object",
                          "additionalProperties": { "$ref": "#/$defs/itemRecord" }
                        }
                      }
                    }
                  ]
                }
              },
              "$defs": {
                "itemRecord": {
                  "type": "object",
                  "required": ["id"],
                  "properties": {
                    "id": { "type": "string" }
                  }
                }
              }
            }
            """;

        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Example/NestedComposite",
                    SchemaJson = schema
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = "NestedCompositeJsonContext",
                Layout = OutputLayout.PerType,
                FriendAssembly = false
            });

        GeneratedFile contextFile = Assert.Single(result.Files, static f => f.RelativePath == "NestedCompositeJsonContext.cs");
        Assert.Contains(
            "[JsonSerializable(typeof(IReadOnlyList<ExternalConsumer.Dsc.Example.ItemRecord>))]",
            contextFile.Content,
            StringComparison.Ordinal);
        Assert.Contains(
            "[JsonSerializable(typeof(IReadOnlyList<IReadOnlyList<ExternalConsumer.Dsc.Example.ItemRecord>>))]",
            contextFile.Content,
            StringComparison.Ordinal);
        Assert.Contains(
            "[JsonSerializable(typeof(IReadOnlyDictionary<string, ExternalConsumer.Dsc.Example.ItemRecord>))]",
            contextFile.Content,
            StringComparison.Ordinal);
        Assert.Contains(
            "[JsonSerializable(typeof(IReadOnlyDictionary<string, IReadOnlyList<ExternalConsumer.Dsc.Example.ItemRecord>>))]",
            contextFile.Content,
            StringComparison.Ordinal);

        byte[] assemblyBytes = AssertCompilesWithZeroDiagnostics(
            result.Files.Select(static f => f.Content).ToArray(),
            "NestedCompositeAssembly");

        Assembly compiled = Assembly.Load(assemblyBytes);
        Type? resourceType = compiled.GetType("ExternalConsumer.Dsc.Example.NestedCompositeResource");
        Type? contextType = compiled.GetType("ExternalConsumer.Dsc.NestedCompositeJsonContext");
        Assert.NotNull(resourceType);
        Assert.NotNull(contextType);

        object? defaultContext = contextType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        Assert.NotNull(defaultContext);
        JsonSerializerOptions options = new()
        {
            TypeInfoResolver = (System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver)defaultContext
        };

        const string payloadJson = """
            {
              "type": "Example/NestedComposite",
              "name": "nested",
              "properties": {
                "nullableInnerArrays": [null, [{ "id": "a" }]],
                "nullableJsonInnerArrays": [null, [{ "k": 1 }]],
                "recordListByKey": { "g1": [{ "id": "b" }] },
                "compositeUnion": { "Items": [{ "id": "u1" }] }
              }
            }
            """;

        object? parsedA = JsonSerializer.Deserialize(payloadJson, resourceType, options);
        Assert.NotNull(parsedA);
        string reserialized = JsonSerializer.Serialize(parsedA, resourceType, options);
        object? parsedB = JsonSerializer.Deserialize(reserialized, resourceType, options);

        Assert.Equal(parsedA, parsedB);
        Assert.Equal(parsedA.GetHashCode(), parsedB!.GetHashCode());
        Assert.Contains("\"Items\":[{\"id\":\"u1\"}]", reserialized, StringComparison.Ordinal);

        const string mapUnionJson = """
            {
              "type": "Example/NestedComposite",
              "name": "map-union",
              "properties": {
                "compositeUnion": { "Map": { "first": { "id": "m1" } } }
              }
            }
            """;
        object? mapParsed = JsonSerializer.Deserialize(mapUnionJson, resourceType, options);
        Assert.NotNull(mapParsed);
        string mapReserialized = JsonSerializer.Serialize(mapParsed, resourceType, options);
        Assert.Contains("\"Map\":{\"first\":{\"id\":\"m1\"}}", mapReserialized, StringComparison.Ordinal);
    }

    [Fact]
    public void RequiredNullablePropertiesRejectMissingKeysAndPreserveExplicitNulls()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["note", "count"],
              "properties": {
                "note": { "type": ["string", "null"] },
                "count": { "type": ["integer", "null"] },
                "optionalNote": { "type": ["string", "null"] }
              }
            }
            """;

        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Example/RequiredNullable",
                    SchemaJson = schema
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = "RequiredNullableJsonContext",
                Layout = OutputLayout.PerType,
                FriendAssembly = false
            });

        GeneratedFile propsFile = Assert.Single(result.Files, static f => f.RelativePath == "Example/RequiredNullableProperties.cs");
        Assert.Contains("public required string? Note { get; init; }", propsFile.Content, StringComparison.Ordinal);
        Assert.Contains("public required int? Count { get; init; }", propsFile.Content, StringComparison.Ordinal);
        Assert.Contains("[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]\r\n    public string? OptionalNote { get; init; }", propsFile.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]\r\n    public required", propsFile.Content, StringComparison.Ordinal);

        byte[] assemblyBytes = AssertCompilesWithZeroDiagnostics(
            result.Files.Select(static f => f.Content).ToArray(),
            "RequiredNullableAssembly");

        Assembly compiled = Assembly.Load(assemblyBytes);
        Type? propsType = compiled.GetType("ExternalConsumer.Dsc.Example.RequiredNullableProperties");
        Type? contextType = compiled.GetType("ExternalConsumer.Dsc.RequiredNullableJsonContext");
        Assert.NotNull(propsType);
        Assert.NotNull(contextType);

        object? defaultContext = contextType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        Assert.NotNull(defaultContext);
        JsonSerializerOptions options = new()
        {
            TypeInfoResolver = (System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver)defaultContext
        };

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("{}", propsType, options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("""{"note":null}""", propsType, options));

        object? parsed = JsonSerializer.Deserialize("""{"note":null,"count":null}""", propsType, options);
        Assert.NotNull(parsed);
        string reserialized = JsonSerializer.Serialize(parsed, propsType, options);
        Assert.Equal("""{"note":null,"count":null}""", reserialized);
    }

    [Fact]
    public void RecursiveDirectoryTreeDictionaryAndArraySchemasCompileAndRoundTrip()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "properties": {
                "tree": { "$ref": "#/$defs/dirNode" },
                "nested": { "$ref": "#/$defs/nestedList" }
              },
              "$defs": {
                "dirNode": {
                  "type": "object",
                  "additionalProperties": { "$ref": "#/$defs/dirNode" }
                },
                "nestedList": {
                  "type": "array",
                  "items": { "$ref": "#/$defs/nestedList" }
                }
              }
            }
            """;

        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Example/DirTree",
                    SchemaJson = schema
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = "DirTreeJsonContext",
                Layout = OutputLayout.PerType,
                FriendAssembly = false
            });

        byte[] assemblyBytes = AssertCompilesWithZeroDiagnostics(
            result.Files.Select(static f => f.Content).ToArray(),
            "DirTreeAssembly");

        Assembly compiled = Assembly.Load(assemblyBytes);
        Type? resourceType = compiled.GetType("ExternalConsumer.Dsc.Example.DirTreeResource");
        Type? contextType = compiled.GetType("ExternalConsumer.Dsc.DirTreeJsonContext");
        Assert.NotNull(resourceType);
        Assert.NotNull(contextType);

        object? defaultContext = contextType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        Assert.NotNull(defaultContext);
        JsonSerializerOptions options = new()
        {
            TypeInfoResolver = (System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver)defaultContext
        };

        const string json = """
            {
              "type": "Example/DirTree",
              "name": "root",
              "properties": {
                "tree": { "src": { "libs": {} } },
                "nested": [[1, [2]]]
              }
            }
            """;

        object? parsedA = JsonSerializer.Deserialize(json, resourceType, options);
        Assert.NotNull(parsedA);
        string reserialized = JsonSerializer.Serialize(parsedA, resourceType, options);
        object? parsedB = JsonSerializer.Deserialize(reserialized, resourceType, options);

        Assert.Equal(parsedA, parsedB);
        Assert.Equal(parsedA.GetHashCode(), parsedB!.GetHashCode());
        Assert.Contains("\"src\":{\"libs\":{}}", reserialized, StringComparison.Ordinal);
    }

    [Fact]
    public void RootMapMixedAdditionalPropertiesAndDictionariesOfNullableListsRoundTripWithStructuralEquality()
    {
        const string rootMapSchema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "additionalProperties": { "type": "string" }
            }
            """;

        const string mixedAndNullableListsSchema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["id"],
              "properties": {
                "id": { "type": "string" },
                "nullableStringListsByKey": {
                  "type": "object",
                  "additionalProperties": {
                    "type": ["array", "null"],
                    "items": { "type": "string" }
                  }
                },
                "nullableJsonListsByKey": {
                  "type": "object",
                  "additionalProperties": {
                    "anyOf": [
                      { "type": "array", "items": {} },
                      { "type": "null" }
                    ]
                  }
                }
              },
              "additionalProperties": { "type": "string" }
            }
            """;

        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Example/RootMap",
                    SchemaJson = rootMapSchema
                },
                new ResourceSchemaInput
                {
                    ResourceType = "Example/MixedDynamic",
                    SchemaJson = mixedAndNullableListsSchema
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = "DynamicMapJsonContext",
                Layout = OutputLayout.PerType,
                FriendAssembly = false
            });

        byte[] assemblyBytes = AssertCompilesWithZeroDiagnostics(
            result.Files.Select(static f => f.Content).ToArray(),
            "DynamicMapAssembly");

        Assembly compiled = Assembly.Load(assemblyBytes);
        Type? rootMapType = compiled.GetType("ExternalConsumer.Dsc.Example.RootMapResource");
        Type? mixedType = compiled.GetType("ExternalConsumer.Dsc.Example.MixedDynamicResource");
        Type? contextType = compiled.GetType("ExternalConsumer.Dsc.DynamicMapJsonContext");
        Assert.NotNull(rootMapType);
        Assert.NotNull(mixedType);
        Assert.NotNull(contextType);

        object? defaultContext = contextType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        Assert.NotNull(defaultContext);
        JsonSerializerOptions options = new()
        {
            TypeInfoResolver = (System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver)defaultContext
        };

        const string rootMapJson = """
            {
              "type": "Example/RootMap",
              "name": "env",
              "properties": {
                "KEY_A": "val1",
                "KEY_B": "val2"
              }
            }
            """;
        object? rootMapA = JsonSerializer.Deserialize(rootMapJson, rootMapType, options);
        Assert.NotNull(rootMapA);
        string rootMapReserialized = JsonSerializer.Serialize(rootMapA, rootMapType, options);
        Assert.Contains("\"KEY_A\":\"val1\"", rootMapReserialized, StringComparison.Ordinal);
        Assert.Contains("\"KEY_B\":\"val2\"", rootMapReserialized, StringComparison.Ordinal);
        object? rootMapB = JsonSerializer.Deserialize(rootMapReserialized, rootMapType, options);
        Assert.Equal(rootMapA, rootMapB);
        Assert.Equal(rootMapA.GetHashCode(), rootMapB!.GetHashCode());

        const string mixedJson = """
            {
              "type": "Example/MixedDynamic",
              "name": "mixed",
              "properties": {
                "id": "svc-1",
                "nullableStringListsByKey": { "none": null, "tags": ["x", "y"] },
                "nullableJsonListsByKey": { "none": null, "raw": [{ "n": 1 }] },
                "extraKey": "preserved"
              }
            }
            """;
        object? mixedA = JsonSerializer.Deserialize(mixedJson, mixedType, options);
        Assert.NotNull(mixedA);
        string mixedReserialized = JsonSerializer.Serialize(mixedA, mixedType, options);
        Assert.Contains("\"extraKey\":\"preserved\"", mixedReserialized, StringComparison.Ordinal);
        object? mixedB = JsonSerializer.Deserialize(mixedReserialized, mixedType, options);
        Assert.Equal(mixedA, mixedB);
        Assert.Equal(mixedA.GetHashCode(), mixedB!.GetHashCode());
    }

    [Fact]
    public void MultiBranchNullableUnionEnumsAndTaggedObjectsCompileAndRoundTripNulls()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["mode", "choice", "modes"],
              "properties": {
                "mode": { "$ref": "#/$defs/nullableMode" },
                "choice": { "$ref": "#/$defs/nullableChoice" },
                "modes": {
                  "type": "array",
                  "items": { "$ref": "#/$defs/nullableMode" }
                }
              },
              "$defs": {
                "nullableMode": {
                  "oneOf": [
                    { "const": "Fast" },
                    { "const": "Safe" },
                    { "type": "null" }
                  ]
                },
                "nullableChoice": {
                  "oneOf": [
                    { "const": "None" },
                    {
                      "type": "object",
                      "required": ["Text"],
                      "properties": { "Text": { "type": "string" } }
                    },
                    { "type": "null" }
                  ]
                }
              }
            }
            """;

        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Example/NullableUnion",
                    SchemaJson = schema
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "ExternalConsumer.Dsc",
                ContextName = "NullableUnionJsonContext",
                Layout = OutputLayout.PerType,
                FriendAssembly = false
            });

        byte[] assemblyBytes = AssertCompilesWithZeroDiagnostics(
            result.Files.Select(static f => f.Content).ToArray(),
            "NullableUnionAssembly");

        Assembly compiled = Assembly.Load(assemblyBytes);
        Type? propsType = compiled.GetType("ExternalConsumer.Dsc.Example.NullableUnionProperties");
        Type? contextType = compiled.GetType("ExternalConsumer.Dsc.NullableUnionJsonContext");
        Assert.NotNull(propsType);
        Assert.NotNull(contextType);

        object? defaultContext = contextType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        Assert.NotNull(defaultContext);
        JsonSerializerOptions options = new()
        {
            TypeInfoResolver = (System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver)defaultContext
        };

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("{}", propsType, options));

        const string nullPayload = """{"mode":null,"choice":null,"modes":[null,"Fast"]}""";
        object? parsedA = JsonSerializer.Deserialize(nullPayload, propsType, options);
        Assert.NotNull(parsedA);
        string reserialized = JsonSerializer.Serialize(parsedA, propsType, options);
        Assert.Equal(nullPayload, reserialized);

        object? parsedB = JsonSerializer.Deserialize(reserialized, propsType, options);
        Assert.Equal(parsedA, parsedB);
        Assert.Equal(parsedA.GetHashCode(), parsedB!.GetHashCode());

        const string nonNullPayload = """{"mode":"Safe","choice":{"Text":"ok"},"modes":["Fast",null]}""";
        object? parsedNonNull = JsonSerializer.Deserialize(nonNullPayload, propsType, options);
        Assert.NotNull(parsedNonNull);
        Assert.Equal(nonNullPayload, JsonSerializer.Serialize(parsedNonNull, propsType, options));
    }

    internal static byte[] AssertCompilesWithZeroDiagnostics(IReadOnlyList<string> sources, string assemblyName)
    {
        CSharpParseOptions parseOptions = new(LanguageVersion.Preview);
        SyntaxTree[] trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions))
            .ToArray();

        List<MetadataReference> references = [];
        string? tpa = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        Assert.False(string.IsNullOrEmpty(tpa));

        foreach (string path in tpa.Split(Path.PathSeparator))
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        Assembly dscJsonAssembly = typeof(DscConfigurationResourceBase).Assembly;
        if (!references.Any(r => string.Equals(r.Display, dscJsonAssembly.Location, StringComparison.OrdinalIgnoreCase)))
        {
            references.Add(MetadataReference.CreateFromFile(dscJsonAssembly.Location));
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        ISourceGenerator[] stjGenerators = LoadSystemTextJsonSourceGenerators();
        Assert.NotEmpty(stjGenerators);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(stjGenerators, parseOptions: parseOptions);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation updatedCompilation, out _);

        Diagnostic[] diagnostics = updatedCompilation.GetDiagnostics()
            .Where(static d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .ToArray();

        if (diagnostics.Length > 0)
        {
            string formatted = string.Join(Environment.NewLine, diagnostics.Select(static d => d.ToString()));
            Assert.Fail($"Compilation produced diagnostics:{Environment.NewLine}{formatted}");
        }

        using MemoryStream peStream = new();
        Microsoft.CodeAnalysis.Emit.EmitResult emitResult = updatedCompilation.Emit(peStream);
        Assert.True(emitResult.Success, string.Join(Environment.NewLine, emitResult.Diagnostics.Select(static d => d.ToString())));
        return peStream.ToArray();
    }

    private static ISourceGenerator[] LoadSystemTextJsonSourceGenerators()
    {
        string? dotnetRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(typeof(object).Assembly.Location))));
        if (string.IsNullOrEmpty(dotnetRoot))
        {
            return [];
        }

        string refRoot = Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref");
        if (!Directory.Exists(refRoot))
        {
            return [];
        }

        string? analyzerPath = Directory.EnumerateDirectories(refRoot, "10.*")
            .OrderByDescending(static p => p, StringComparer.OrdinalIgnoreCase)
            .Select(p => Path.Combine(p, "analyzers", "dotnet", "cs", "System.Text.Json.SourceGeneration.dll"))
            .FirstOrDefault(File.Exists);

        if (analyzerPath is null)
        {
            return [];
        }

        Assembly analyzerAssembly = Assembly.LoadFrom(analyzerPath);
        List<ISourceGenerator> generators = [];
        foreach (Type type in analyzerAssembly.GetTypes())
        {
            if (typeof(IIncrementalGenerator).IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface)
            {
                if (Activator.CreateInstance(type) is IIncrementalGenerator incremental)
                {
                    generators.Add(incremental.AsSourceGenerator());
                }
            }
            else if (typeof(ISourceGenerator).IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface)
            {
                if (Activator.CreateInstance(type) is ISourceGenerator sg)
                {
                    generators.Add(sg);
                }
            }
        }

        return [.. generators];
    }
}