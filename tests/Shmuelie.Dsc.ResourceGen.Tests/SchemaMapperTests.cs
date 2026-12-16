using Shmuelie.Dsc.ResourceGen.Models;
using Shmuelie.Dsc.ResourceGen.Schema;

namespace Shmuelie.Dsc.ResourceGen.Tests;

public sealed class SchemaMapperTests
{
    [Fact]
    public void MapsPrimitivesBoundsEnumsArraysDictionariesAndRefs()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["name", "port", "tags"],
              "properties": {
                "name": { "type": "string", "description": "Rule name" },
                "port": { "type": "integer", "minimum": 0, "maximum": 4294967295 },
                "largeCount": { "type": "integer", "format": "uint64" },
                "enabled": { "type": ["boolean", "null"] },
                "mode": { "$ref": "#/$defs/modeKind" },
                "tags": { "type": "array", "items": { "type": "string" } },
                "bytes": { "type": "array", "items": { "type": "integer", "minimum": 0, "maximum": 255 } },
                "labels": {
                  "type": "object",
                  "additionalProperties": { "type": "string" }
                },
                "event": { "type": "string" }
              },
              "$defs": {
                "modeKind": {
                  "type": "string",
                  "enum": ["fast-mode", "32", "Default"]
                }
              }
            }
            """;

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Sample.Dsc" });
        ResourcePlan plan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Microsoft.Windows/SampleRule",
            SchemaJson = schema
        });

        Assert.Equal("Sample.Dsc.Windows", plan.Namespace);
        Assert.Equal("SampleRuleResource", plan.ResourceRecord.Name);
        Assert.Equal("Microsoft.Windows/SampleRule", plan.ResourceRecord.ResourceTypeConstant);
        Assert.Equal("SampleRuleProperties", plan.ResourceRecord.PropertiesRecordName);

        RecordModel props = Assert.Single(plan.Records);
        Assert.Equal("SampleRuleProperties", props.Name);

        PropertyModel nameProp = props.Properties.Single(static p => p.JsonName == "name");
        Assert.True(nameProp.IsRequired);
        Assert.False(nameProp.IsNullable);
        Assert.Equal("string", nameProp.Type.CSharpTypeName);

        PropertyModel portProp = props.Properties.Single(static p => p.JsonName == "port");
        Assert.True(portProp.IsRequired);
        Assert.Equal("uint", portProp.Type.CSharpTypeName);

        PropertyModel largeProp = props.Properties.Single(static p => p.JsonName == "largeCount");
        Assert.False(largeProp.IsRequired);
        Assert.True(largeProp.IsNullable);
        Assert.Equal("ulong", largeProp.Type.CSharpTypeName);

        PropertyModel enabledProp = props.Properties.Single(static p => p.JsonName == "enabled");
        Assert.True(enabledProp.IsNullable);
        Assert.Equal("bool", enabledProp.Type.CSharpTypeName);

        PropertyModel modeProp = props.Properties.Single(static p => p.JsonName == "mode");
        Assert.Equal("ModeKind", modeProp.Type.CSharpTypeName);

        PropertyModel tagsProp = props.Properties.Single(static p => p.JsonName == "tags");
        Assert.Equal("IReadOnlyList<string>", tagsProp.Type.CSharpTypeName);

        PropertyModel bytesProp = props.Properties.Single(static p => p.JsonName == "bytes");
        Assert.Equal("IReadOnlyList<byte>", bytesProp.Type.CSharpTypeName);

        PropertyModel labelsProp = props.Properties.Single(static p => p.JsonName == "labels");
        Assert.Equal("IReadOnlyDictionary<string, string>", labelsProp.Type.CSharpTypeName);

        PropertyModel keywordProp = props.Properties.Single(static p => p.JsonName == "event");
        Assert.Equal("Event", keywordProp.CSharpName);
        Assert.Equal("@event", NamingHelper.ToCamelCaseIdentifier("event"));

        EnumModel modeEnum = Assert.Single(plan.Enums);
        Assert.Equal("ModeKind", modeEnum.Name);
        Assert.Equal(["FastMode", "Value32", "Default"], modeEnum.Members.Select(static m => m.CSharpName).ToArray());
        Assert.Equal(["fast-mode", "32", "Default"], modeEnum.Members.Select(static m => m.JsonName).ToArray());
    }

    [Fact]
    public void MapsOneOfUnionWithStringLiteralAndTaggedObjectVariants()
    {
        const string registrySchema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["keyPath"],
              "properties": {
                "keyPath": { "type": "string" },
                "valueData": {
                  "oneOf": [
                    { "const": "None" },
                    {
                      "type": "object",
                      "required": ["String"],
                      "properties": { "String": { "type": "string" } }
                    },
                    {
                      "type": "object",
                      "required": ["DWord"],
                      "properties": { "DWord": { "type": "integer", "minimum": 0, "maximum": 4294967295 } }
                    },
                    {
                      "type": "object",
                      "required": ["Binary"],
                      "properties": {
                        "Binary": {
                          "type": "array",
                          "items": { "type": "integer", "minimum": 0, "maximum": 255 }
                        }
                      }
                    }
                  ]
                }
              }
            }
            """;

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Contoso.Dsc" });
        ResourcePlan plan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Microsoft.Windows/Registry",
            SchemaJson = registrySchema
        });

        UnionModel union = Assert.Single(plan.Unions);
        Assert.Equal("RegistryValueData", union.Name);
        Assert.Equal("RegistryValueDataJsonConverter", union.ConverterName);
        Assert.Equal(4, union.Variants.Count);
        Assert.Equal(UnionVariantKind.StringLiteral, union.Variants[0].Kind);
        Assert.Equal("None", union.Variants[0].JsonKeyOrLiteral);
        Assert.Equal("uint", union.Variants[2].PayloadType!.CSharpTypeName);
        Assert.Equal("IReadOnlyList<byte>", union.Variants[3].PayloadType!.CSharpTypeName);
        Assert.Contains("IReadOnlyList<byte>", plan.SerializableTypes);
    }

    [Fact]
    public void MapsAllOfNestedConfigurationDocumentAndCircularRefGracefully()
    {
        const string assertionSchema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "allOf": [
                {
                  "type": "object",
                  "properties": {
                    "$schema": { "type": "string" },
                    "resources": { "type": "array" }
                  }
                }
              ]
            }
            """;

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Contoso.Dsc" });
        ResourcePlan assertionPlan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Microsoft.DSC/Assertion",
            SchemaJson = assertionSchema
        });

        Assert.True(assertionPlan.ResourceRecord.HasNestedResources);
        Assert.Equal("DscConfigurationDocument", assertionPlan.ResourceRecord.PropertiesRecordName);
        Assert.Empty(assertionPlan.Records);

        const string cycleSchema = """
            {
              "type": "object",
              "properties": {
                "loop": { "$ref": "#/$defs/a" }
              },
              "$defs": {
                "a": { "$ref": "#/$defs/b" },
                "b": { "$ref": "#/$defs/a" }
              }
            }
            """;

        ResourcePlan cyclePlan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Example/Cycle",
            SchemaJson = cycleSchema
        });

        PropertyModel loopProp = Assert.Single(cyclePlan.Records).Properties.Single();
        Assert.Equal("JsonElement", loopProp.Type.CSharpTypeName);
        Assert.NotEmpty(cyclePlan.Warnings);
    }

    [Fact]
    public void SupportsOpenAdditionalPropertiesAndNullableAnyOf()
    {
        const string schema = """
            {
              "type": "object",
              "additionalProperties": true,
              "properties": {
                "note": {
                  "anyOf": [
                    { "type": "string" },
                    { "type": "null" }
                  ]
                },
                "raw": {}
              }
            }
            """;

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Contoso.Dsc" });
        ResourcePlan plan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Example/Flexible",
            SchemaJson = schema
        });

        RecordModel props = Assert.Single(plan.Records);
        PropertyModel note = props.Properties.Single(static p => p.JsonName == "note");
        Assert.Equal("string", note.Type.CSharpTypeName);
        Assert.True(note.IsNullable);

        PropertyModel raw = props.Properties.Single(static p => p.JsonName == "raw");
        Assert.Equal("JsonElement", raw.Type.CSharpTypeName);

        PropertyModel ext = props.Properties.Single(static p => p.IsExtensionData);
        Assert.Equal("Dictionary<string, JsonElement>", ext.Type.CSharpTypeName);
    }

    [Fact]
    public void DefCachePreservesNullabilityAcrossRepeatedAndRecursiveRefs()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["reqTypeArrayA", "reqTypeArrayB", "nonNullDirect"],
              "properties": {
                "firstAnyOf": { "$ref": "#/$defs/nullableObj" },
                "secondAnyOf": { "$ref": "#/$defs/nullableObj" },
                "reqTypeArrayA": { "$ref": "#/$defs/nullableTypeArrayObj" },
                "reqTypeArrayB": { "$ref": "#/$defs/nullableTypeArrayObj" },
                "nonNullDirect": { "$ref": "#/$defs/strictObj" },
                "wrappedNullable": { "anyOf": [{ "$ref": "#/$defs/strictObj" }, { "type": "null" }] },
                "tree": { "$ref": "#/$defs/nullableNode" }
              },
              "$defs": {
                "nullableObj": {
                  "anyOf": [
                    {
                      "type": "object",
                      "properties": { "name": { "type": "string" } }
                    },
                    { "type": "null" }
                  ]
                },
                "nullableTypeArrayObj": {
                  "type": ["object", "null"],
                  "properties": { "count": { "type": "integer" } }
                },
                "strictObj": {
                  "type": "object",
                  "required": ["id"],
                  "properties": { "id": { "type": "string" } }
                },
                "nullableNode": {
                  "anyOf": [
                    {
                      "type": "object",
                      "properties": {
                        "next": { "$ref": "#/$defs/nullableNode" }
                      }
                    },
                    { "type": "null" }
                  ]
                }
              }
            }
            """;

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Contoso.Dsc" });
        ResourcePlan plan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Example/NullableRefs",
            SchemaJson = schema
        });

        RecordModel rootProps = plan.Records.Single(static r => r.Name == "NullableRefsProperties");

        PropertyModel firstAnyOf = rootProps.Properties.Single(static p => p.JsonName == "firstAnyOf");
        PropertyModel secondAnyOf = rootProps.Properties.Single(static p => p.JsonName == "secondAnyOf");
        Assert.True(firstAnyOf.IsNullable);
        Assert.True(secondAnyOf.IsNullable);
        Assert.Equal(firstAnyOf.Type.CSharpTypeName, secondAnyOf.Type.CSharpTypeName);

        PropertyModel reqA = rootProps.Properties.Single(static p => p.JsonName == "reqTypeArrayA");
        PropertyModel reqB = rootProps.Properties.Single(static p => p.JsonName == "reqTypeArrayB");
        Assert.True(reqA.IsNullable);
        Assert.True(reqA.IsRequired);
        Assert.True(reqB.IsNullable);
        Assert.True(reqB.IsRequired);

        PropertyModel nonNullDirect = rootProps.Properties.Single(static p => p.JsonName == "nonNullDirect");
        PropertyModel wrappedNullable = rootProps.Properties.Single(static p => p.JsonName == "wrappedNullable");
        Assert.False(nonNullDirect.IsNullable);
        Assert.True(nonNullDirect.IsRequired);
        Assert.True(wrappedNullable.IsNullable);
        Assert.False(wrappedNullable.IsRequired);

        RecordModel nodeRecord = plan.Records.Single(static r => r.Name == "NullableNode");
        PropertyModel nextProp = nodeRecord.Properties.Single(static p => p.JsonName == "next");
        Assert.True(nextProp.IsNullable);
        Assert.Equal("NullableNode", nextProp.Type.CSharpTypeName);
    }

    [Fact]
    public void RecursiveDictionariesArraysAndMutualCyclesDoNotStackOverflow()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "properties": {
                "directoryTree": { "$ref": "#/$defs/dirNode" },
                "backupTree": { "$ref": "#/$defs/dirNode" },
                "nestedArray": { "$ref": "#/$defs/recursiveList" },
                "mutual": { "$ref": "#/$defs/dirA" },
                "selfRoot": { "$ref": "#" }
              },
              "$defs": {
                "dirNode": {
                  "type": "object",
                  "additionalProperties": { "$ref": "#/$defs/dirNode" }
                },
                "recursiveList": {
                  "type": "array",
                  "items": { "$ref": "#/$defs/recursiveList" }
                },
                "dirA": {
                  "type": "object",
                  "additionalProperties": { "$ref": "#/$defs/listB" }
                },
                "listB": {
                  "type": "array",
                  "items": { "$ref": "#/$defs/dirA" }
                }
              }
            }
            """;

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Contoso.Dsc" });
        ResourcePlan plan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Example/DirectoryTree",
            SchemaJson = schema
        });

        RecordModel rootProps = Assert.Single(plan.Records);
        Assert.Equal("IReadOnlyDictionary<string, JsonElement>", rootProps.Properties.Single(static p => p.JsonName == "directoryTree").Type.CSharpTypeName);
        Assert.Equal("IReadOnlyDictionary<string, JsonElement>", rootProps.Properties.Single(static p => p.JsonName == "backupTree").Type.CSharpTypeName);
        Assert.Equal("IReadOnlyList<JsonElement>", rootProps.Properties.Single(static p => p.JsonName == "nestedArray").Type.CSharpTypeName);
        Assert.Equal("IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>", rootProps.Properties.Single(static p => p.JsonName == "mutual").Type.CSharpTypeName);
        Assert.Equal("DirectoryTreeProperties", rootProps.Properties.Single(static p => p.JsonName == "selfRoot").Type.CSharpTypeName);
        Assert.Contains(plan.Warnings, static w => w.Contains("#/$defs/dirNode", StringComparison.Ordinal));
        Assert.Contains(plan.Warnings, static w => w.Contains("#/$defs/recursiveList", StringComparison.Ordinal));
        Assert.Contains(plan.Warnings, static w => w.Contains("#/$defs/dirA", StringComparison.Ordinal));
    }

    [Fact]
    public void ObjectValuedAdditionalPropertiesEmitExtensionDataOnRootMapsAndMixedObjects()
    {
        const string rootMapSchema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "additionalProperties": { "type": "string" }
            }
            """;

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Contoso.Dsc" });
        ResourcePlan rootMapPlan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Example/EnvMap",
            SchemaJson = rootMapSchema
        });

        RecordModel rootMapProps = Assert.Single(rootMapPlan.Records);
        PropertyModel rootExt = Assert.Single(rootMapProps.Properties);
        Assert.True(rootExt.IsExtensionData);
        Assert.Equal("Dictionary<string, JsonElement>", rootExt.Type.CSharpTypeName);

        const string mixedSchema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["id"],
              "properties": {
                "id": { "type": "string" },
                "nestedMap": {
                  "type": "object",
                  "additionalProperties": { "type": "integer" }
                }
              },
              "additionalProperties": { "type": "string" }
            }
            """;

        ResourcePlan mixedPlan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Example/MixedProps",
            SchemaJson = mixedSchema
        });

        RecordModel mixedProps = Assert.Single(mixedPlan.Records);
        Assert.Contains(mixedProps.Properties, static p => p.JsonName == "id" && p.IsRequired);
        Assert.Contains(mixedProps.Properties, static p => p.JsonName == "nestedMap" && p.Type.CSharpTypeName == "IReadOnlyDictionary<string, int>");
        Assert.Contains(mixedProps.Properties, static p => p.IsExtensionData && p.Type.CSharpTypeName == "Dictionary<string, JsonElement>");
    }

    [Fact]
    public void MultiBranchNullableUnionsPropagateAndCacheAllowsNull()
    {
        const string schema = """
            {
              "$schema": "http://json-schema.org/draft-07/schema#",
              "type": "object",
              "required": ["modeA", "modeB", "choiceA", "choiceB", "modes"],
              "properties": {
                "modeA": { "$ref": "#/$defs/nullableMode" },
                "modeB": { "$ref": "#/$defs/nullableMode" },
                "choiceA": { "$ref": "#/$defs/nullableChoice" },
                "choiceB": { "$ref": "#/$defs/nullableChoice" },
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

        SchemaMapper mapper = new(new GeneratorOptions { RootNamespace = "Contoso.Dsc" });
        ResourcePlan plan = mapper.Map(new ResourceSchemaInput
        {
            ResourceType = "Example/NullableUnion",
            SchemaJson = schema
        });

        RecordModel props = Assert.Single(plan.Records);

        PropertyModel modeA = props.Properties.Single(static p => p.JsonName == "modeA");
        PropertyModel modeB = props.Properties.Single(static p => p.JsonName == "modeB");
        Assert.True(modeA.IsRequired);
        Assert.True(modeA.IsNullable);
        Assert.True(modeB.IsRequired);
        Assert.True(modeB.IsNullable);
        Assert.Equal("NullableMode", modeA.Type.CSharpTypeName);

        PropertyModel choiceA = props.Properties.Single(static p => p.JsonName == "choiceA");
        PropertyModel choiceB = props.Properties.Single(static p => p.JsonName == "choiceB");
        Assert.True(choiceA.IsRequired);
        Assert.True(choiceA.IsNullable);
        Assert.True(choiceB.IsRequired);
        Assert.True(choiceB.IsNullable);
        Assert.Equal("NullableChoice", choiceA.Type.CSharpTypeName);

        PropertyModel modes = props.Properties.Single(static p => p.JsonName == "modes");
        Assert.Equal("IReadOnlyList<NullableMode?>", modes.Type.CSharpTypeName);
    }
}