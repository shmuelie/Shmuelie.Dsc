using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json.Tests;

public sealed partial class EqualityTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            EqualityTestJsonContext.Default,
            DscJsonSerializerContext.Default),
        Converters =
        {
            new DscResultJsonConverter<DscGetResponse<EqState>>(),
            new DscResultJsonConverter<DscTestResponse<EqState>>(),
            new DscResultJsonConverter<DscSetResponse<EqState?>>(),
            new DscResultJsonConverter<DscGetResponse<EqState>, EqResourceMetadata>()
        }
    };

    [Theory]
    [InlineData("resolved.json")]
    [InlineData("exported.json")]
    public void IndependentlyDeserializedConfigurationDocumentsAreStructurallyEqual(string fixture)
    {
        string json = TestInputs.Read(fixture);
        DscConfigurationDocument? first = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument);
        DscConfigurationDocument? second = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        AssertStructuralEquality(first, second);

        DscConfigurationDocumentBase baseFirst = first;
        DscConfigurationDocumentBase baseSecond = second;
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.True(baseFirst == baseSecond);
        Assert.False(baseFirst != baseSecond);
        Assert.True(baseFirst.Equals(baseSecond));
        Assert.True(((IEquatable<DscConfigurationDocumentBase>)baseFirst).Equals(baseSecond));
    }

    [Fact]
    public void IndependentlyDeserializedOperationResultsAreStructurallyEqual()
    {
        DscConfigurationGetResult? getA = JsonSerializer.Deserialize(
            TestInputs.Read("get.json"),
            DscJsonSerializerContext.Default.DscConfigurationGetResult);
        DscConfigurationGetResult? getB = JsonSerializer.Deserialize(
            TestInputs.Read("get.json"),
            DscJsonSerializerContext.Default.DscConfigurationGetResult);
        AssertStructuralEquality(getA!, getB!);

        DscConfigurationTestResult? testA = JsonSerializer.Deserialize(
            TestInputs.Read("test.json"),
            DscJsonSerializerContext.Default.DscConfigurationTestResult);
        DscConfigurationTestResult? testB = JsonSerializer.Deserialize(
            TestInputs.Read("test.json"),
            DscJsonSerializerContext.Default.DscConfigurationTestResult);
        AssertStructuralEquality(testA!, testB!);

        DscConfigurationSetResult? setA = JsonSerializer.Deserialize(
            TestInputs.Read("set.json"),
            DscJsonSerializerContext.Default.DscConfigurationSetResult);
        DscConfigurationSetResult? setB = JsonSerializer.Deserialize(
            TestInputs.Read("set.json"),
            DscJsonSerializerContext.Default.DscConfigurationSetResult);
        AssertStructuralEquality(setA!, setB!);

        DscConfigurationResultBase baseGetA = getA!;
        DscConfigurationResultBase baseGetB = getB!;
        Assert.True(getA == getB);
        Assert.False(getA != getB);
        Assert.True(baseGetA == baseGetB);
        Assert.True(baseGetA.Equals(baseGetB));
    }

    [Fact]
    public void JsonElementDeepEqualsAndCanonicalNumberHashingMatchAcrossRepresentations()
    {
        using JsonDocument docA = JsonDocument.Parse(
            """{"z": 1, "arr": [1.0, {"k": "v", "n": 184467440737095516161234567890}], "zero": -0.0, "exp": 0.0010e3}""");
        using JsonDocument docB = JsonDocument.Parse(
            """{"exp": 1, "zero": 0, "arr": [1e0, {"n": 18446744073709551616123456789.0e1, "k": "v"}], "z": 1.00}""");
        using JsonDocument docDifferentLargeInt = JsonDocument.Parse(
            """{"z": 1, "arr": [1.0, {"k": "v", "n": 184467440737095516161234567891}], "zero": 0, "exp": 1}""");
        using JsonDocument docDifferentArrayOrder = JsonDocument.Parse(
            """{"z": 1, "arr": [{"k": "v", "n": 184467440737095516161234567890}, 1.0], "zero": 0, "exp": 1}""");

        DscGetResponse respA = new() { ActualState = docA.RootElement.Clone() };
        DscGetResponse respB = new() { ActualState = docB.RootElement.Clone() };
        DscGetResponse respDiffInt = new() { ActualState = docDifferentLargeInt.RootElement.Clone() };
        DscGetResponse respDiffOrder = new() { ActualState = docDifferentArrayOrder.RootElement.Clone() };

        AssertStructuralEquality(respA, respB);
        Assert.NotEqual(respA, respDiffInt);
        Assert.NotEqual(respA, respDiffOrder);

        DscGetResponse defaultA = new() { ActualState = default };
        DscGetResponse defaultB = new() { ActualState = default };
        using JsonDocument nullDoc = JsonDocument.Parse("null");
        DscGetResponse nullResp = new() { ActualState = nullDoc.RootElement.Clone() };

        AssertStructuralEquality(defaultA, defaultB);
        Assert.NotEqual(defaultA, nullResp);
    }

    [Fact]
    public void DocumentSectionsCopyParametersFunctionsAndExecutionInformationCompareStructurally()
    {
        string jsonA = """
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "Microsoft.DSC": { "operation": "get", "version": "3.2.3" }, "a": 1, "b": 2 },
              "parameters": {
                "p1": { "type": "int", "defaultValue": 1, "allowedValues": [1, 2], "metadata": { "x": true, "y": "hi" } }
              },
              "variables": { "v1": { "nested": [1, 2] } },
              "functions": [
                {
                  "namespace": "ns",
                  "members": {
                    "fn": {
                      "parameters": [{ "name": "a", "type": "int" }],
                      "output": { "type": "int", "value": "[parameters('a')]" }
                    }
                  }
                }
              ],
              "outputs": {
                "o1": {
                  "type": "array",
                  "copy": { "name": "c", "count": 2, "batchSize": 1 }
                }
              },
              "executionInformation": {
                "operation": "get",
                "restartRequired": [{ "service": "wuauserv" }],
                "copyLoops": { "loop": { "index": 0 } },
                "whatIf": { "enabled": true }
              },
              "resources": [
                {
                  "type": "Example/A",
                  "name": "a",
                  "dependsOn": ["b"],
                  "properties": { "x": 1, "y": [10, 20] },
                  "metadata": { "k": "v" }
                }
              ]
            }
            """;

        string jsonB = """
            {
              "$schema": "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
              "metadata": { "b": 2.0, "a": 1.0, "Microsoft.DSC": { "operation": "get", "version": "3.2.3" } },
              "parameters": {
                "p1": { "type": "int", "defaultValue": 1.0, "allowedValues": [1.0, 2.0], "metadata": { "y": "hi", "x": true } }
              },
              "variables": { "v1": { "nested": [1.0, 2.0] } },
              "functions": [
                {
                  "namespace": "ns",
                  "members": {
                    "fn": {
                      "parameters": [{ "name": "a", "type": "int" }],
                      "output": { "type": "int", "value": "[parameters('a')]" }
                    }
                  }
                }
              ],
              "outputs": {
                "o1": {
                  "type": "array",
                  "copy": { "name": "c", "count": 2.0, "batchSize": 1.0 }
                }
              },
              "executionInformation": {
                "operation": "get",
                "restartRequired": [{ "service": "wuauserv" }],
                "copyLoops": { "loop": { "index": 0.0 } },
                "whatIf": { "enabled": true }
              },
              "resources": [
                {
                  "type": "Example/A",
                  "name": "a",
                  "dependsOn": ["b"],
                  "properties": { "y": [10.0, 20.0], "x": 1.0 },
                  "metadata": { "k": "v" }
                }
              ]
            }
            """;

        DscConfigurationDocument? docA = JsonSerializer.Deserialize(jsonA, DscJsonSerializerContext.Default.DscConfigurationDocument);
        DscConfigurationDocument? docB = JsonSerializer.Deserialize(jsonB, DscJsonSerializerContext.Default.DscConfigurationDocument);
        AssertStructuralEquality(docA!, docB!);

        DscConfigurationDocument differentDependsOn = docB! with
        {
            Resources = [docB.Resources[0] with { DependsOn = ["other"] }]
        };
        Assert.NotEqual(docA!, differentDependsOn);
        Assert.True(docA != differentDependsOn);
        Assert.False(docA == differentDependsOn);
    }

    [Fact]
    public void CustomMetadataSubclassesTypedResourcesAndGenericResponsesRespectEqualityContractAndValues()
    {
        EqDocumentMetadata docMetaA = new() { Owner = "senglard" };
        docMetaA.SetProperty("flag", true, EqualityTestJsonContext.Default.Boolean);

        EqDocumentMetadata docMetaB = new() { Owner = "senglard" };
        docMetaB.SetProperty("flag", true, EqualityTestJsonContext.Default.Boolean);

        EqDocumentMetadata docMetaDiff = new() { Owner = "other" };
        docMetaDiff.SetProperty("flag", true, EqualityTestJsonContext.Default.Boolean);

        AssertStructuralEquality(docMetaA, docMetaB);
        Assert.NotEqual(docMetaA, docMetaDiff);

        DscMetadata baseMeta = DscMetadata.FromMetadata(docMetaA, EqualityTestJsonContext.Default.EqDocumentMetadata);
        Assert.False(((DscMetadata)docMetaA).Equals(baseMeta));
        Assert.False(baseMeta.Equals((DscMetadata)docMetaA));

        DscTypedConfigurationDocument<EqToolResource, EqDocumentMetadata> typedDocA = new()
        {
            Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
            Metadata = docMetaA,
            Resources =
            [
                new EqToolResource
                {
                    Name = "tool",
                    DependsOn = ["dep1"],
                    Metadata = new EqResourceMetadata { Description = "desc" },
                    Properties = new EqToolProperties { Id = "Contoso.Tool", Count = 2 }
                }
            ]
        };

        string serialized = JsonSerializer.Serialize(typedDocA, CombinedOptions);
        DscTypedConfigurationDocument<EqToolResource, EqDocumentMetadata>? typedDocB =
            JsonSerializer.Deserialize<DscTypedConfigurationDocument<EqToolResource, EqDocumentMetadata>>(serialized, CombinedOptions);

        AssertStructuralEquality(typedDocA, typedDocB!);
        Assert.True(((DscConfigurationResourceBase)typedDocA.Resources[0]).Equals(typedDocB!.Resources[0]));

        DscGroupResource groupA = new()
        {
            Name = "g",
            Properties = new DscConfigurationDocument
            {
                Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
                Resources = [new DscConfigurationResource { Type = "Example/R", Name = "r" }]
            }
        };
        DscGroupResource? groupB = JsonSerializer.Deserialize(
            JsonSerializer.Serialize(groupA, DscJsonSerializerContext.Default.DscGroupResource),
            DscJsonSerializerContext.Default.DscGroupResource);
        AssertStructuralEquality(groupA, groupB!);

        DscIncludeResource includeA = new()
        {
            Name = "inc",
            DependsOn = ["g"],
            Properties = new DscIncludeProperties { ConfigurationFile = "a.yaml" }
        };
        DscIncludeResource? includeB = JsonSerializer.Deserialize(
            JsonSerializer.Serialize(includeA, DscJsonSerializerContext.Default.DscIncludeResource),
            DscJsonSerializerContext.Default.DscIncludeResource);
        AssertStructuralEquality(includeA, includeB!);

        DscConfigurationResult<DscGetResponse<EqState>, EqDocumentMetadata, EqResourceMetadata> resultA = new()
        {
            Metadata = docMetaA,
            HadErrors = false,
            Messages = [new DscResourceMessage { Name = "r", Type = "Example/R", Level = DscMessageLevel.Information, Message = "ok" }],
            Results =
            [
                new DscResourceResult<DscGetResponse<EqState>, EqResourceMetadata>
                {
                    Name = "g",
                    Type = DscGroupResource.ResourceType,
                    Metadata = new EqResourceMetadata { Description = "outer" },
                    Result = new DscChildResults<DscGetResponse<EqState>, EqResourceMetadata>(
                        [
                            new DscResourceResult<DscGetResponse<EqState>, EqResourceMetadata>
                            {
                                Name = "leaf",
                                Type = "Example/R",
                                Result = new DscLeafResult<DscGetResponse<EqState>, EqResourceMetadata>(
                                    new DscGetResponse<EqState> { ActualState = new EqState { Id = "x", Installed = true } })
                            }
                        ])
                }
            ]
        };

        DscConfigurationResult<DscGetResponse<EqState>, EqDocumentMetadata, EqResourceMetadata>? resultB =
            JsonSerializer.Deserialize<DscConfigurationResult<DscGetResponse<EqState>, EqDocumentMetadata, EqResourceMetadata>>(
                JsonSerializer.Serialize(resultA, CombinedOptions),
                CombinedOptions);
        AssertStructuralEquality(resultA, resultB!);

        using JsonDocument jsonStateA = JsonDocument.Parse("""{"a":1}""");
        using JsonDocument jsonStateB = JsonDocument.Parse("""{"a":1.0}""");
        DscGetResponse<JsonElement> genericJsonA = new() { ActualState = jsonStateA.RootElement.Clone() };
        DscGetResponse<JsonElement> genericJsonB = new() { ActualState = jsonStateB.RootElement.Clone() };
        AssertStructuralEquality(genericJsonA, genericJsonB);

        IReadOnlyList<JsonElement?> nullableSeqA = [null, jsonStateA.RootElement.Clone()];
        IReadOnlyList<JsonElement?> nullableSeqB = [null, jsonStateB.RootElement.Clone()];
        IReadOnlyList<JsonElement?> nullableSeqDiff = [jsonStateA.RootElement.Clone(), null];
        Assert.True(DscEquality.NullableJsonSequenceEquals(nullableSeqA, nullableSeqB));
        Assert.Equal(
            DscEquality.GetNullableJsonSequenceHashCode(nullableSeqA),
            DscEquality.GetNullableJsonSequenceHashCode(nullableSeqB));
        Assert.False(DscEquality.NullableJsonSequenceEquals(nullableSeqA, nullableSeqDiff));

        IReadOnlyDictionary<string, JsonElement?> nullableDictA = new Dictionary<string, JsonElement?>(StringComparer.Ordinal)
        {
            ["empty"] = null,
            ["val"] = jsonStateA.RootElement.Clone()
        };
        IReadOnlyDictionary<string, JsonElement?> nullableDictB = new Dictionary<string, JsonElement?>(StringComparer.Ordinal)
        {
            ["val"] = jsonStateB.RootElement.Clone(),
            ["empty"] = null
        };
        IReadOnlyDictionary<string, JsonElement?> nullableDictDiff = new Dictionary<string, JsonElement?>(StringComparer.Ordinal)
        {
            ["val"] = null,
            ["empty"] = null
        };
        Assert.True(DscEquality.NullableJsonDictionaryEquals(nullableDictA, nullableDictB));
        Assert.Equal(
            DscEquality.GetNullableJsonDictionaryHashCode(nullableDictA),
            DscEquality.GetNullableJsonDictionaryHashCode(nullableDictB));
        Assert.False(DscEquality.NullableJsonDictionaryEquals(nullableDictA, nullableDictDiff));

        IReadOnlyList<IReadOnlyList<string>> nonNullNestedA = [["a", "b"], ["c"]];
        IReadOnlyList<IReadOnlyList<string>> nonNullNestedB = [["a", "b"], ["c"]];
        Assert.True(DscEquality.NestedSequenceEquals(nonNullNestedA, nonNullNestedB));
        Assert.Equal(
            DscEquality.GetNestedSequenceHashCode(nonNullNestedA),
            DscEquality.GetNestedSequenceHashCode(nonNullNestedB));

        IReadOnlyList<IReadOnlyList<string>?> nullableNestedA = [null, ["a", "b"]];
        IReadOnlyList<IReadOnlyList<string>?> nullableNestedB = [null, ["a", "b"]];
        IReadOnlyList<IReadOnlyList<string>?> nullableNestedDiff = [["a", "b"], null];
        Assert.True(DscEquality.NestedSequenceEquals(nullableNestedA, nullableNestedB));
        Assert.Equal(
            DscEquality.GetNestedSequenceHashCode(nullableNestedA),
            DscEquality.GetNestedSequenceHashCode(nullableNestedB));
        Assert.False(DscEquality.NestedSequenceEquals(nullableNestedA, nullableNestedDiff));

        IReadOnlyList<IReadOnlyList<JsonElement>?> nullableJsonNestedA = [null, [jsonStateA.RootElement.Clone()]];
        IReadOnlyList<IReadOnlyList<JsonElement>?> nullableJsonNestedB = [null, [jsonStateB.RootElement.Clone()]];
        Assert.True(DscEquality.JsonNestedSequenceEquals(nullableJsonNestedA, nullableJsonNestedB));
        Assert.Equal(
            DscEquality.GetJsonNestedSequenceHashCode(nullableJsonNestedA),
            DscEquality.GetJsonNestedSequenceHashCode(nullableJsonNestedB));

        IReadOnlyDictionary<string, IReadOnlyList<string>?> dictOfNullableListA =
            new Dictionary<string, IReadOnlyList<string>?>(StringComparer.Ordinal)
            {
                ["empty"] = null,
                ["tags"] = ["a", "b"]
            };
        IReadOnlyDictionary<string, IReadOnlyList<string>?> dictOfNullableListB =
            new Dictionary<string, IReadOnlyList<string>?>(StringComparer.Ordinal)
            {
                ["tags"] = ["a", "b"],
                ["empty"] = null
            };
        IReadOnlyDictionary<string, IReadOnlyList<string>?> dictOfNullableListDiff =
            new Dictionary<string, IReadOnlyList<string>?>(StringComparer.Ordinal)
            {
                ["tags"] = ["a", "c"],
                ["empty"] = null
            };
        Assert.True(DscEquality.DictionaryEquals(dictOfNullableListA, dictOfNullableListB, static (a, b) => DscEquality.SequenceEquals(a, b)));
        Assert.Equal(
            DscEquality.GetDictionaryHashCode(dictOfNullableListA, static v => DscEquality.GetSequenceHashCode(v)),
            DscEquality.GetDictionaryHashCode(dictOfNullableListB, static v => DscEquality.GetSequenceHashCode(v)));
        Assert.False(DscEquality.DictionaryEquals(dictOfNullableListA, dictOfNullableListDiff, static (a, b) => DscEquality.SequenceEquals(a, b)));
    }

    private static void AssertStructuralEquality<T>(T left, T right)
        where T : class, IEquatable<T>
    {
        Assert.True(left.Equals(right));
        Assert.True(right.Equals(left));
        Assert.True(left.Equals((object)right));
        Assert.False(left.Equals((T?)null));
        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    public sealed record EqToolProperties
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("count")]
        public int Count { get; init; }
    }

    public sealed record EqState
    {
        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("installed")]
        public bool Installed { get; init; }
    }

    public sealed record EqDocumentMetadata : DscMetadata
    {
        [JsonPropertyName("owner")]
        public string? Owner { get; init; }
    }

    public sealed record EqResourceMetadata : DscMetadata
    {
        [JsonPropertyName("description")]
        public string? Description { get; init; }
    }

    public sealed record EqToolResource : DscConfigurationResourceBase
    {
        [SetsRequiredMembers]
        public EqToolResource()
        {
            Type = "Example/Tool";
        }

        [JsonPropertyName("properties")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public EqToolProperties? Properties { get; init; }

        [JsonPropertyName("metadata")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public EqResourceMetadata? Metadata { get; init; }
    }

    [JsonSourceGenerationOptions(
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(bool))]
    [JsonSerializable(typeof(EqToolProperties))]
    [JsonSerializable(typeof(EqState))]
    [JsonSerializable(typeof(EqDocumentMetadata))]
    [JsonSerializable(typeof(EqResourceMetadata))]
    [JsonSerializable(typeof(EqToolResource))]
    [JsonSerializable(typeof(DscTypedConfigurationDocument<EqToolResource, EqDocumentMetadata>))]
    [JsonSerializable(typeof(DscConfigurationResult<DscGetResponse<EqState>, EqDocumentMetadata, EqResourceMetadata>))]
    [JsonSerializable(typeof(DscGetResponse<EqState>))]
    [JsonSerializable(typeof(DscTestResponse<EqState>))]
    [JsonSerializable(typeof(DscSetResponse<EqState?>))]
    private sealed partial class EqualityTestJsonContext : JsonSerializerContext;
}