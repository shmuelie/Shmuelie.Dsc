using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.WinGet.Tests;

public sealed class WinGetResourcesTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            WinGetResourcesJsonSerializerContext.Default,
            DscJsonSerializerContext.Default)
    };

    [Fact]
    public void ConstructorSetsResourceTypeAndDeserializeRequiresType()
    {
        Assert.Equal(WinGetPackageResource.ResourceType, new WinGetPackageResource { Name = "winget" }.Type);
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize("""{"name":"missingType"}""", WinGetResourcesJsonSerializerContext.Default.WinGetPackageResource));
    }

    [Fact]
    public void WinGetPackageAndMetadataRoundTripWithoutReflection()
    {
        DscMetadata metadata = new();
        metadata.SetProperty(
            "winget",
            new DscWinGetMetadata { SecurityContext = DscSecurityContextKind.Elevated },
            WinGetResourcesJsonSerializerContext.Default.DscWinGetMetadata);

        WinGetPackageResource package = new()
        {
            Name = "PowerShell",
            Metadata = metadata,
            Properties = new WinGetPackageProperties
            {
                Id = "Microsoft.PowerShell",
                Source = "winget",
                Version = "7.5.0",
                UseLatest = false,
                InstallMode = WinGetInstallMode.Silent,
                MatchOption = WinGetMatchOption.EqualsCaseInsensitive,
                AcceptAgreements = true,
                Exist = true,
                InDesiredState = true
            }
        };

        string json = JsonSerializer.Serialize(package, CombinedOptions);
        WinGetPackageResource? roundTripped = JsonSerializer.Deserialize(
            json,
            WinGetResourcesJsonSerializerContext.Default.WinGetPackageResource);

        Assert.Equal(package, roundTripped);
        Assert.True(roundTripped!.Metadata!.TryGetProperty(
            "winget",
            WinGetResourcesJsonSerializerContext.Default.DscWinGetMetadata,
            out DscWinGetMetadata? parsedMeta));
        Assert.Equal(DscSecurityContextKind.Elevated, parsedMeta!.SecurityContext);
    }

    [Fact]
    public void TypedWinGetDocumentMatchesExportedDocumentViaExportMatcher()
    {
        const string schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

        DscTypedConfigurationDocument<WinGetPackageResource> desired = new()
        {
            Schema = schema,
            Resources =
            [
                new WinGetPackageResource
                {
                    Name = "PowerShell",
                    Properties = new WinGetPackageProperties
                    {
                        Id = "Microsoft.PowerShell",
                        Source = "winget"
                    }
                }
            ]
        };

        DscTypedConfigurationDocument<WinGetPackageResource> exported = new()
        {
            Schema = schema,
            Resources =
            [
                new WinGetPackageResource
                {
                    Name = "ExportedPowerShell",
                    Properties = new WinGetPackageProperties
                    {
                        Id = "Microsoft.PowerShell",
                        Source = "winget",
                        Version = "7.5.0"
                    }
                }
            ]
        };

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            desired,
            [new DscExportCandidate("export-1", exported)]);

        DscResourceMatch match = Assert.Single(result.BestMatch.ResourceMatches);
        Assert.Equal("ExportedPowerShell", match.ExportName);
        Assert.Equal(DscResourceMatchStatus.Matched, match.Status);
    }
}
