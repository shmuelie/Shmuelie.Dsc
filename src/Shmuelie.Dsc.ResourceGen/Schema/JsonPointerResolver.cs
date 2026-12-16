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
    /// Resolves <paramref name="schema"/> through any local <c>$ref</c> chain, returning every traversed pointer and guarding against cycles.
    /// </summary>
    internal static JsonElement Resolve(
        JsonElement root,
        JsonElement schema,
        out string? resolvedDefName,
        out IReadOnlyList<string> traversedRefs,
        IList<string>? warnings = null)
    {
        resolvedDefName = null;
        List<string>? refs = null;
        HashSet<string>? visitedRefs = null;
        JsonElement current = schema;

        while (current.ValueKind == JsonValueKind.Object
            && current.TryGetProperty("$ref", out JsonElement refElement)
            && refElement.ValueKind == JsonValueKind.String)
        {
            string pointer = refElement.GetString()!;
            visitedRefs ??= new HashSet<string>(StringComparer.Ordinal);
            if (!visitedRefs.Add(pointer))
            {
                warnings?.Add($"Detected circular $ref '{pointer}'; falling back to JsonElement.");
                traversedRefs = refs ?? [];
                return default;
            }

            refs ??= [];
            refs.Add(pointer);

            if (!TryResolvePointer(root, pointer, out JsonElement target, out string? candidateName))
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
        }

        traversedRefs = refs ?? [];
        return current;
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