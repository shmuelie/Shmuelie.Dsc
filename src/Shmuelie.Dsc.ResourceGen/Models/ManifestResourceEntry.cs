using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.ResourceGen.Models;

/// <summary>
/// Represents a single resource entry inside a batch schema generation manifest.
/// </summary>
public sealed record ManifestResourceEntry
{
    /// <summary>
    /// Gets the canonical DSC resource type identifier (for example, <c>Microsoft.Windows/Registry</c>).
    /// </summary>
    [JsonPropertyName("resourceType")]
    public required string ResourceType { get; init; }

    /// <summary>
    /// Gets the path to the resource JSON schema file, relative to the manifest file or absolute.
    /// </summary>
    [JsonPropertyName("schemaPath")]
    public string? SchemaPath { get; init; }

    /// <summary>
    /// Gets the optional sub-namespace or full namespace override for this resource.
    /// </summary>
    [JsonPropertyName("namespace")]
    public string? Namespace { get; init; }

    /// <summary>
    /// Gets the optional base C# class name prefix override (without the <c>Resource</c> suffix).
    /// </summary>
    [JsonPropertyName("className")]
    public string? ClassName { get; init; }

    /// <summary>
    /// Gets the optional custom <c>DscMetadata</c> type name for this resource.
    /// </summary>
    [JsonPropertyName("metadataType")]
    public string? MetadataType { get; init; }
}
