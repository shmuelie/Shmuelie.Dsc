using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shmuelie.Dsc.Hosting;

/// <summary>
/// Shared file, hashing, and canonical JSON helpers for DSC v3 resource implementations.
/// </summary>
public static class DscFileUtilities
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Atomically writes <paramref name="content"/> as UTF-8 without BOM to <paramref name="path"/>,
    /// creating missing parent directories first.
    /// </summary>
    public static void WriteAllTextUtf8NoBomAtomic(string path, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(content);

        string fullPath = Path.GetFullPath(path);
        string? dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = Path.Combine(
            dir ?? ".",
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tempPath, content, Utf8NoBom);
            File.Move(tempPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Best-effort cleanup of temp file.
                }
            }
        }
    }

    /// <summary>
    /// Computes the lowercase hexadecimal SHA-256 hash of a file on disk.
    /// </summary>
    public static string ComputeSha256Hex(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using FileStream stream = File.OpenRead(filePath);
        byte[] hash = SHA256.HashData(stream);
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>
    /// Computes the lowercase hexadecimal SHA-256 hash of <paramref name="data"/>.
    /// </summary>
    public static string ComputeSha256Hex(ReadOnlySpan<byte> data)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(data, hash);
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>
    /// Compares two <see cref="JsonNode"/> instances for canonical, property-order-independent structural equality.
    /// </summary>
    public static bool JsonNodeDeepEquals(JsonNode? left, JsonNode? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        if (left is JsonObject leftObj && right is JsonObject rightObj)
        {
            if (leftObj.Count != rightObj.Count)
            {
                return false;
            }

            foreach (KeyValuePair<string, JsonNode?> kvp in leftObj)
            {
                if (!rightObj.TryGetPropertyValue(kvp.Key, out JsonNode? rightVal))
                {
                    return false;
                }

                if (!JsonNodeDeepEquals(kvp.Value, rightVal))
                {
                    return false;
                }
            }

            return true;
        }

        if (left is JsonArray leftArr && right is JsonArray rightArr)
        {
            if (leftArr.Count != rightArr.Count)
            {
                return false;
            }

            for (int i = 0; i < leftArr.Count; i++)
            {
                if (!JsonNodeDeepEquals(leftArr[i], rightArr[i]))
                {
                    return false;
                }
            }

            return true;
        }

        if (left is JsonValue leftVal && right is JsonValue rightValNode)
        {
            using JsonDocument leftDoc = JsonDocument.Parse(leftVal.ToJsonString());
            using JsonDocument rightDoc = JsonDocument.Parse(rightValNode.ToJsonString());
            return JsonElementEquals(leftDoc.RootElement, rightDoc.RootElement);
        }

        return false;
    }

    private static bool JsonElementEquals(JsonElement left, JsonElement right)
    {
        if (left.ValueKind != right.ValueKind)
        {
            return false;
        }

        return left.ValueKind switch
        {
            JsonValueKind.String => string.Equals(left.GetString(), right.GetString(), StringComparison.Ordinal),
            JsonValueKind.Number => left.TryGetDecimal(out decimal ld) && right.TryGetDecimal(out decimal rd)
                ? ld == rd
                : left.GetDouble().Equals(right.GetDouble()),
            JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null or JsonValueKind.Undefined => true,
            _ => string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal)
        };
    }
}