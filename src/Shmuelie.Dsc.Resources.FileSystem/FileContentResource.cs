using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.FileSystem;

/// <summary>
/// Represents a <c>Microsoft.Filesystem.File/Content</c> resource instance.
/// </summary>
public sealed record FileContentResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for file content management.
    /// </summary>
    public const string ResourceType = "Microsoft.Filesystem.File/Content";

    /// <summary>
    /// Initializes a new instance of the <see cref="FileContentResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public FileContentResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the file content properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FileContentProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, FileSystemResourcesJsonSerializerContext.Default.FileContentProperties);
    }
}