using System.Text.Json;
using Corvus.Text.Json.Validator;
using Shmuelie.Dsc.Resources.FileSystem;
using Shmuelie.Dsc.Resources.WindowsDeveloper;
using Shmuelie.Dsc.Resources.WindowsUpdate;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

public sealed class ProviderSchemaConformanceTests
{
    private static readonly string ProviderSchemasRoot = Path.Combine(AppContext.BaseDirectory, "ProviderSchemas");

    private static JsonSchema LoadProviderSchema(string relativePath)
    {
        string fullPath = Path.Combine(ProviderSchemasRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return SchemaValidator.LoadSchemaFromFile(fullPath);
    }

    [Fact]
    public void FileContentProperties_ConformsToUpstreamSchema()
    {
        JsonSchema schema = LoadProviderSchema("FileSystem/filecontent.schema.json");
        FileContentProperties properties = new()
        {
            Path = @"C:\ProgramData\Contoso\config.json",
            Content = "{\"enabled\":true}",
            Sha256 = new string('a', 64),
            Sha512 = new string('b', 128),
            Exist = true,
            InDesiredState = true
        };

        string json = JsonSerializer.Serialize(properties, FileSystemResourcesJsonSerializerContext.Default.FileContentProperties);
        SchemaValidator.AssertValid(schema, json, "FileContentProperties");
    }

    [Fact]
    public void UpdateListProperties_ConformsToUpstreamSchema()
    {
        JsonSchema schema = LoadProviderSchema("WindowsUpdate/updatelist.schema.json");
        UpdateListProperties properties = new()
        {
            Updates =
            [
                new WindowsUpdateEntry
                {
                    Title = "2026-04 Cumulative Update*",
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
                        WhatIf = ["Query updates"]
                    }
                }
            ]
        };

        string json = JsonSerializer.Serialize(properties, WindowsUpdateResourcesJsonSerializerContext.Default.UpdateListProperties);
        SchemaValidator.AssertValid(schema, json, "UpdateListProperties");
    }

    [Fact]
    public void WindowsDeveloperProperties_ConformToProviderSchemas()
    {
        JsonSchema devModeSchema = LoadProviderSchema("WindowsDeveloper/developer-mode.schema.json");
        string devModeJson = JsonSerializer.Serialize(
            new DeveloperModeProperties { Ensure = WindowsDeveloperEnsure.Present },
            WindowsDeveloperResourcesJsonSerializerContext.Default.DeveloperModeProperties);
        SchemaValidator.AssertValid(devModeSchema, devModeJson, "DeveloperModeProperties");

        JsonSchema darkModeSchema = LoadProviderSchema("WindowsDeveloper/enable-dark-mode.schema.json");
        string darkModeJson = JsonSerializer.Serialize(
            new EnableDarkModeProperties { Ensure = WindowsDeveloperEnsure.Present, RestartExplorer = false },
            WindowsDeveloperResourcesJsonSerializerContext.Default.EnableDarkModeProperties);
        SchemaValidator.AssertValid(darkModeSchema, darkModeJson, "EnableDarkModeProperties");

        JsonSchema clockSchema = LoadProviderSchema("WindowsDeveloper/show-seconds-in-clock.schema.json");
        string clockJson = JsonSerializer.Serialize(
            new ShowSecondsInClockProperties { Ensure = WindowsDeveloperEnsure.Absent },
            WindowsDeveloperResourcesJsonSerializerContext.Default.ShowSecondsInClockProperties);
        SchemaValidator.AssertValid(clockSchema, clockJson, "ShowSecondsInClockProperties");

        JsonSchema explorerSchema = LoadProviderSchema("WindowsDeveloper/windows-explorer.schema.json");
        string explorerJson = JsonSerializer.Serialize(
            new WindowsExplorerProperties
            {
                FileExtensions = WindowsExplorerVisibility.Show,
                HiddenFiles = WindowsExplorerVisibility.Show,
                ItemCheckBoxes = WindowsExplorerVisibility.Hide,
                RestartExplorer = true
            },
            WindowsDeveloperResourcesJsonSerializerContext.Default.WindowsExplorerProperties);
        SchemaValidator.AssertValid(explorerSchema, explorerJson, "WindowsExplorerProperties");
    }

    [Theory]
    [InlineData("FileSystem/manifest.json")]
    [InlineData("WindowsUpdate/manifest.json")]
    [InlineData("WindowsDeveloper/manifest.json")]
    public void ProviderManifest_ReferencesExistingSchemaSnapshots(string manifestRelativePath)
    {
        string manifestPath = Path.Combine(ProviderSchemasRoot, manifestRelativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(manifestPath), $"Missing provider manifest '{manifestPath}'.");

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
        string manifestDir = Path.GetDirectoryName(manifestPath)!;
        JsonElement resources = doc.RootElement.GetProperty("resources"u8);
        Assert.True(resources.GetArrayLength() > 0);

        foreach (JsonElement resource in resources.EnumerateArray())
        {
            string schemaPath = resource.GetProperty("schemaPath"u8).GetString()!;
            string fullSchemaPath = Path.Combine(manifestDir, schemaPath);
            Assert.True(File.Exists(fullSchemaPath), $"Manifest '{manifestRelativePath}' references missing schema '{schemaPath}'.");
        }
    }
}