using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json.Tests;

public sealed partial class CustomMetadataTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            CustomMetadataJsonContext.Default,
            DscJsonSerializerContext.Default)
    };

    private static readonly JsonSerializerOptions CombinedWithResultConvertersOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            CustomMetadataJsonContext.Default,
            DscJsonSerializerContext.Default),
        Converters =
        {
            new DscResultJsonConverter<DscGetResponse, TestResourceMetadata>(),
            new DscResultJsonConverter<DscTestResponse, TestResourceMetadata>(),
            new DscResultJsonConverter<DscSetResponse, TestResourceMetadata>()
        }
    };

    [Fact]
    public void DocumentWithCustomDocumentMetadataRoundTripsThroughSourceGeneratedContext()
    {
        string json = """
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": {
                "Microsoft.DSC": {
                  "operation": "export",
                  "version": "3.2.3"
                },
                "vmCreation": {
                  "osBranch": "main",
                  "configType": "testbox"
                },
                "extraField": "retained"
              },
              "resources": [
                {
                  "type": "Example/Tool",
                  "name": "tool",
                  "metadata": { "description": "Default resource metadata" },
                  "properties": { "id": "example.tool" }
                }
              ]
            }
            """;

        DscConfigurationDocument<TestDocumentMetadata>? document = JsonSerializer.Deserialize(
            json,
            CustomMetadataJsonContext.Default.DscConfigurationDocumentTestDocumentMetadata);

        Assert.NotNull(document);
        Assert.NotNull(document.Metadata);
        Assert.Equal("3.2.3", document.Metadata.MicrosoftDsc!.Version);
        Assert.Equal(DscOperation.Export, document.Metadata.MicrosoftDsc.Operation);
        Assert.Equal("main", document.Metadata.VmCreation!.OsBranch);
        Assert.Equal("testbox", document.Metadata.VmCreation.ConfigType);
        Assert.Equal("retained", document.Metadata.ExtensionData!["extraField"].GetString());

        DscConfigurationResource resource = Assert.Single(document.Resources);
        Assert.Equal("Default resource metadata", resource.Metadata!.ExtensionData!["description"].GetString());

        string roundTripped = JsonSerializer.Serialize(
            document,
            CustomMetadataJsonContext.Default.DscConfigurationDocumentTestDocumentMetadata);
        DscConfigurationDocument<TestDocumentMetadata>? reparsed = JsonSerializer.Deserialize<DscConfigurationDocument<TestDocumentMetadata>>(
            roundTripped,
            CombinedOptions);

        Assert.NotNull(reparsed);
        Assert.Equal("testbox", reparsed.Metadata!.VmCreation!.ConfigType);
        Assert.Equal("retained", reparsed.Metadata.ExtensionData!["extraField"].GetString());
    }

    [Fact]
    public void DocumentWithSeparateDocumentAndResourceMetadataRoundTripsIncludingNestedResources()
    {
        string json = """
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": {
                "vmCreation": { "osBranch": "ge_release", "configType": "devbox" }
              },
              "resources": [
                {
                  "type": "Example/Container",
                  "name": "outer",
                  "metadata": { "description": "Outer container", "priority": 1 },
                  "resources": [
                    {
                      "type": "Example/Child",
                      "name": "inner",
                      "metadata": { "description": "Inner child", "priority": 2 }
                    }
                  ]
                }
              ]
            }
            """;

        DscConfigurationDocument<TestDocumentMetadata, TestResourceMetadata>? document = JsonSerializer.Deserialize(
            json,
            CustomMetadataJsonContext.Default.DscConfigurationDocumentTestDocumentMetadataTestResourceMetadata);

        Assert.NotNull(document);
        Assert.Equal("ge_release", document.Metadata!.VmCreation!.OsBranch);

        DscConfigurationResource<TestResourceMetadata> outer = Assert.Single(document.Resources);
        Assert.Equal("Outer container", outer.Metadata!.Description);
        Assert.Equal(1, outer.Metadata.Priority);

        DscConfigurationResource<TestResourceMetadata> inner = Assert.Single(outer.Resources!);
        Assert.Equal("Inner child", inner.Metadata!.Description);
        Assert.Equal(2, inner.Metadata.Priority);

        string roundTripped = JsonSerializer.Serialize(
            document,
            CustomMetadataJsonContext.Default.DscConfigurationDocumentTestDocumentMetadataTestResourceMetadata);
        DscConfigurationDocument<TestDocumentMetadata, TestResourceMetadata>? reparsed = JsonSerializer.Deserialize(
            roundTripped,
            CustomMetadataJsonContext.Default.DscConfigurationDocumentTestDocumentMetadataTestResourceMetadata);

        Assert.NotNull(reparsed);
        Assert.Equal("Inner child", reparsed.Resources[0].Resources![0].Metadata!.Description);
    }

    [Fact]
    public void OperationResultsWithCustomDocumentMetadataWorkWithCombinedResolverAndNoExtraConverters()
    {
        string getJson = """
            {
              "metadata": {
                "Microsoft.DSC": { "operation": "get", "version": "3.2.3" },
                "vmCreation": { "osBranch": "main", "configType": "get-check" }
              },
              "results": [
                {
                  "name": "group",
                  "type": "Microsoft.DSC/Group",
                  "metadata": { "tag": "group-node" },
                  "result": [
                    {
                      "name": "tool",
                      "type": "Example/Tool",
                      "result": { "actualState": { "installed": true } }
                    }
                  ]
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;

        DscConfigurationGetResult<TestDocumentMetadata>? getResult =
            JsonSerializer.Deserialize<DscConfigurationGetResult<TestDocumentMetadata>>(getJson, CombinedOptions);

        Assert.NotNull(getResult);
        Assert.Equal("get-check", getResult.Metadata!.VmCreation!.ConfigType);
        Assert.Equal("group-node", getResult.Results[0].Metadata!.ExtensionData!["tag"].GetString());
        DscChildResults<DscGetResponse> group = Assert.IsType<DscChildResults<DscGetResponse>>(getResult.Results[0].Result);
        DscLeafResult<DscGetResponse> leaf = Assert.IsType<DscLeafResult<DscGetResponse>>(Assert.Single(group.Results).Result);
        Assert.True(leaf.Response.ActualState.GetProperty("installed").GetBoolean());

        string testJson = """
            {
              "metadata": { "vmCreation": { "osBranch": "main", "configType": "test-check" } },
              "results": [],
              "messages": [],
              "hadErrors": false
            }
            """;
        DscConfigurationTestResult<TestDocumentMetadata>? testResult =
            JsonSerializer.Deserialize<DscConfigurationTestResult<TestDocumentMetadata>>(testJson, CombinedOptions);
        Assert.Equal("test-check", testResult!.Metadata!.VmCreation!.ConfigType);

        string setJson = """
            {
              "metadata": { "vmCreation": { "osBranch": "main", "configType": "set-check" } },
              "results": [],
              "messages": [],
              "hadErrors": false
            }
            """;
        DscConfigurationSetResult<TestDocumentMetadata>? setResult =
            JsonSerializer.Deserialize<DscConfigurationSetResult<TestDocumentMetadata>>(setJson, CombinedOptions);
        Assert.Equal("set-check", setResult!.Metadata!.VmCreation!.ConfigType);
    }

    [Fact]
    public void OperationResultsWithSeparateResourceMetadataRoundTripWithExplicitResultConverter()
    {
        string getJson = """
            {
              "metadata": {
                "Microsoft.DSC": { "operation": "get", "version": "3.2.3" },
                "vmCreation": { "osBranch": "main", "configType": "full-typed" }
              },
              "results": [
                {
                  "name": "group",
                  "type": "Microsoft.DSC/Group",
                  "metadata": { "description": "Outer group", "priority": 10 },
                  "result": [
                    {
                      "name": "tool",
                      "type": "Example/Tool",
                      "metadata": { "description": "Leaf tool", "priority": 20 },
                      "result": { "actualState": { "installed": true } }
                    }
                  ]
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;

        DscConfigurationGetResult<TestDocumentMetadata, TestResourceMetadata>? parsed =
            JsonSerializer.Deserialize<DscConfigurationGetResult<TestDocumentMetadata, TestResourceMetadata>>(
                getJson,
                CombinedWithResultConvertersOptions);

        Assert.NotNull(parsed);
        Assert.Equal("full-typed", parsed.Metadata!.VmCreation!.ConfigType);
        Assert.Equal("Outer group", parsed.Results[0].Metadata!.Description);

        DscChildResults<DscGetResponse, TestResourceMetadata> group =
            Assert.IsType<DscChildResults<DscGetResponse, TestResourceMetadata>>(parsed.Results[0].Result);
        DscResourceResult<DscGetResponse, TestResourceMetadata> child = Assert.Single(group.Results);
        Assert.Equal("Leaf tool", child.Metadata!.Description);
        Assert.Equal(20, child.Metadata.Priority);

        DscLeafResult<DscGetResponse, TestResourceMetadata> leaf =
            Assert.IsType<DscLeafResult<DscGetResponse, TestResourceMetadata>>(child.Result);
        Assert.True(leaf.Response.ActualState.GetProperty("installed").GetBoolean());

        string roundTripped = JsonSerializer.Serialize(parsed, CombinedWithResultConvertersOptions);
        DscConfigurationGetResult<TestDocumentMetadata, TestResourceMetadata>? reparsed =
            JsonSerializer.Deserialize<DscConfigurationGetResult<TestDocumentMetadata, TestResourceMetadata>>(
                roundTripped,
                CombinedWithResultConvertersOptions);

        Assert.Equal(20, Assert.IsType<DscChildResults<DscGetResponse, TestResourceMetadata>>(reparsed!.Results[0].Result).Results[0].Metadata!.Priority);

        string testJson = """
            {
              "metadata": { "vmCreation": { "osBranch": "main", "configType": "test-res" } },
              "results": [
                {
                  "name": "tool",
                  "type": "Example/Tool",
                  "metadata": { "description": "Tested", "priority": 5 },
                  "result": {
                    "desiredState": { "v": 1 },
                    "actualState": { "v": 1 },
                    "inDesiredState": true,
                    "differingProperties": []
                  }
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;
        DscConfigurationTestResult<TestDocumentMetadata, TestResourceMetadata>? testParsed =
            JsonSerializer.Deserialize<DscConfigurationTestResult<TestDocumentMetadata, TestResourceMetadata>>(
                testJson,
                CombinedWithResultConvertersOptions);
        Assert.Equal(5, testParsed!.Results[0].Metadata!.Priority);

        string setJson = """
            {
              "metadata": { "vmCreation": { "osBranch": "main", "configType": "set-res" } },
              "results": [
                {
                  "name": "tool",
                  "type": "Example/Tool",
                  "metadata": { "description": "Applied", "priority": 7 },
                  "result": {
                    "beforeState": null,
                    "afterState": { "v": 1 },
                    "changedProperties": ["v"]
                  }
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;
        DscConfigurationSetResult<TestDocumentMetadata, TestResourceMetadata>? setParsed =
            JsonSerializer.Deserialize<DscConfigurationSetResult<TestDocumentMetadata, TestResourceMetadata>>(
                setJson,
                CombinedWithResultConvertersOptions);
        Assert.Equal(7, setParsed!.Results[0].Metadata!.Priority);
    }

    [Fact]
    public void CustomResourceMetadataResultWithoutRegisteredConverterThrowsActionableError()
    {
        string getJson = """
            {
              "results": [
                {
                  "name": "tool",
                  "type": "Example/Tool",
                  "metadata": { "description": "Missing converter" },
                  "result": { "actualState": {} }
                }
              ],
              "messages": [],
              "hadErrors": false
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => JsonSerializer.Deserialize<DscConfigurationGetResult<TestDocumentMetadata, TestResourceMetadata>>(
                getJson,
                CombinedOptions));

        Assert.Contains("DscResultJsonConverter<DscGetResponse, TestResourceMetadata>", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DscMetadataHelpersReadWriteRemoveAndConvertCustomPocosWithoutReflection()
    {
        DscConfigurationDocument? document = JsonSerializer.Deserialize(
            TestInputs.Read("resolved.json"),
            DscJsonSerializerContext.Default.DscConfigurationDocument);

        Assert.NotNull(document);
        DscMetadata metadata = document.Metadata!;

        Assert.True(metadata.TryGetProperty("vmCreation", CustomMetadataJsonContext.Default.VmCreationMetadata, out VmCreationMetadata? vmCreation));
        Assert.NotNull(vmCreation);
        Assert.Equal("test", vmCreation.ConfigType);
        Assert.False(metadata.TryGetProperty("missing", CustomMetadataJsonContext.Default.VmCreationMetadata, out VmCreationMetadata? missing));
        Assert.Null(missing);

        TestDocumentMetadata typed = metadata.ToMetadata(CustomMetadataJsonContext.Default.TestDocumentMetadata);
        Assert.Equal("test", typed.VmCreation!.ConfigType);
        Assert.Same(typed, typed.ToMetadata(CustomMetadataJsonContext.Default.TestDocumentMetadata));

        metadata.SetProperty("nullableLabel", (string?)null, CustomMetadataJsonContext.Default.String);
        Assert.True(metadata.TryGetProperty("nullableLabel", CustomMetadataJsonContext.Default.String, out string? nullableLabel));
        Assert.Null(nullableLabel);

        metadata.SetProperty(
            "vmCreation",
            new VmCreationMetadata { OsBranch = "main", ConfigType = "updated" },
            CustomMetadataJsonContext.Default.VmCreationMetadata);
        Assert.True(metadata.TryGetProperty("vmCreation", CustomMetadataJsonContext.Default.VmCreationMetadata, out VmCreationMetadata? updated));
        Assert.Equal("updated", updated!.ConfigType);

        Assert.True(metadata.RemoveProperty("nullableLabel"));
        Assert.False(metadata.RemoveProperty("nullableLabel"));

        TestDocumentMetadata constructed = new()
        {
            MicrosoftDsc = new DscExecutionInformation { Version = "3.2.3" },
            VmCreation = new VmCreationMetadata { OsBranch = "main", ConfigType = "authored" }
        };
        DscMetadata baseMetadata = DscMetadata.FromMetadata(constructed, CustomMetadataJsonContext.Default.TestDocumentMetadata);
        Assert.Equal("3.2.3", baseMetadata.MicrosoftDsc!.Version);
        Assert.True(baseMetadata.TryGetProperty("vmCreation", CustomMetadataJsonContext.Default.VmCreationMetadata, out VmCreationMetadata? roundTrippedVm));
        Assert.Equal("authored", roundTrippedVm!.ConfigType);
        Assert.Same(baseMetadata, DscMetadata.FromMetadata(baseMetadata, DscJsonSerializerContext.Default.DscMetadata));
    }

    public sealed record VmCreationMetadata
    {
        [JsonPropertyName("osBranch")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OsBranch { get; init; }

        [JsonPropertyName("configType")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ConfigType { get; init; }
    }

    public sealed record TestDocumentMetadata : DscMetadata
    {
        [JsonPropertyName("vmCreation")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public VmCreationMetadata? VmCreation { get; init; }
    }

    public sealed record TestResourceMetadata : DscMetadata
    {
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; init; }

        [JsonPropertyName("priority")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Priority { get; init; }
    }

    [JsonSourceGenerationOptions(
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(DscConfigurationDocument<TestDocumentMetadata>))]
    [JsonSerializable(typeof(DscConfigurationDocument<TestDocumentMetadata, TestResourceMetadata>))]
    [JsonSerializable(typeof(DscConfigurationGetResult<TestDocumentMetadata>))]
    [JsonSerializable(typeof(DscConfigurationTestResult<TestDocumentMetadata>))]
    [JsonSerializable(typeof(DscConfigurationSetResult<TestDocumentMetadata>))]
    [JsonSerializable(typeof(DscConfigurationGetResult<TestDocumentMetadata, TestResourceMetadata>))]
    [JsonSerializable(typeof(DscConfigurationTestResult<TestDocumentMetadata, TestResourceMetadata>))]
    [JsonSerializable(typeof(DscConfigurationSetResult<TestDocumentMetadata, TestResourceMetadata>))]
    [JsonSerializable(typeof(VmCreationMetadata))]
    [JsonSerializable(typeof(TestDocumentMetadata))]
    [JsonSerializable(typeof(TestResourceMetadata))]
    [JsonSerializable(typeof(string))]
    private sealed partial class CustomMetadataJsonContext : JsonSerializerContext;
}