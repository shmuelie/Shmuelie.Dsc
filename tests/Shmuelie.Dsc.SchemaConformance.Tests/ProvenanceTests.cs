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

        Assert.Equal("PowerShell/DSC", root.GetProperty("repository"u8).GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("version"u8).GetString()));
        Assert.Equal(40, root.GetProperty("commit"u8).GetString()?.Length);

        HashSet<string> declaredPaths = new(StringComparer.Ordinal);
        foreach (JsonElement entry in root.GetProperty("schemas"u8).EnumerateArray())
        {
            string localPath = entry.GetProperty("localPath"u8).GetString()!;
            Assert.True(declaredPaths.Add(localPath), $"Duplicate provenance entry '{localPath}'.");

            string fullPath = Path.Combine(SchemaValidator.SchemasRoot, localPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath), $"Declared schema '{localPath}' is missing from disk.");

            // Verify every pinned schema parses and compiles as valid JSON Schema.
            _ = SchemaValidator.LoadSchema(localPath);
        }

        HashSet<string> actualPaths = Directory
            .EnumerateFiles(SchemaValidator.SchemasRoot, "*.json", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(SchemaValidator.SchemasRoot, p).Replace('\\', '/'))
            .Where(p => !string.Equals(p, "provenance.json", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(declaredPaths, actualPaths);
    }
}