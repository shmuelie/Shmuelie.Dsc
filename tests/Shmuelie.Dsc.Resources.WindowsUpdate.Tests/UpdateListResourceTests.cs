using System.Text.Json;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.WindowsUpdate.Tests;

public sealed class UpdateListResourceTests
{
    [Fact]
    public void UpdateListResource_RoundTripsAllPropertiesAndStructuralEquality()
    {
        UpdateListResource original = new()
        {
            Name = "security-updates",
            Properties = new UpdateListProperties
            {
                Updates =
                [
                    new WindowsUpdateEntry
                    {
                        Title = "2026-04 Cumulative Update for Windows*",
                        Id = "12345678-1234-1234-1234-1234567890ab",
                        IsInstalled = false,
                        Description = "Security update",
                        IsUninstallable = true,
                        KbArticleIds = ["5036893"],
                        RecommendedHardDiskSpace = 512,
                        MsrcSeverity = WindowsUpdateSeverity.Critical,
                        SecurityBulletinIds = ["MS26-001"],
                        UpdateType = WindowsUpdateType.Software,
                        InstallationBehavior = WindowsUpdateInstallationBehavior.CanRequestReboot,
                        Metadata = new WindowsUpdateEntryMetadata
                        {
                            WhatIf = ["Query matching updates"]
                        }
                    }
                ]
            }
        };

        string json = JsonSerializer.Serialize(original, WindowsUpdateResourcesJsonSerializerContext.Default.UpdateListResource);
        Assert.Contains("\"type\":\"Microsoft.Windows/UpdateList\"", json, StringComparison.Ordinal);
        Assert.Contains("\"msrcSeverity\":\"Critical\"", json, StringComparison.Ordinal);
        Assert.Contains("\"updateType\":\"Software\"", json, StringComparison.Ordinal);
        Assert.Contains("\"installationBehavior\":\"CanRequestReboot\"", json, StringComparison.Ordinal);

        UpdateListResource? roundTripped = JsonSerializer.Deserialize(json, WindowsUpdateResourcesJsonSerializerContext.Default.UpdateListResource);
        Assert.NotNull(roundTripped);
        Assert.Equal(original, roundTripped);
        Assert.Equal(original.Properties.GetHashCode(), roundTripped.Properties!.GetHashCode());

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(original, WindowsUpdateResourcesJsonSerializerContext.Default.UpdateListResource);
        Assert.Equal(UpdateListResource.ResourceType, untyped.Type);
        Assert.True(untyped.Properties.HasValue);
        Assert.Equal(1, untyped.Properties.Value.GetProperty("updates").GetArrayLength());
    }
}