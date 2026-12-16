using System.Text.Json;

namespace Shmuelie.Dsc.SchemaConformance.Tests;

public sealed class ProvenanceTests
{
    [Fact]
    public void ProvenanceMatchesEveryCheckedInSchemaFile()
    {
        string provenancePath = Path.Combine(SchemaValidator.SchemasRoot, "provenance.json");
        Assert.True(File.Exists(provenancePath), "Schemas/provenance.json must exist.");

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(provenancePath));
        JsonElement root = doc.RootElement;

        Assert.Equal("PowerShell/DSC", root.GetProperty("repository").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("version").GetString()));
        Assert.Equal(40, root.GetProperty("commit").GetString()?.Length);

        HashSet<string> declaredPaths = new(StringComparer.Ordinal);
        foreach (JsonElement entry in root.GetProperty("schemas").EnumerateArray())
        {
            string localPath = entry.GetProperty("localPath").GetString()!;
            Assert.True(declaredPaths.Add(localPath), $"Duplicate provenance entry '{localPath}'.");

            string fullPath = Path.Combine(SchemaValidator.SchemasRoot, localPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath), $"Declared schema '{localPath}' is missing from disk.");

            // Verify every pinned schema parses as valid JSON Schema.
            Assert.NotNull(SchemaValidator.LoadSchema(localPath));
        }

        HashSet<string> actualPaths = Directory
            .EnumerateFiles(SchemaValidator.SchemasRoot, "*.json", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(SchemaValidator.SchemasRoot, p).Replace('\\', '/'))
            .Where(p => !string.Equals(p, "provenance.json", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(declaredPaths, actualPaths);
    }
}