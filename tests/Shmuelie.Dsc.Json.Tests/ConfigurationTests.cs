using System.Text.Json;

namespace Shmuelie.Dsc.Json.Tests;

public sealed class ConfigurationTests
{
    public static TheoryData<string, int> ConfigurationInputs()
    {
        TheoryData<string, int> data = new()
        {
            { TestInputs.PathFor("resolved.json"), 2 },
            { TestInputs.PathFor("exported.json"), 2 }
        };
        if (TestInputs.ExternalSamplesDirectory is { } directory)
        {
            data.Add(Path.Combine(directory, "resolve-sample.json"), 2);
            data.Add(Path.Combine(directory, "export-sample.json"), 9);
        }

        return data;
    }

    [Fact]
    public void ResolvedConfigurationDeserializesTypedSectionsAndNestedResources()
    {
        DscConfigurationDocument? document = JsonSerializer.Deserialize(
            TestInputs.Read("resolved.json"),
            DscJsonSerializerContext.Default.DscConfigurationDocument);

        Assert.NotNull(document);
        Assert.Equal("https://aka.ms/dsc/schemas/v3/bundled/config/document.json", document.Schema);
        Assert.Null(document.ContentVersion);
        Assert.Empty(document.Functions!);
        Assert.Equal(DscDataType.String, document.Parameters!["mode"].Type);
        Assert.True(document.Variables!["enabled"].GetBoolean());
        Assert.Equal(DscDataType.String, document.Outputs!["mode"].Type);
        Assert.Equal("[parameters('mode')]", document.Outputs["mode"].Value);
        Assert.Equal("test", document.Metadata!.ExtensionData!["vmCreation"].GetProperty("configType").GetString());

        DscConfigurationResource outerGroup = document.Resources[0];
        Assert.Equal("Microsoft.DSC/Group", outerGroup.Type);
        Assert.Equal("Outer group", outerGroup.Metadata!.ExtensionData!["description"].GetString());

        DscConfigurationDocument? nested = JsonSerializer.Deserialize(
            outerGroup.Properties!.Value,
            DscJsonSerializerContext.Default.DscConfigurationDocument);
        Assert.NotNull(nested);

        DscConfigurationDocument? inner = JsonSerializer.Deserialize(
            nested.Resources[0].Properties!.Value,
            DscJsonSerializerContext.Default.DscConfigurationDocument);
        Assert.NotNull(inner);
        Assert.Equal(">=1.0.0", inner.Resources[0].RequireVersion);
        Assert.Equal("example.tool", inner.Resources[0].Properties!.Value.GetProperty("id").GetString());

        DscConfigurationResource container = document.Resources[1];
        Assert.Single(container.DependsOn!);
        Assert.Single(container.Resources!);
        Assert.Null(container.Resources![0].Properties);
    }

    [Fact]
    public void ExportConfigurationDeserializesExecutionInformationAndIncludeResults()
    {
        DscConfigurationDocument? document = JsonSerializer.Deserialize(
            TestInputs.Read("exported.json"),
            DscJsonSerializerContext.Default.DscConfigurationDocument);

        Assert.NotNull(document);
        Assert.Equal("1.0.0", document.ContentVersion);
        Assert.Equal("PT191.741627S", document.ExecutionInformation!.Duration);
        Assert.Equal(DscOperation.Export, document.ExecutionInformation.Operation);
        Assert.Equal(DscExecutionKind.Actual, document.ExecutionInformation.ExecutionType);
        Assert.Equal(DscSecurityContextKind.Restricted, document.Metadata!.MicrosoftDsc!.SecurityContext);
        Assert.Equal(42, document.Metadata.ExtensionData!["custom"].GetProperty("value").GetInt32());

        DscResourceResult<DscGetResponse>? includeResult = JsonSerializer.Deserialize(
            document.Resources[0].Properties!.Value,
            DscJsonSerializerContext.Default.DscResourceResultDscGetResponse);
        Assert.NotNull(includeResult);
        DscLeafResult<DscGetResponse> leaf = Assert.IsType<DscLeafResult<DscGetResponse>>(includeResult.Result);
        DscResourceResult<DscGetResponse>? inner = JsonSerializer.Deserialize(
            leaf.Response.ActualState,
            DscJsonSerializerContext.Default.DscResourceResultDscGetResponse);
        Assert.NotNull(inner);
        Assert.Equal("tool", inner.Name);
        DscLeafResult<DscGetResponse> innerLeaf = Assert.IsType<DscLeafResult<DscGetResponse>>(inner.Result);
        Assert.Equal("184467440737095516161234567890", innerLeaf.Response.ActualState.GetProperty("largeInteger").GetRawText());
    }

    [Theory]
    [MemberData(nameof(ConfigurationInputs))]
    public void DeserializesConfigurationFixturesAndOptionalOriginalSamples(string path, int rootCount)
    {
        DscConfigurationDocument? document = JsonSerializer.Deserialize(
            File.ReadAllText(path),
            DscJsonSerializerContext.Default.DscConfigurationDocument);

        Assert.NotNull(document);
        Assert.Equal(rootCount, document.Resources.Count);
    }
}