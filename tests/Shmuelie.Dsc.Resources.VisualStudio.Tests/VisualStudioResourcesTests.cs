using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.VisualStudio.Tests;

public sealed class VisualStudioResourcesTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            VisualStudioResourcesJsonSerializerContext.Default,
            DscJsonSerializerContext.Default)
    };

    [Fact]
    public void ConstructorSetsResourceTypeAndDeserializeRequiresType()
    {
        Assert.Equal(VSComponentsResource.ResourceType, new VSComponentsResource { Name = "vs" }.Type);
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize("""{"name":"missingType"}""", VisualStudioResourcesJsonSerializerContext.Default.VSComponentsResource));
    }

    [Fact]
    public void VSComponentsRoundTripsWithoutReflectionAndSupportsStructuralEquality()
    {
        VSComponentsResource resource = new()
        {
            Name = "VS2022",
            Properties = new VSComponentsProperties
            {
                ProductId = "Microsoft.VisualStudio.Product.Enterprise",
                ChannelId = "VisualStudio.17.Release",
                InstallationPath = @"C:\Program Files\Microsoft Visual Studio\2022\Enterprise",
                Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"],
                IncludeRecommended = true,
                Exist = true,
                Metadata = JsonDocument.Parse("""{"source":"diagnostic","count":1}""").RootElement.Clone()
            }
        };

        string json = JsonSerializer.Serialize(resource, CombinedOptions);
        VSComponentsResource? roundTripped = JsonSerializer.Deserialize(
            json,
            VisualStudioResourcesJsonSerializerContext.Default.VSComponentsResource);

        Assert.Equal(resource, roundTripped);
        Assert.Equal(resource.GetHashCode(), roundTripped!.GetHashCode());
    }

    [Fact]
    public void TypedVSComponentsMatchesExportedDocumentViaExportMatcher()
    {
        const string schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

        DscTypedConfigurationDocument<VSComponentsResource> desired = new()
        {
            Schema = schema,
            Resources =
            [
                new VSComponentsResource
                {
                    Name = "VS",
                    Properties = new VSComponentsProperties
                    {
                        ProductId = "Microsoft.VisualStudio.Product.Community",
                        ChannelId = "VisualStudio.17.Release",
                        Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop"]
                    }
                }
            ]
        };

        DscTypedConfigurationDocument<VSComponentsResource> exported = new()
        {
            Schema = schema,
            Resources =
            [
                new VSComponentsResource
                {
                    Name = "VS",
                    Properties = new VSComponentsProperties
                    {
                        ProductId = "Microsoft.VisualStudio.Product.Community",
                        ChannelId = "VisualStudio.17.Release",
                        Components = ["Microsoft.VisualStudio.Workload.ManagedDesktop", "Microsoft.VisualStudio.Workload.NativeDesktop"]
                    }
                }
            ]
        };

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            desired,
            [new DscExportCandidate("export-1", exported)]);

        DscResourceMatch match = Assert.Single(result.BestMatch.ResourceMatches);
        Assert.Equal(DscResourceMatchStatus.Matched, match.Status);
    }
}
