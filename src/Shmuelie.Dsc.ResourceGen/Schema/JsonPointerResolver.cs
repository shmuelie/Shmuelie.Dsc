using System.Globalization;
using System.Text.Json;

namespace Shmuelie.Dsc.ResourceGen.Schema;

/// <summary>
/// Resolves internal JSON Pointer (<c>$ref</c>) references against a root JSON Schema document.
/// </summary>
internal static class JsonPointerResolver
{
    /// <summary>
    /// Resolves <paramref name="schema"/> through any local <c>$ref</c> chain, guarding against cycles.
    /// </summary>
    internal static JsonElement Resolve(
        JsonElement root,
        JsonElement schema,
        out string? resolvedDefName,
        IList<string>? warnings = null)
    {
        return Resolve(root, schema, out resolvedDefName, out _, warnings);
    }

    /// <summary>
    /// Resolves <paramref name="schema"/> through any local or relative external file <c>$ref</c> chain,
    /// returning every traversed pointer and guarding against cycles.
    /// </summary>
    internal static JsonElement Resolve(
        JsonElement root,
        JsonElement schema,
        out string? resolvedDefName,
        out IReadOnlyList<string> traversedRefs,
        IList<string>? warnings = null,
        ExternalSchemaStore? externalStore = null,
        string? baseDirectory = null)
    {
        return ResolveWithContext(
            root,
            schema,
            baseDirectory,
            externalStore,
            out resolvedDefName,
            out traversedRefs,
            out _,
            out _,
            warnings);
    }

    /// <summary>
    /// Resolves <paramref name="schema"/> through local or relative external file <c>$ref</c> chains,
    /// also returning the resolved document root and base directory when an external file is traversed.
    /// </summary>
    internal static JsonElement ResolveWithContext(
        JsonElement root,
        JsonElement schema,
        string? baseDirectory,
        ExternalSchemaStore? externalStore,
        out string? resolvedDefName,
        out IReadOnlyList<string> traversedRefs,
        out JsonElement resolvedRoot,
        out string? resolvedBaseDirectory,
        IList<string>? warnings = null)
    {
        resolvedDefName = null;
        resolvedRoot = root;
        resolvedBaseDirectory = baseDirectory;
        List<string>? refs = null;
        HashSet<string>? visitedRefs = null;
        JsonElement current = schema;

        while (current.ValueKind == JsonValueKind.Object
            && current.TryGetProperty("$ref", out JsonElement refElement)
            && refElement.ValueKind == JsonValueKind.String)
        {
            string pointer = refElement.GetString()!;
            string visitKey = BuildVisitKey(resolvedBaseDirectory, pointer);
            visitedRefs ??= new HashSet<string>(StringComparer.Ordinal);
            if (!visitedRefs.Add(visitKey))
            {
                warnings?.Add($"Detected circular $ref '{pointer}'; falling back to JsonElement.");
                traversedRefs = refs ?? [];
                return default;
            }

            refs ??= [];
            refs.Add(visitKey);

            if (!TryResolveReference(
                resolvedRoot,
                resolvedBaseDirectory,
                externalStore,
                pointer,
                out JsonElement target,
                out JsonElement targetRoot,
                out string? targetBaseDir,
                out string? candidateName))
            {
                warnings?.Add($"Could not resolve $ref '{pointer}'; falling back to JsonElement.");
                traversedRefs = refs;
                return default;
            }

            if (candidateName is not null)
            {
                resolvedDefName = candidateName;
            }

            current = target;
            resolvedRoot = targetRoot;
            resolvedBaseDirectory = targetBaseDir;
        }

        traversedRefs = refs ?? [];
        return current;
    }

    /// <summary>
    /// Attempts to resolve an internal RFC 6901 pointer or relative file <c>$ref</c> (with optional fragment).
    /// </summary>
    internal static bool TryResolveReference(
        JsonElement currentRoot,
        string? currentBaseDirectory,
        ExternalSchemaStore? externalStore,
        string reference,
        out JsonElement target,
        out JsonElement targetRoot,
        out string? targetBaseDirectory,
        out string? leafName)
    {
        target = default;
        targetRoot = currentRoot;
        targetBaseDirectory = currentBaseDirectory;
        leafName = null;

        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        if (reference.StartsWith('#'))
        {
            return TryResolvePointer(currentRoot, reference, out target, out leafName);
        }

        if (externalStore is null || string.IsNullOrWhiteSpace(currentBaseDirectory))
        {
            return false;
        }

        int hashIndex = reference.IndexOf('#', StringComparison.Ordinal);
        string filePart = hashIndex >= 0 ? reference[..hashIndex] : reference;
        string fragmentPart = hashIndex >= 0 ? reference[hashIndex..] : "#";

        if (!externalStore.TryLoad(currentBaseDirectory, filePart, out JsonElement externalRoot, out string? fullPath, out string? externalDir))
        {
            return false;
        }

        targetRoot = externalRoot;
        targetBaseDirectory = externalDir;

        if (!TryResolvePointer(externalRoot, fragmentPart, out target, out leafName))
        {
            return false;
        }

        if (leafName is null && fullPath is not null)
        {
            string fileName = Path.GetFileNameWithoutExtension(fullPath);
            if (fileName.EndsWith(".schema", StringComparison.OrdinalIgnoreCase))
            {
                fileName = fileName[..^".schema".Length];
            }

            leafName = fileName;
        }

        return true;
    }

    private static string BuildVisitKey(string? baseDirectory, string pointer)
    {
        if (pointer.StartsWith('#'))
        {
            return string.IsNullOrWhiteSpace(baseDirectory) ? pointer : $"{baseDirectory}|{pointer}";
        }

        if (!string.IsNullOrWhiteSpace(baseDirectory) && !pointer.Contains("://", StringComparison.Ordinal))
        {
            int hashIndex = pointer.IndexOf('#', StringComparison.Ordinal);
            string filePart = hashIndex >= 0 ? pointer[..hashIndex] : pointer;
            string fragmentPart = hashIndex >= 0 ? pointer[hashIndex..] : "#";
            string fullPath = Path.GetFullPath(Path.Combine(baseDirectory, filePart.Replace('/', Path.DirectorySeparatorChar)));
            return $"{fullPath}{fragmentPart}";
        }

        return pointer;
    }

    /// <summary>
    /// Attempts to resolve an internal RFC 6901 JSON pointer (starting with <c>#</c>) against <paramref name="root"/>.
    /// </summary>
    internal static bool TryResolvePointer(
        JsonElement root,
        string pointer,
        out JsonElement target,
        out string? leafName)
    {
        target = root;
        leafName = null;

        if (string.Equals(pointer, "#", StringComparison.Ordinal))
        {
            return true;
        }

        if (!pointer.StartsWith("#/", StringComparison.Ordinal))
        {
            target = default;
            return false;
        }

        string[] tokens = pointer[2..].Split('/');
        JsonElement current = root;
        for (int i = 0; i < tokens.Length; i++)
        {
            string token = UnescapeToken(tokens[i]);
            leafName = token;

            if (current.ValueKind == JsonValueKind.Object)
            {
                if (!current.TryGetProperty(token, out JsonElement next))
                {
                    target = default;
                    return false;
                }

                current = next;
            }
            else if (current.ValueKind == JsonValueKind.Array
                && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                && index >= 0
                && index < current.GetArrayLength())
            {
                current = current[index];
            }
            else
            {
                target = default;
                return false;
            }
        }

        target = current;
        return true;
    }

    private static string UnescapeToken(string token)
    {
        return token
            .Replace("~1", "/", StringComparison.Ordinal)
            .Replace("~0", "~", StringComparison.Ordinal);
    }
}