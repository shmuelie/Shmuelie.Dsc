using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json.Tests;

public sealed partial class TypedResourceTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            TypedResourceJsonContext.Default,
            DscJsonSerializerContext.Default)
    };

    private static readonly JsonSerializerOptions TypedResultOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            TypedResourceJsonContext.Default,
            DscJsonSerializerContext.Default),
        Converters =
        {
            new DscResultJsonConverter<DscGetResponse<ToolState>>(),
            new DscResultJsonConverter<DscTestResponse<ToolState>>(),
            new DscResultJsonConverter<DscSetResponse<ToolState?>>(),
            new DscResultJsonConverter<DscGetResponse<ToolState>, TypedResourceMetadata>()
        }
    };

    [Fact]
    public void BuiltInGroupAndIncludeResourcesRoundTripAndValidateRequiredType()
    {
        DscGroupResource group = new()
        {
            Name = "common",
            Metadata = new DscMetadata
            {
                MicrosoftDsc = new DscExecutionInformation { Operation = DscOperation.Get }
            },
            Properties = new DscConfigurationDocument
            {
                Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
                Resources =
                [
                    new DscConfigurationResource
                    {
                        Type = "Example/Package",
                        Name = "tool"
                    }.WithProperties(new ToolProperties { Id = "example.tool", Count = 2 }, TypedResourceJsonContext.Default.ToolProperties)
                ]
            }
        };

        DscIncludeResource include = new()
        {
            Name = "nestedInclude",
            Properties = new DscIncludeProperties
            {
                ConfigurationFile = "sub/config.dsc.yaml",
                ParametersFile = "sub/params.yaml"
            }
        };

        Assert.Equal(DscGroupResource.ResourceType, group.Type);
        Assert.Equal(DscIncludeResource.ResourceType, include.Type);

        string groupJson = JsonSerializer.Serialize(group, DscJsonSerializerContext.Default.DscGroupResource);
        DscGroupResource? reparsedGroup = JsonSerializer.Deserialize(groupJson, DscJsonSerializerContext.Default.DscGroupResource);
        Assert.NotNull(reparsedGroup);
        Assert.Equal(DscGroupResource.ResourceType, reparsedGroup.Type);
        Assert.Equal("example.tool", reparsedGroup.Properties!.Resources[0].GetProperties(TypedResourceJsonContext.Default.ToolProperties)!.Id);

        string includeJson = JsonSerializer.Serialize(include, DscJsonSerializerContext.Default.DscIncludeResource);
        DscIncludeResource? reparsedInclude = JsonSerializer.Deserialize(includeJson, DscJsonSerializerContext.Default.DscIncludeResource);
        Assert.NotNull(reparsedInclude);
        Assert.Equal("sub/config.dsc.yaml", reparsedInclude.Properties!.ConfigurationFile);
        Assert.Equal("sub/params.yaml", reparsedInclude.Properties.ParametersFile);
        Assert.Null(reparsedInclude.Properties.ConfigurationContent);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("{}", DscJsonSerializerContext.Default.DscGroupResource));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("{}", DscJsonSerializerContext.Default.DscIncludeResource));
    }

    [Fact]
    public void HeterogeneousResourcesConvertToAndFromStronglyTypedResources()
    {
        DscConfigurationDocument? resolved = JsonSerializer.Deserialize(
            TestInputs.Read("resolved.json"),
            DscJsonSerializerContext.Default.DscConfigurationDocument);

        Assert.NotNull(resolved);
        DscConfigurationResource outer = resolved.Resources[0];
        Assert.Equal(DscGroupResource.ResourceType, outer.Type);

        DscGroupResource typedGroup = outer.ToResource(DscJsonSerializerContext.Default.DscGroupResource);
        Assert.Equal("Outer group", typedGroup.Metadata!.ExtensionData!["description"].GetString());

        DscGroupResource innerGroup = typedGroup.Properties!.Resources[0].ToResource(DscJsonSerializerContext.Default.DscGroupResource);
        DscConfigurationResource leafUntyped = innerGroup.Properties!.Resources[0];

        Assert.True(leafUntyped.TryGetProperties(TypedResourceJsonContext.Default.StringProperties, out StringProperties? rawProps));
        Assert.Equal("example.tool", rawProps!.Id);

        DscResource<StringProperties> genericTyped = leafUntyped.ToResource(TypedResourceJsonContext.Default.DscResourceStringProperties);
        Assert.Equal("example.tool", genericTyped.Properties!.Id);

        DscConfigurationResource backToUntyped = DscConfigurationResource.FromResource(typedGroup, DscJsonSerializerContext.Default.DscGroupResource);
        Assert.Equal(DscGroupResource.ResourceType, backToUntyped.Type);
        Assert.Same(leafUntyped, DscConfigurationResource.FromResource(leafUntyped, DscJsonSerializerContext.Default.DscConfigurationResource));
        Assert.Same(leafUntyped, leafUntyped.ToResource(DscJsonSerializerContext.Default.DscConfigurationResource));
    }

    [Fact]
    public void CustomResourceSubclassAndGenericResourceRoundTripInTypedConfigurationDocument()
    {
        string customSubclassJson = """
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "owner": "senglard" },
              "resources": [
                {
                  "type": "Example/Tool",
                  "name": "tool-a",
                  "metadata": { "description": "Custom resource entry" },
                  "properties": { "id": "Contoso.Tool", "count": 5 }
                }
              ]
            }
            """;

        DscTypedConfigurationDocument<ToolResource, TypedDocumentMetadata>? doc =
            JsonSerializer.Deserialize<DscTypedConfigurationDocument<ToolResource, TypedDocumentMetadata>>(
                customSubclassJson,
                CombinedOptions);

        Assert.NotNull(doc);
        Assert.Equal("senglard", doc.Metadata!.Owner);
        ToolResource tool = Assert.Single(doc.Resources);
        Assert.Equal("Example/Tool", tool.Type);
        Assert.Equal("Custom resource entry", tool.Metadata!.Description);
        Assert.Equal("Contoso.Tool", tool.Properties!.Id);
        Assert.Equal(5, tool.Properties.Count);

        string roundTripped = JsonSerializer.Serialize(doc, CombinedOptions);
        DscTypedConfigurationDocument<ToolResource, TypedDocumentMetadata>? reparsed =
            JsonSerializer.Deserialize<DscTypedConfigurationDocument<ToolResource, TypedDocumentMetadata>>(
                roundTripped,
                CombinedOptions);
        Assert.Equal(5, reparsed!.Resources[0].Properties!.Count);

        DscTypedConfigurationDocument<DscResource<ToolProperties, TypedResourceMetadata>> genericDoc = new()
        {
            Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
            Resources =
            [
                new DscResource<ToolProperties, TypedResourceMetadata>
                {
                    Type = "Example/Tool",
                    Name = "tool-b",
                    Metadata = new TypedResourceMetadata { Description = "Generic wrapper" },
                    Properties = new ToolProperties { Id = "Contoso.Other", Count = 1 }
                }
            ]
        };

        string genericJson = JsonSerializer.Serialize(
            genericDoc,
            TypedResourceJsonContext.Default.DscTypedConfigurationDocumentDscResourceToolPropertiesTypedResourceMetadata);
        DscTypedConfigurationDocument<DscResource<ToolProperties, TypedResourceMetadata>>? genericReparsed =
            JsonSerializer.Deserialize(
                genericJson,
                TypedResourceJsonContext.Default.DscTypedConfigurationDocumentDscResourceToolPropertiesTypedResourceMetadata);
        Assert.Equal("Generic wrapper", genericReparsed!.Resources[0].Metadata!.Description);
        Assert.Equal("Contoso.Other", genericReparsed.Resources[0].Properties!.Id);
    }

    [Fact]
    public void TypedOperationResultsRoundTripAndConvertStatesWithoutReflection()
    {
        string getJson = """
            {
              "results": [
                {
                  "name": "group",
                  "type": "Microsoft.DSC/Group",
                  "metadata": { "description": "Group" },
                  "result": [
                    {
                      "name": "tool",
                      "type": "Example/Tool",
                      "metadata": { "description": "Leaf" },
                      "result": {
                        "actualState": { "id": "example.tool", "installed": true }
                      }
                    }
                  ]
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;

        DscConfigurationResult<DscGetResponse<ToolState>, TypedDocumentMetadata, TypedResourceMetadata>? typedGet =
            JsonSerializer.Deserialize<DscConfigurationResult<DscGetResponse<ToolState>, TypedDocumentMetadata, TypedResourceMetadata>>(
                getJson,
                TypedResultOptions);

        Assert.NotNull(typedGet);
        DscChildResults<DscGetResponse<ToolState>, TypedResourceMetadata> group =
            Assert.IsType<DscChildResults<DscGetResponse<ToolState>, TypedResourceMetadata>>(typedGet.Results[0].Result);
        DscLeafResult<DscGetResponse<ToolState>, TypedResourceMetadata> leaf =
            Assert.IsType<DscLeafResult<DscGetResponse<ToolState>, TypedResourceMetadata>>(group.Results[0].Result);
        Assert.Equal("example.tool", leaf.Response.ActualState.Id);
        Assert.True(leaf.Response.ActualState.Installed);

        string getRoundTripped = JsonSerializer.Serialize(typedGet, TypedResultOptions);
        DscConfigurationResult<DscGetResponse<ToolState>, TypedDocumentMetadata, TypedResourceMetadata>? reparsedGet =
            JsonSerializer.Deserialize<DscConfigurationResult<DscGetResponse<ToolState>, TypedDocumentMetadata, TypedResourceMetadata>>(
                getRoundTripped,
                TypedResultOptions);
        Assert.Equal("Leaf", Assert.IsType<DscChildResults<DscGetResponse<ToolState>, TypedResourceMetadata>>(reparsedGet!.Results[0].Result).Results[0].Metadata!.Description);

        string testJson = """
            {
              "results": [
                {
                  "name": "tool",
                  "type": "Example/Tool",
                  "result": {
                    "desiredState": { "id": "example.tool", "installed": true },
                    "actualState": { "id": "example.tool", "installed": false },
                    "inDesiredState": false,
                    "differingProperties": ["installed"]
                  }
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;

        DscConfigurationResult<DscTestResponse<ToolState>>? typedTest =
            JsonSerializer.Deserialize<DscConfigurationResult<DscTestResponse<ToolState>>>(testJson, TypedResultOptions);
        DscLeafResult<DscTestResponse<ToolState>> testLeaf =
            Assert.IsType<DscLeafResult<DscTestResponse<ToolState>>>(typedTest!.Results[0].Result);
        Assert.True(testLeaf.Response.DesiredState.Installed);
        Assert.False(testLeaf.Response.ActualState.Installed);

        string setJson = """
            {
              "results": [
                {
                  "name": "tool",
                  "type": "Example/Tool",
                  "result": {
                    "beforeState": null,
                    "afterState": { "id": "example.tool", "installed": true },
                    "changedProperties": ["installed"]
                  }
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;

        DscConfigurationResult<DscSetResponse<ToolState?>>? typedSet =
            JsonSerializer.Deserialize<DscConfigurationResult<DscSetResponse<ToolState?>>>(setJson, TypedResultOptions);
        DscLeafResult<DscSetResponse<ToolState?>> setLeaf =
            Assert.IsType<DscLeafResult<DscSetResponse<ToolState?>>>(typedSet!.Results[0].Result);
        Assert.Null(setLeaf.Response.BeforeState);
        Assert.True(setLeaf.Response.AfterState!.Installed);
    }

    [Fact]
    public void UntypedOperationResponseHelpersConvertStatesToAndFromPocos()
    {
        DscGetResponse get = DscGetResponse.FromState(
            new ToolState { Id = "example.tool", Installed = true },
            TypedResourceJsonContext.Default.ToolState);
        Assert.True(get.TryGetActualState(TypedResourceJsonContext.Default.ToolState, out ToolState? actual));
        Assert.Equal("example.tool", actual!.Id);
        Assert.True(get.ToTypedResponse(TypedResourceJsonContext.Default.ToolState).ActualState.Installed);

        DscTestResponse test = DscTestResponse.FromState(
            new ToolState { Id = "example.tool", Installed = true },
            new ToolState { Id = "example.tool", Installed = false },
            inDesiredState: false,
            ["installed"],
            TypedResourceJsonContext.Default.ToolState);
        Assert.True(test.TryGetDesiredState(TypedResourceJsonContext.Default.ToolState, out ToolState? desired));
        Assert.True(desired!.Installed);
        Assert.False(test.GetActualState(TypedResourceJsonContext.Default.ToolState)!.Installed);
        Assert.False(test.ToTypedResponse(TypedResourceJsonContext.Default.ToolState).InDesiredState);

        DscSetResponse set = DscSetResponse.FromState<ToolState?>(
            null,
            new ToolState { Id = "example.tool", Installed = true },
            ["installed"],
            TypedResourceJsonContext.Default.ToolState);
        Assert.Null(set.GetBeforeState(TypedResourceJsonContext.Default.ToolState));
        Assert.True(set.TryGetAfterState(TypedResourceJsonContext.Default.ToolState, out ToolState? after));
        Assert.True(after!.Installed);
        Assert.Null(set.ToTypedResponse(TypedResourceJsonContext.Default.ToolState).BeforeState);
    }

    [Fact]
    public void CustomTypedResponseResultWithoutRegisteredConverterThrowsActionableError()
    {
        string getJson = """
            {
              "results": [
                {
                  "name": "tool",
                  "type": "Example/Tool",
                  "result": { "actualState": { "id": "example.tool", "installed": true } }
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => JsonSerializer.Deserialize<DscConfigurationResult<DscGetResponse<ToolState>>>(getJson, CombinedOptions));

        Assert.Contains("DscResultJsonConverter<", exception.Message, StringComparison.Ordinal);
    }

    public sealed record ToolProperties
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("count")]
        public int Count { get; init; }
    }

    public sealed record StringProperties
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("count")]
        public string? Count { get; init; }
    }

    public sealed record ToolState
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("installed")]
        public bool Installed { get; init; }
    }

    public sealed record TypedDocumentMetadata : DscMetadata
    {
        [JsonPropertyName("owner")]
        public string? Owner { get; init; }
    }

    public sealed record TypedResourceMetadata : DscMetadata
    {
        [JsonPropertyName("description")]
        public string? Description { get; init; }
    }

    public sealed record ToolResource : DscConfigurationResourceBase
    {
        [SetsRequiredMembers]
        public ToolResource()
        {
            Type = "Example/Tool";
        }

        [JsonPropertyName("properties")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ToolProperties? Properties { get; init; }

        [JsonPropertyName("metadata")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TypedResourceMetadata? Metadata { get; init; }

        protected override JsonElement? GetProperties()
        {
            return Properties is null
                ? null
                : JsonSerializer.SerializeToElement(Properties, TypedResourceJsonContext.Default.ToolProperties);
        }
    }

    [JsonSourceGenerationOptions(
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(ToolProperties))]
    [JsonSerializable(typeof(StringProperties))]
    [JsonSerializable(typeof(ToolState))]
    [JsonSerializable(typeof(TypedDocumentMetadata))]
    [JsonSerializable(typeof(TypedResourceMetadata))]
    [JsonSerializable(typeof(ToolResource))]
    [JsonSerializable(typeof(DscResource<StringProperties>))]
    [JsonSerializable(typeof(DscResource<ToolProperties, TypedResourceMetadata>))]
    [JsonSerializable(typeof(DscTypedConfigurationDocument<ToolResource, TypedDocumentMetadata>))]
    [JsonSerializable(typeof(DscTypedConfigurationDocument<DscResource<ToolProperties, TypedResourceMetadata>>))]
    [JsonSerializable(typeof(DscConfigurationResult<DscGetResponse<ToolState>>))]
    [JsonSerializable(typeof(DscConfigurationResult<DscTestResponse<ToolState>>))]
    [JsonSerializable(typeof(DscConfigurationResult<DscSetResponse<ToolState?>>))]
    [JsonSerializable(typeof(DscConfigurationResult<DscGetResponse<ToolState>, TypedDocumentMetadata, TypedResourceMetadata>))]
    [JsonSerializable(typeof(DscGetResponse<ToolState>))]
    [JsonSerializable(typeof(DscTestResponse<ToolState>))]
    [JsonSerializable(typeof(DscSetResponse<ToolState?>))]
    private sealed partial class TypedResourceJsonContext : JsonSerializerContext;
}