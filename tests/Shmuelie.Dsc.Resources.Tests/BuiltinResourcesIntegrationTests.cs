using System.Text.Json;
using Shmuelie.Dsc.ExportMatcher;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Debug;
using Shmuelie.Dsc.Resources.OS;
using Shmuelie.Dsc.Resources.Windows;

namespace Shmuelie.Dsc.Resources.Tests;

public sealed class BuiltinResourcesIntegrationTests
{
    [Fact]
    public void StructuralEqualityAndHashCodesWorkAcrossCollectionAndJsonElementProperties()
    {
        DscEchoProperties echo1 = new()
        {
            Output = JsonDocument.Parse("""{"value": 1, "tags": ["a", "b"]}""").RootElement.Clone()
        };
        DscEchoProperties echo2 = new()
        {
            Output = JsonDocument.Parse("""{"tags": ["a", "b"], "value": 1.0}""").RootElement.Clone()
        };

        Assert.True(echo1 == echo2);
        Assert.Equal(echo1.GetHashCode(), echo2.GetHashCode());

        OSInfoProperties os1 = new() { Family = OSFamily.Windows, Architecture = "x86_64" };
        OSInfoProperties os2 = new() { Family = OSFamily.Windows, Architecture = "x86_64" };
        OSInfoProperties os3 = new() { Family = OSFamily.Linux, Architecture = "x86_64" };
        Assert.True(os1 == os2);
        Assert.True(os1 != os3);

        RebootPendingProperties r1 = new() { RebootPending = true, Reasons = ["CBS", "WU"] };
        RebootPendingProperties r2 = new() { RebootPending = true, Reasons = ["CBS", "WU"] };
        RebootPendingProperties r3 = new() { RebootPending = true, Reasons = ["WU", "CBS"] };
        Assert.True(r1 == r2);
        Assert.Equal(r1.GetHashCode(), r2.GetHashCode());
        Assert.True(r1 != r3);

        RegistryBinaryValueData b1 = new([1, 2, 3]);
        RegistryBinaryValueData b2 = new([1, 2, 3]);
        RegistryBinaryValueData b3 = new([1, 2, 4]);
        Assert.True(b1 == b2);
        Assert.Equal(b1.GetHashCode(), b2.GetHashCode());
        Assert.True(b1 != b3);
    }

    [Fact]
    public void TypedBuiltinDocumentMatchesExportedDocumentViaExportMatcher()
    {
        const string schema = "https://aka.ms/dsc/schemas/v3/bundled/config/document.json";

        DscTypedConfigurationDocument<RegistryResource> desired = new()
        {
            Schema = schema,
            Resources =
            [
                new RegistryResource
                {
                    Name = "longPaths",
                    Properties = new RegistryProperties
                    {
                        KeyPath = @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem",
                        ValueName = "LongPathsEnabled",
                        ValueData = new RegistryDWordValueData(1)
                    }
                }
            ]
        };

        DscTypedConfigurationDocument<RegistryResource> exported = new()
        {
            Schema = schema,
            Resources =
            [
                new RegistryResource
                {
                    Name = "exportedLongPaths",
                    Properties = new RegistryProperties
                    {
                        KeyPath = @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem",
                        ValueName = "LongPathsEnabled",
                        ValueData = new RegistryDWordValueData(0)
                    }
                }
            ]
        };

        DscExportSelectionResult result = DscExportMatcher.SelectBestMatch(
            desired,
            [new DscExportCandidate("export-1", exported)]);

        DscResourceMatch match = Assert.Single(result.BestMatch.ResourceMatches);
        Assert.Equal("exportedLongPaths", match.ExportName);
        Assert.Equal(DscResourceMatchStatus.Drifted, match.Status);
    }
}