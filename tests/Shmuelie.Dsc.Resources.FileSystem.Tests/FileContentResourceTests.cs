using System.Text.Json;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.FileSystem.Tests;

public sealed class FileContentResourceTests
{
    [Fact]
    public void FileContentResource_RoundTripsAllProperties()
    {
        FileContentResource original = new()
        {
            Name = "settings-file",
            Properties = new FileContentProperties
            {
                Path = @"C:\ProgramData\Contoso\settings.json",
                Content = "{\"enabled\":true}",
                Sha256 = new string('a', 64),
                Sha512 = new string('b', 128),
                Exist = true,
                InDesiredState = true
            }
        };

        string json = JsonSerializer.Serialize(original, FileSystemResourcesJsonSerializerContext.Default.FileContentResource);
        Assert.Contains("\"type\":\"Microsoft.Filesystem.File/Content\"", json, StringComparison.Ordinal);
        Assert.Contains("\"_exist\":true", json, StringComparison.Ordinal);
        Assert.Contains("\"_inDesiredState\":true", json, StringComparison.Ordinal);

        FileContentResource? roundTripped = JsonSerializer.Deserialize(json, FileSystemResourcesJsonSerializerContext.Default.FileContentResource);
        Assert.NotNull(roundTripped);
        Assert.Equal(original, roundTripped);
        Assert.Equal(original.Properties.GetHashCode(), roundTripped.Properties!.GetHashCode());
    }

    [Fact]
    public void FileContentResource_OmitsOptionalNullProperties()
    {
        FileContentResource resource = new()
        {
            Name = "remove-file",
            Properties = new FileContentProperties
            {
                Path = "/etc/contoso.conf",
                Exist = false
            }
        };

        string json = JsonSerializer.Serialize(resource, FileSystemResourcesJsonSerializerContext.Default.FileContentResource);
        Assert.DoesNotContain("\"content\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"sha256\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"sha512\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"_inDesiredState\"", json, StringComparison.Ordinal);

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(resource, FileSystemResourcesJsonSerializerContext.Default.FileContentResource);
        Assert.Equal(FileContentResource.ResourceType, untyped.Type);
        Assert.True(untyped.Properties.HasValue);
        Assert.Equal("/etc/contoso.conf", untyped.Properties.Value.GetProperty("path").GetString());
    }
}