using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.PSResourceGet.Tests;

public sealed class PSResourceGetResourcesTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            PSResourceGetResourcesJsonSerializerContext.Default,
            DscJsonSerializerContext.Default)
    };

    [Fact]
    public void ConstructorSetsResourceTypeAndDeserializeRequiresType()
    {
        Assert.Equal(PSResourceListResource.ResourceType, new PSResourceListResource { Name = "psres" }.Type);
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize("""{"name":"missingType"}""", PSResourceGetResourcesJsonSerializerContext.Default.PSResourceListResource));
    }

    [Fact]
    public void PSResourceListRoundTripsWithoutReflection()
    {
        PSResourceListResource resource = new()
        {
            Name = "PSModules",
            Properties = new PSResourceListProperties
            {
                RepositoryName = "PSGallery",
                TrustedRepository = true,
                InDesiredState = true,
                Resources =
                [
                    new PSResourceEntry
                    {
                        Name = "Microsoft.WinGet.Client",
                        Version = "1.9.0",
                        Scope = PSResourceScope.CurrentUser,
                        PreRelease = false,
                        Exist = true
                    }
                ]
            }
        };

        string json = JsonSerializer.Serialize(resource, CombinedOptions);
        PSResourceListResource? roundTripped = JsonSerializer.Deserialize(
            json,
            PSResourceGetResourcesJsonSerializerContext.Default.PSResourceListResource);

        Assert.Equal(resource, roundTripped);
        Assert.Equal(resource.GetHashCode(), roundTripped!.GetHashCode());
    }

    [Fact]
    public void TypedPSResourceListMatchesExportedDocumentViaExportMatcher()
    {
        const string schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

        DscTypedConfigurationDocument<PSResourceListResource> desired = new()
        {
            Schema = schema,
            Resources =
            [
                new PSResourceListResource
                {
                    Name = "Modules",
                    Properties = new PSResourceListProperties
                    {
                        RepositoryName = "PSGallery",
                        Resources = [new PSResourceEntry { Name = "Pester", Scope = PSResourceScope.CurrentUser }]
                    }
                }
            ]
        };

        DscTypedConfigurationDocument<PSResourceListResource> exported = new()
        {
            Schema = schema,
            Resources =
            [
                new PSResourceListResource
                {
                    Name = "Modules",
                    Properties = new PSResourceListProperties
                    {
                        RepositoryName = "PSGallery",
                        TrustedRepository = true,
                        Resources = [new PSResourceEntry { Name = "Pester", Version = "5.7.1", Scope = PSResourceScope.CurrentUser }]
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
