using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Shmuelie.Dsc.Json.Tests;

public sealed class SerializationTests
{
    private static readonly JsonSerializerOptions CachedOptions = new()
    {
        TypeInfoResolver = DscJsonSerializerContext.Default
    };

    private static readonly JsonSerializerOptions IncompleteOptions = new()
    {
        TypeInfoResolver = new PartialTypeInfoResolver()
    };

    [Theory]
    [InlineData("resolved.json")]
    [InlineData("exported.json")]
    public void ConfigurationRoundTripsThroughSourceGeneratedSerializer(string fixture)
    {
        Assert.False(JsonSerializer.IsReflectionEnabledByDefault);

        DscConfigurationDocument? original = JsonSerializer.Deserialize(
            TestInputs.Read(fixture),
            DscJsonSerializerContext.Default.DscConfigurationDocument);
        Assert.NotNull(original);

        string json = JsonSerializer.Serialize(original, DscJsonSerializerContext.Default.DscConfigurationDocument);
        string viaOptions = JsonSerializer.Serialize(original, CachedOptions);
        Assert.Equal(json, viaOptions);

        DscConfigurationDocument? reparsed = JsonSerializer.Deserialize(
            json,
            DscJsonSerializerContext.Default.DscConfigurationDocument);
        Assert.NotNull(reparsed);
        Assert.Equal(original.Schema, reparsed.Schema);
        Assert.Equal(original.ContentVersion, reparsed.ContentVersion);
        Assert.Equal(original.Resources.Count, reparsed.Resources.Count);
        Assert.Equal(original.ExecutionInformation?.Duration, reparsed.ExecutionInformation?.Duration);
        Assert.Equal(original.Metadata?.MicrosoftDsc?.SecurityContext, reparsed.Metadata?.MicrosoftDsc?.SecurityContext);
    }

    [Fact]
    public void OperationResultsRoundTripThroughSourceGeneratedSerializer()
    {
        DscConfigurationGetResult? getOriginal = JsonSerializer.Deserialize(
            TestInputs.Read("get.json"),
            DscJsonSerializerContext.Default.DscConfigurationGetResult);
        Assert.NotNull(getOriginal);
        byte[] getBytes = JsonSerializer.SerializeToUtf8Bytes(getOriginal, DscJsonSerializerContext.Default.DscConfigurationGetResult);
        DscConfigurationGetResult? getReparsed = JsonSerializer.Deserialize(
            getBytes,
            DscJsonSerializerContext.Default.DscConfigurationGetResult);
        Assert.NotNull(getReparsed);
        Assert.Equal(getOriginal.HadErrors, getReparsed.HadErrors);
        Assert.Equal(getOriginal.Messages[0].Level, getReparsed.Messages[0].Level);

        DscConfigurationTestResult? testOriginal = JsonSerializer.Deserialize(
            TestInputs.Read("test.json"),
            DscJsonSerializerContext.Default.DscConfigurationTestResult);
        Assert.NotNull(testOriginal);
        string testJson = JsonSerializer.Serialize(testOriginal, DscJsonSerializerContext.Default.DscConfigurationTestResult);
        DscConfigurationTestResult? testReparsed = JsonSerializer.Deserialize(
            testJson,
            DscJsonSerializerContext.Default.DscConfigurationTestResult);
        Assert.NotNull(testReparsed);
        Assert.Equal(testOriginal.Results.Count, testReparsed.Results.Count);

        DscConfigurationSetResult? setOriginal = JsonSerializer.Deserialize(
            TestInputs.Read("set.json"),
            DscJsonSerializerContext.Default.DscConfigurationSetResult);
        Assert.NotNull(setOriginal);
        string setJson = JsonSerializer.Serialize(setOriginal, DscJsonSerializerContext.Default.DscConfigurationSetResult);
        DscConfigurationSetResult? setReparsed = JsonSerializer.Deserialize(
            setJson,
            DscJsonSerializerContext.Default.DscConfigurationSetResult);
        Assert.NotNull(setReparsed);
        Assert.Equal(setOriginal.ExecutionInformation?.ExecutionType, setReparsed.ExecutionInformation?.ExecutionType);
    }

    [Fact]
    public void AuthoredConfigurationWithAllSchemaSectionsRoundTripsWithoutReflection()
    {
        using JsonDocument countDoc = JsonDocument.Parse("2");
        using JsonDocument batchDoc = JsonDocument.Parse("\"[parameters('count')]\"");
        using JsonDocument defaultDoc = JsonDocument.Parse("3");
        using JsonDocument propsDoc = JsonDocument.Parse("""{"enabled":true,"items":["a","b"]}""");

        DscConfigurationDocument authored = new()
        {
            Schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json",
            ContentVersion = "2.0.0",
            Directives = new DscConfigurationDirectives
            {
                ResourceDiscovery = DscResourceDiscoveryMode.PreDeployment,
                SecurityContext = DscSecurityContextKind.Elevated,
                Version = ">=3.2.0"
            },
            Parameters = new Dictionary<string, DscParameter>(StringComparer.Ordinal)
            {
                ["count"] = new DscParameter
                {
                    Type = DscDataType.Int,
                    DefaultValue = defaultDoc.RootElement.Clone(),
                    MinValue = 1,
                    MaxValue = 10,
                    Description = "Item count"
                }
            },
            Functions =
            [
                new DscUserFunction
                {
                    Namespace = "custom",
                    Members = new Dictionary<string, DscUserFunctionDefinition>(StringComparer.Ordinal)
                    {
                        ["double"] = new DscUserFunctionDefinition
                        {
                            Parameters = [new DscUserFunctionParameter { Name = "x", Type = DscDataType.Int }],
                            Output = new DscUserFunctionOutput { Type = DscDataType.Int, Value = "[mul(parameters('x'), 2)]" }
                        }
                    }
                }
            ],
            Resources =
            [
                new DscConfigurationResource
                {
                    Type = "Example/Tool",
                    Name = "tool",
                    Copy = new DscCopy
                    {
                        Name = "loop",
                        Count = countDoc.RootElement.Clone(),
                        Mode = DscCopyMode.Serial,
                        BatchSize = batchDoc.RootElement.Clone()
                    },
                    Directives = new DscResourceDirectives { SecurityContext = DscSecurityContextKind.Current },
                    Properties = propsDoc.RootElement.Clone()
                }
            ],
            ExecutionInformation = new DscExecutionInformation
            {
                Operation = DscOperation.Get,
                ExecutionType = DscExecutionKind.Actual,
                StartDatetime = DateTimeOffset.Parse("2026-12-07T10:00:00Z"),
                Duration = "PT1.5S",
                RestartRequired = [new DscRestartRequired { Service = "wuauserv", Process = new DscRestartProcess { Name = "svchost", Id = 42 } }]
            }
        };

        string json = JsonSerializer.Serialize(authored, DscJsonSerializerContext.Default.DscConfigurationDocument);
        DscConfigurationDocument? reparsed = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument);

        Assert.NotNull(reparsed);
        Assert.Equal("2.0.0", reparsed.ContentVersion);
        Assert.Equal(DscResourceDiscoveryMode.PreDeployment, reparsed.Directives!.ResourceDiscovery);
        Assert.Equal(3, reparsed.Parameters!["count"].DefaultValue!.Value.GetInt64());
        Assert.Equal("custom", Assert.Single(reparsed.Functions!).Namespace);
        Assert.Equal(2, reparsed.Resources[0].Copy!.Count.GetInt64());
        Assert.Equal("[parameters('count')]", reparsed.Resources[0].Copy!.BatchSize!.Value.GetString());
        Assert.Equal(DscCopyMode.Serial, reparsed.Resources[0].Copy!.Mode);
        Assert.Equal("wuauserv", Assert.Single(reparsed.ExecutionInformation!.RestartRequired!).Service);
        Assert.Equal(42u, Assert.Single(reparsed.ExecutionInformation.RestartRequired!).Process!.Id);
    }

    [Fact]
    public void ConverterThrowsDescriptiveJsonExceptionWhenSerializerContextIsMissing()
    {
        DscConfigurationGetResult? getResult = JsonSerializer.Deserialize(
            TestInputs.Read("get.json"),
            DscJsonSerializerContext.Default.DscConfigurationGetResult);
        Assert.NotNull(getResult);
        DscResult<DscGetResponse> union = getResult.Results[0].Result;

        JsonException exception = Assert.Throws<JsonException>(
            () => JsonSerializer.Serialize(union, IncompleteOptions));

        Assert.Contains(nameof(DscJsonSerializerContext), exception.Message, StringComparison.Ordinal);
    }

    private sealed class PartialTypeInfoResolver : IJsonTypeInfoResolver
    {
        public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
            => type == typeof(DscResult<DscGetResponse>)
                ? ((IJsonTypeInfoResolver)DscJsonSerializerContext.Default).GetTypeInfo(type, options)
                : null;
    }
}