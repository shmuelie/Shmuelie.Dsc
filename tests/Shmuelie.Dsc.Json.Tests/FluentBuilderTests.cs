using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json.Tests;

public sealed class FluentBuilderTests
{
    [Fact]
    public void BuildsFullDocumentWithParametersVariablesOutputsDependenciesAndNestedGroups()
    {
        DscConfigurationResource baseResource = new()
        {
            Name = "prepare",
            Type = "Contoso.Example/Prepare",
            Properties = JsonDocument.Parse("""{"step":1}""").RootElement.Clone()
        };

        DscConfigurationResource workerResource = new()
        {
            Name = "apply",
            Type = "Contoso.Example/Apply",
            Properties = JsonDocument.Parse("""{"step":2}""").RootElement.Clone()
        };

        DscConfigurationDocument document = new DscConfigurationDocumentBuilder()
            .WithContentVersion("1.0.0")
            .WithMetadata(
                new CustomBuilderMetadata
                {
                    Owner = "platform-team",
                    MicrosoftDsc = new DscExecutionInformation
                    {
                        SecurityContext = DscSecurityContextKind.Elevated
                    }
                },
                FluentBuilderTestJsonContext.Default.CustomBuilderMetadata)
            .AddParameter("environment", DscDataType.String, p => p
                .WithDefaultValue("prod")
                .WithAllowedValues("dev", "staging", "prod")
                .WithMinLength(3)
                .WithMaxLength(12)
                .WithDescription("Target environment"))
            .AddParameter("retries", DscDataType.Int, p => p
                .WithDefaultValue(3)
                .WithMinValue(0)
                .WithMaxValue(10))
            .AddVariable("prefix", "contoso")
            .AddVariable("enabled", true)
            .AddResource(baseResource, out DscResourceReference prepareRef, r => r
                .WithMetadataProperty("stage", "bootstrap", FluentBuilderTestJsonContext.Default.String))
            .AddResource(workerResource, out DscResourceReference applyRef, r => r
                .DependsOn(prepareRef)
                .DependsOn(prepareRef) // deduplicated
                .WithCondition("[equals(parameters('environment'), 'prod')]"))
            .AddGroup("nestedStage", g => g
                .DependsOn(applyRef)
                .WithMetadataProperty("tier", "group", FluentBuilderTestJsonContext.Default.String)
                .AddVariable("innerVar", "ok")
                .AddResource(new DscConfigurationResource
                {
                    Name = "innerLeaf",
                    Type = "Contoso.Example/Leaf"
                }, out DscResourceReference leafRef)
                .AddGroup("deepGroup", inner => inner
                    .DependsOn(leafRef)
                    .AddResource(new DscConfigurationResource
                    {
                        Name = "deepLeaf",
                        Type = "Contoso.Example/Deep"
                    })), out DscResourceReference groupRef)
            .AddInclude("external", "./extra.dsc.yaml", out DscResourceReference includeRef, "./params.yaml", r => r
                .DependsOn(groupRef))
            .AddOutput("completed", DscDataType.Bool, "[true()]", o => o.WithCondition("[variables('enabled')]"))
            .Build();

        Assert.Equal(DscConfigurationDocumentBuilder.DefaultSchemaUri, document.Schema);
        Assert.Equal("1.0.0", document.ContentVersion);
        Assert.Equal("[resourceId('Contoso.Example/Prepare', 'prepare')]", prepareRef.ToResourceIdExpression());
        Assert.Equal("[resourceId('Microsoft.DSC/Group', 'nestedStage')]", groupRef.ToResourceIdExpression());
        Assert.Equal("[resourceId('Microsoft.DSC/Include', 'external')]", includeRef.ToResourceIdExpression());

        Assert.True(document.Metadata!.TryGetProperty("owner", FluentBuilderTestJsonContext.Default.String, out string? owner));
        Assert.Equal("platform-team", owner);
        Assert.Equal(DscSecurityContextKind.Elevated, document.Metadata.MicrosoftDsc!.SecurityContext);

        Assert.Equal(4, document.Resources.Count);
        Assert.Equal([prepareRef.ToResourceIdExpression()], document.Resources[1].DependsOn);
        Assert.Equal([applyRef.ToResourceIdExpression()], document.Resources[2].DependsOn);
        Assert.Equal([groupRef.ToResourceIdExpression()], document.Resources[3].DependsOn);

        DscGroupResource parsedGroup = document.Resources[2].ToResource(DscJsonSerializerContext.Default.DscGroupResource);
        Assert.NotNull(parsedGroup.Properties);
        Assert.Equal(2, parsedGroup.Properties.Resources.Count);
        DscGroupResource deepGroup = parsedGroup.Properties.Resources[1].ToResource(DscJsonSerializerContext.Default.DscGroupResource);
        Assert.Equal(["[resourceId('Contoso.Example/Leaf', 'innerLeaf')]"], deepGroup.DependsOn);

        // Round-trip serialization with reflection disabled
        string json = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        DscConfigurationDocument? reparsed = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument);
        Assert.Equal(document, reparsed);
        Assert.Equal(document.GetHashCode(), reparsed!.GetHashCode());
    }

    [Fact]
    public void EscapesSingleQuotesInResourceIdExpressions()
    {
        string expr = DscResourceReference.ResourceId("Contoso/Item", "Alice's Item");
        Assert.Equal("[resourceId('Contoso/Item', 'Alice''s Item')]", expr);
    }

    [Fact]
    public void RejectsUnnamedResourceInResourceReference()
    {
        DscConfigurationResource unnamed = new() { Type = "Contoso/Unnamed" };
        Assert.Throws<ArgumentException>(() => DscResourceReference.From(unnamed));
    }
}

public sealed record CustomBuilderMetadata : DscMetadata
{
    [JsonPropertyName("owner")]
    public required string Owner { get; init; }
}

[JsonSerializable(typeof(CustomBuilderMetadata))]
[JsonSerializable(typeof(string))]
internal sealed partial class FluentBuilderTestJsonContext : JsonSerializerContext;