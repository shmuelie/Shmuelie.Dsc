using System.Text.Json;

namespace Shmuelie.Dsc.ResourceGen.Schema;

/// <summary>
/// Caches parsed external JSON Schema files referenced by relative <c>$ref</c> URIs during a single mapping run.
/// </summary>
internal sealed class ExternalSchemaStore : IDisposable
{
    private readonly Dictionary<string, JsonDocument> _documents = new(StringComparer.OrdinalIgnoreCase);

    internal bool TryLoad(string baseDirectory, string relativeOrFilePath, out JsonElement root, out string? resolvedFullPath, out string? targetDirectory)
    {
        root = default;
        resolvedFullPath = null;
        targetDirectory = null;

        if (string.IsNullOrWhiteSpace(baseDirectory) || string.IsNullOrWhiteSpace(relativeOrFilePath))
        {
            return false;
        }

        // Reject remote URI schemes (no network fetches during offline generation).
        if (relativeOrFilePath.Contains("://", StringComparison.Ordinal))
        {
            return false;
        }

        string normalizedRelative = relativeOrFilePath.Replace('/', Path.DirectorySeparatorChar);
        string fullPath = Path.GetFullPath(Path.IsPathRooted(normalizedRelative)
            ? normalizedRelative
            : Path.Combine(baseDirectory, normalizedRelative));

        if (!File.Exists(fullPath))
        {
            return false;
        }

        if (!_documents.TryGetValue(fullPath, out JsonDocument? doc))
        {
            doc = JsonDocument.Parse(File.ReadAllText(fullPath));
            _documents[fullPath] = doc;
        }

        root = doc.RootElement;
        resolvedFullPath = fullPath;
        targetDirectory = Path.GetDirectoryName(fullPath);
        return true;
    }

    public void Dispose()
    {
        foreach (JsonDocument doc in _documents.Values)
        {
            doc.Dispose();
        }

        _documents.Clear();
    }
}