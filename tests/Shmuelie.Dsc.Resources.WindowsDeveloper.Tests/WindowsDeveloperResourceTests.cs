using System.Text.Json;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.WindowsDeveloper.Tests;

public sealed class WindowsDeveloperResourceTests
{
    [Fact]
    public void DeveloperModeResource_RoundTrips()
    {
        DeveloperModeResource original = new()
        {
            Name = "dev-mode",
            Properties = new DeveloperModeProperties
            {
                Ensure = WindowsDeveloperEnsure.Present
            }
        };

        string json = JsonSerializer.Serialize(original, WindowsDeveloperResourcesJsonSerializerContext.Default.DeveloperModeResource);
        Assert.Contains("\"type\":\"Microsoft.Windows.Developer/DeveloperMode\"", json, StringComparison.Ordinal);
        Assert.Contains("\"Ensure\":\"Present\"", json, StringComparison.Ordinal);

        DeveloperModeResource? roundTripped = JsonSerializer.Deserialize(json, WindowsDeveloperResourcesJsonSerializerContext.Default.DeveloperModeResource);
        Assert.Equal(original, roundTripped);
    }

    [Fact]
    public void EnableDarkModeResource_RoundTrips()
    {
        EnableDarkModeResource original = new()
        {
            Name = "dark-mode",
            Properties = new EnableDarkModeProperties
            {
                Ensure = WindowsDeveloperEnsure.Present,
                RestartExplorer = false
            }
        };

        string json = JsonSerializer.Serialize(original, WindowsDeveloperResourcesJsonSerializerContext.Default.EnableDarkModeResource);
        Assert.Contains("\"type\":\"Microsoft.Windows.Developer/EnableDarkMode\"", json, StringComparison.Ordinal);

        EnableDarkModeResource? roundTripped = JsonSerializer.Deserialize(json, WindowsDeveloperResourcesJsonSerializerContext.Default.EnableDarkModeResource);
        Assert.Equal(original, roundTripped);
    }

    [Fact]
    public void ShowSecondsInClockResource_RoundTrips()
    {
        ShowSecondsInClockResource original = new()
        {
            Name = "clock-seconds",
            Properties = new ShowSecondsInClockProperties
            {
                Ensure = WindowsDeveloperEnsure.Absent
            }
        };

        string json = JsonSerializer.Serialize(original, WindowsDeveloperResourcesJsonSerializerContext.Default.ShowSecondsInClockResource);
        Assert.Contains("\"type\":\"Microsoft.Windows.Developer/ShowSecondsInClock\"", json, StringComparison.Ordinal);
        Assert.Contains("\"Ensure\":\"Absent\"", json, StringComparison.Ordinal);

        ShowSecondsInClockResource? roundTripped = JsonSerializer.Deserialize(json, WindowsDeveloperResourcesJsonSerializerContext.Default.ShowSecondsInClockResource);
        Assert.Equal(original, roundTripped);
    }

    [Fact]
    public void WindowsExplorerResource_RoundTripsAndConvertsToUntyped()
    {
        WindowsExplorerResource original = new()
        {
            Name = "explorer",
            Properties = new WindowsExplorerProperties
            {
                FileExtensions = WindowsExplorerVisibility.Show,
                HiddenFiles = WindowsExplorerVisibility.Show,
                ItemCheckBoxes = WindowsExplorerVisibility.Hide,
                RestartExplorer = true
            }
        };

        string json = JsonSerializer.Serialize(original, WindowsDeveloperResourcesJsonSerializerContext.Default.WindowsExplorerResource);
        Assert.Contains("\"type\":\"Microsoft.Windows.Developer/WindowsExplorer\"", json, StringComparison.Ordinal);
        Assert.Contains("\"FileExtensions\":\"Show\"", json, StringComparison.Ordinal);
        Assert.Contains("\"ItemCheckBoxes\":\"Hide\"", json, StringComparison.Ordinal);

        WindowsExplorerResource? roundTripped = JsonSerializer.Deserialize(json, WindowsDeveloperResourcesJsonSerializerContext.Default.WindowsExplorerResource);
        Assert.Equal(original, roundTripped);

        DscConfigurationResource untyped = DscConfigurationResource.FromResource(original, WindowsDeveloperResourcesJsonSerializerContext.Default.WindowsExplorerResource);
        Assert.Equal(WindowsExplorerResource.ResourceType, untyped.Type);
        Assert.True(untyped.Properties.HasValue);
        Assert.Equal("Show", untyped.Properties.Value.GetProperty("HiddenFiles").GetString());
    }
}