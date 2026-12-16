using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Appx.Tests;

public sealed class AppxResourcesTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            AppxResourcesJsonSerializerContext.Default,
            DscJsonSerializerContext.Default)
    };

    [Fact]
    public void ConstructorSetsResourceTypeAndDeserializeRequiresType()
    {
        Assert.Equal(AppxPackageResource.ResourceType, new AppxPackageResource { Name = "appx" }.Type);
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize("""{"name":"missingType"}""", AppxResourcesJsonSerializerContext.Default.AppxPackageResource));
    }

    [Fact]
    public void AppxPackageRoundTripsWithoutReflectionAndSupportsStructuralEquality()
    {
        AppxPackageResource resource = new()
        {
            Name = "AppX",
            Properties = new AppxPackageProperties
            {
                PackageFamilyName = "Contoso.App_8wekyb3d8bbwe",
                Name = "Contoso.App",
                Path = @"C:\packages\Contoso.msix",
                Version = "1.0.0.0",
                ForceApplicationShutdown = true,
                AllowUnsigned = false,
                Installed = true,
                Exist = true,
                InDesiredState = true,
                Metadata = JsonDocument.Parse("""{"source":"diagnostic"}""").RootElement.Clone()
            }
        };

        string json = JsonSerializer.Serialize(resource, CombinedOptions);
        AppxPackageResource? roundTripped = JsonSerializer.Deserialize(
            json,
            AppxResourcesJsonSerializerContext.Default.AppxPackageResource);

        Assert.Equal(resource, roundTripped);
        Assert.Equal(resource.GetHashCode(), roundTripped!.GetHashCode());
    }

    [Fact]
    public void TypedAppxPackageMatchesExportedDocumentViaExportMatcher()
    {
        const string schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

        DscTypedConfigurationDocument<AppxPackageResource> desired = new()
        {
            Schema = schema,
            Resources =
            [
                new AppxPackageResource
                {
                    Name = "AppX",
                    Properties = new AppxPackageProperties
                    {
                        PackageFamilyName = "Contoso.App_8wekyb3d8bbwe"
                    }
                }
            ]
        };

        DscTypedConfigurationDocument<AppxPackageResource> exported = new()
        {
            Schema = schema,
            Resources =
            [
                new AppxPackageResource
                {
                    Name = "AppX",
                    Properties = new AppxPackageProperties
                    {
                        PackageFamilyName = "Contoso.App_8wekyb3d8bbwe",
                        Version = "1.0.0.0",
                        Installed = true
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
