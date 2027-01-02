using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Settings;

/// <summary>Non-destructively merges source-generated resource projections into settings documents.</summary>
public static class JsonSettingsPatcher
{
    /// <summary>
    /// Returns a patched copy, preserving unmanaged object keys. If supplied names are specified,
    /// only those top-level JSON properties are managed, including null or default values omitted by serialization.
    /// Arrays and scalar values are replaced, while objects are recursively merged.
    /// </summary>
    public static JsonObject Patch<TResource>(
        JsonObject existing,
        TResource resource,
        JsonTypeInfo<TResource> typeInfo,
        IReadOnlySet<string>? suppliedPropertyNames = null)
        where TResource : class
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(typeInfo);
        JsonObject projection = JsonSerializer.SerializeToNode(resource, typeInfo) as JsonObject ??
            throw new JsonException("The resource projection must be a JSON object.");
        JsonObject result = (JsonObject)existing.DeepClone();
        IEnumerable<string> names = suppliedPropertyNames is null ? projection.Select(p => p.Key) : suppliedPropertyNames;
        foreach (string name in names)
        {
            if (!projection.TryGetPropertyValue(name, out JsonNode? value))
            {
                JsonPropertyInfo? property = typeInfo.Properties.FirstOrDefault(p => p.Name == name && !p.IsExtensionData);
                if (property?.Get is null)
                {
                    continue;
                }

                object? propertyValue = property.Get(resource);
                value = propertyValue is null ? null :
                    JsonSerializer.SerializeToNode(propertyValue, typeInfo.Options.GetTypeInfo(property.PropertyType));
            }

            MergeProperty(result, name, value);
        }

        return result;
    }

    /// <summary>Returns ordinally sorted differing top-level properties using canonical JSON equality.</summary>
    public static IReadOnlyList<string> GetDifferingProperties(JsonObject before, JsonObject after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return before.Select(p => p.Key).Concat(after.Select(p => p.Key)).Distinct(StringComparer.Ordinal)
            .Where(name =>
            {
                bool hasBefore = before.TryGetPropertyValue(name, out JsonNode? oldValue);
                bool hasAfter = after.TryGetPropertyValue(name, out JsonNode? newValue);
                return hasBefore != hasAfter || !DscFileUtilities.JsonNodeDeepEquals(oldValue, newValue);
            })
            .Order(StringComparer.Ordinal).ToArray();
    }

    private static void MergeProperty(JsonObject target, string name, JsonNode? value)
    {
        if (value is JsonObject sourceObject && target[name] is JsonObject targetObject)
        {
            foreach (KeyValuePair<string, JsonNode?> property in sourceObject)
            {
                MergeProperty(targetObject, property.Key, property.Value);
            }
        }
        else
        {
            target[name] = value?.DeepClone();
        }
    }
}